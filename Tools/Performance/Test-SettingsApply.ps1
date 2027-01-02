# Windows CI only. Drive the installed editor on the disposable runner.
param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ApplyTest {
    delegate bool Visitor(IntPtr h, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Visitor visitor, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor, IntPtr state);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint command);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr wp, IntPtr lp, int flags, int timeout, out IntPtr result);
    public static IntPtr Child(IntPtr parent,int id) {
        IntPtr found=IntPtr.Zero;
        EnumChildWindows(parent,(h,s)=>{
            if(GetDlgCtrlID(h)!=id || !IsWindowVisible(h)) return true;
            found=h;
            return false;
        }, IntPtr.Zero);
        if(found==IntPtr.Zero) throw new Exception("Missing visible control "+id);
        return found;
    }
    public static long Send(IntPtr h,int msg) => Send(h,msg,0,IntPtr.Zero);
    public static long Send(IntPtr h,int msg,int key) => Send(h,msg,key,IntPtr.Zero);
    static long Send(IntPtr h,int msg,int key,IntPtr lp) {
        IntPtr result;
        if(SendMessageTimeout(h,msg,(IntPtr)key,lp,2,10000,out result)==IntPtr.Zero)
            throw new Exception("Settings did not respond to "+msg);
        return result.ToInt64();
    }
    // Cancel on a dirty settings page opens the real Yes/No/Cancel
    // message box synchronously. Post the click so this thread can
    // locate the owned dialog and explicitly choose No (discard).
    public static void Discard(IntPtr parent) {
        if(!PostMessage(Child(parent,2),0xf5,IntPtr.Zero,IntPtr.Zero))
            throw new Exception("Could not request Cancel");
        for(int i=0;i<100;i++) {
            IntPtr no=IntPtr.Zero;
            EnumWindows((h,s)=>{
                if(GetWindow(h,4)!=parent || !IsWindowVisible(h)) return true;
                IntPtr button=GetDlgItem(h,7);
                if(button==IntPtr.Zero || !IsWindowVisible(button)) return true;
                no=button;
                return false;
            },IntPtr.Zero);
            if(no!=IntPtr.Zero) {
                if(!PostMessage(no,0xf5,IntPtr.Zero,IntPtr.Zero))
                    throw new Exception("Could not discard unsaved settings");
                return;
            }
            System.Threading.Thread.Sleep(50);
        }
        throw new Exception("No owned unsaved settings confirmation");
    }
    public static void Search(IntPtr h) {
        var text=Marshal.StringToHGlobalUni("Show RAM usage");
        try { Send(Child(h,1025),12,0,text); } finally { Marshal.FreeHGlobal(text); }
    }
}
'@
$key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\OpenShell\StartMenu\Settings')
$saved = @{}
foreach ($name in 'TempShowRam','EnableTemperatureMonitor','EnableShortcutDock','ShortcutDockLocked') { $saved[$name] = $key.GetValue($name) }
$editor = $null
function Wait-SettingsWindow($process) {
    for ($i=0; $i -lt 150; $i++) {
        $process.Refresh()
        if ($process.HasExited) { throw 'Settings closed during launch' }
        if ($process.MainWindowHandle -ne 0) { return $process.MainWindowHandle }
        Start-Sleep -Milliseconds 100
    }
    throw 'No settings window'
}
try {
    $key.SetValue('EnableTemperatureMonitor',1)
    $key.SetValue('TempShowRam',0)
    $editor = Start-Process $Executable -ArgumentList '-testsettings' -PassThru
    $window = Wait-SettingsWindow $editor
    $apply = [ApplyTest]::Child($window,1012)
    [ApplyTest]::Search($window)
    $tree = [ApplyTest]::Child($window,236)
    if ([ApplyTest]::Send($tree,0x1105) -ne 1) { throw 'Expected one RAM indicator result' }
    [void][ApplyTest]::Send($tree,0x100,0x24) # Home
    foreach ($value in 1,0,1) {
        [void][ApplyTest]::Send($tree,0x100,0x20) # Space
        [void][ApplyTest]::Send($apply,0xf5) # BM_CLICK
        if ($key.GetValue('TempShowRam',0) -ne $value) { throw "Apply did not commit $value" }
        if ([ApplyTest]::Child($window,236) -ne $tree -or [ApplyTest]::Send($tree,0x1105) -ne 1) {
            throw 'Apply changed the active settings view'
        }
    }
    [void][ApplyTest]::Send([ApplyTest]::Child($window,2),0xf5)
    if (!$editor.WaitForExit(10000) -or $editor.ExitCode -ne 0 -or $key.GetValue('TempShowRam') -ne 1) {
        throw 'Cancel after Apply did not preserve the saved setting'
    }
    Write-Host 'SETTINGS APPLY VERIFIED: repeated toggle, saved values, retained search and clean Cancel'

    # Select the new section through the same native initial-tab ID used
    # by the editor. Verify its tree and Apply even when the dock is hidden.
    $key.SetValue('EnableShortcutDock',0)
    $key.SetValue('ShortcutDockLocked',0)
    $editor = Start-Process $Executable -ArgumentList '-testsettings dock' -PassThru
    $window = Wait-SettingsWindow $editor
    $tree = [ApplyTest]::Child($window,236)
    $apply = [ApplyTest]::Child($window,1012)
    if ([ApplyTest]::Send($tree,0x1105) -ne 13) { throw 'Expected dedicated Dock page with seven settings and six radio choices' }
    [void][ApplyTest]::Send($tree,0x100,0x24)
    foreach ($value in 1,0,1) {
        [void][ApplyTest]::Send($tree,0x100,0x20)
        [void][ApplyTest]::Send($apply,0xf5)
        if ($key.GetValue('EnableShortcutDock',0) -ne $value) { throw "Dock Apply did not commit $value" }
        if ([ApplyTest]::Child($window,236) -ne $tree -or [ApplyTest]::Send($tree,0x1105) -ne 13) {
            throw 'Apply changed the dedicated Dock page'
        }
    }
    # Lock dock is the second root item. Verify Apply in both directions,
    # and confirm a later unapplied unlock is discarded by Cancel.
    foreach ($value in 1,0,1) {
        [void][ApplyTest]::Send($tree,0x100,0x24) # Home
        [void][ApplyTest]::Send($tree,0x100,0x28) # Down
        [void][ApplyTest]::Send($tree,0x100,0x20) # Space
        [void][ApplyTest]::Send($apply,0xf5)
        if ($key.GetValue('ShortcutDockLocked',0) -ne $value) { throw "Dock lock Apply did not commit $value" }
    }
    Write-Host 'DOCK LOCK APPLY VERIFIED IN BOTH DIRECTIONS'
    [void][ApplyTest]::Send($tree,0x100,0x24)
    [void][ApplyTest]::Send($tree,0x100,0x28)
    [void][ApplyTest]::Send($tree,0x100,0x20)
    [ApplyTest]::Discard($window)
    if (!$editor.WaitForExit(10000) -or $editor.ExitCode -ne 0 -or $key.GetValue('EnableShortcutDock') -ne 1 -or $key.GetValue('ShortcutDockLocked') -ne 1) {
        throw 'Cancel after Dock Apply did not preserve the saved setting'
    }
    Write-Host 'DEDICATED DOCK SETTINGS PAGE VERIFIED: all thirteen items, lock toggle, Apply and Cancel'

} finally {
    if ($editor -and !$editor.HasExited) { $editor.Kill(); $editor.WaitForExit() }
    foreach ($name in $saved.Keys) {
        if ($null -eq $saved[$name]) { $key.DeleteValue($name,$false) }
        else { $key.SetValue($name,$saved[$name]) }
    }
    $key.Dispose()
}
