# Windows CI only. Drive the installed editor on the disposable runner.
param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ApplyTest {
    delegate bool Visitor(IntPtr h, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Visitor visitor, IntPtr state);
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
    public static void Search(IntPtr h) {
        var text=Marshal.StringToHGlobalUni("Show RAM usage");
        try { Send(Child(h,1025),12,0,text); } finally { Marshal.FreeHGlobal(text); }
    }
}
'@
$key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\OpenShell\StartMenu\Settings')
$saved = @{}
foreach ($name in 'TempShowRam','EnableTemperatureMonitor') { $saved[$name] = $key.GetValue($name) }
$editor = $null
try {
    $key.SetValue('EnableTemperatureMonitor',1)
    $key.SetValue('TempShowRam',0)
    $editor = Start-Process $Executable -ArgumentList '-testsettings' -PassThru
    for ($i=0; $i -lt 150; $i++) {
        $editor.Refresh()
        if ($editor.HasExited) { throw 'Settings closed during launch' }
        $window = $editor.MainWindowHandle
        if ($window -ne 0) { break }
        Start-Sleep -Milliseconds 100
    }
    if ($window -eq 0) { throw 'No settings window' }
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
} finally {
    if ($editor -and !$editor.HasExited) { $editor.Kill(); $editor.WaitForExit() }
    foreach ($name in $saved.Keys) {
        if ($null -eq $saved[$name]) { $key.DeleteValue($name,$false) }
        else { $key.SetValue($name,$saved[$name]) }
    }
    $key.Dispose()
}
