# Run after exiting LegionShell. Leave the new instance open unless testing in CI.
[CmdletBinding()]
param(
    [string]$Executable = "$env:ProgramFiles\LegionShell\StartMenu.exe",
    [switch]$CloseAfterTest,
    [switch]$SignIn,
    [switch]$FullSettings,
    [int]$TrayWaitSeconds = 0
)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name StartMenu -ErrorAction SilentlyContinue |
    Where-Object SessionId -eq (Get-Process -Id $PID).SessionId) {
    throw 'Exit the running LegionShell Start menu before measuring startup.'
}
if (!('MenuStartup' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MenuStartup {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)]
  static extern IntPtr FindWindow(string cls, string title);
  [DllImport("user32.dll")]
  static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)]
  static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wp,
      IntPtr lp, uint flags, uint timeout, out IntPtr result);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)]
  static extern IntPtr GetProp(IntPtr window, string name);
  public static long Timing(string name) {
    return GetProp(FindWindow("OpenShellMenu.CStartHookWindow", "StartHookWindow"),
      "LegionShell." + name).ToInt64();
  }
  public static bool Ready(uint expected) {
    IntPtr hwnd = FindWindow("OpenShellMenu.CStartHookWindow", "StartHookWindow");
    uint pid;
    IntPtr result;
    return hwnd != IntPtr.Zero && GetWindowThreadProcessId(hwnd, out pid) != 0 &&
      pid == expected && SendMessageTimeout(hwnd, 0, IntPtr.Zero, IntPtr.Zero,
        2, 1000, out result) != IntPtr.Zero;
  }
}
'@
}
$info = [Diagnostics.ProcessStartInfo]::new((Resolve-Path $Executable).Path)
$info.UseShellExecute = $false
if ($SignIn) { $info.Arguments = '-startup' }
if ($FullSettings) { $info.EnvironmentVariables['LEGIONSHELL_PROFILE_FULL'] = '1' }
else { $info.EnvironmentVariables.Remove('LEGIONSHELL_PROFILE_FULL') }
$origin = [Diagnostics.Stopwatch]::GetTimestamp()
$info.EnvironmentVariables['LEGIONSHELL_STARTUP_TICKS'] = "$origin"
$controller = [Diagnostics.Process]::Start($info)
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    do {
        if ($controller.HasExited) { throw "StartMenu exited during startup with $($controller.ExitCode)" }
        if ([MenuStartup]::Ready($controller.Id) -and [MenuStartup]::Timing('PumpUs') -gt 0) { break }
        Start-Sleep -Milliseconds 10
    } while ([DateTime]::UtcNow -lt $deadline)
    $elapsed = ([Diagnostics.Stopwatch]::GetTimestamp() - $origin) * 1000.0 / [Diagnostics.Stopwatch]::Frequency
    $start = [MenuStartup]::Timing('InitStartUs')
    $end = [MenuStartup]::Timing('InitEndUs')
    $pump = [MenuStartup]::Timing('PumpUs')
    if (![MenuStartup]::Ready($controller.Id) -or $start -le 0 -or $end -lt $start -or $pump -lt $end) {
        throw 'No responsive controller with valid startup timings.'
    }
    [pscustomobject]@{
        BeforeSettingsMs = $start / 1000.0
        SettingsAndTranslationsMs = ($end - $start) / 1000.0
        ControllerSetupMs = ($pump - $end) / 1000.0
        MessageLoopMs = $pump / 1000.0
        ResponsiveMs = [math]::Round($elapsed, 2)
    }
    if ($TrayWaitSeconds -gt 0) {
        $log = Join-Path $env:LOCALAPPDATA 'OpenShell\TemperatureMonitor.log'
        $until = [DateTime]::UtcNow.AddSeconds($TrayWaitSeconds)
        do {
            $events = @(Get-Content $log -Tail 100 -ErrorAction SilentlyContinue |
                Where-Object { $_ -like "*Startup $origin *" })
            if ($events -match 'first-reading') { break }
            Start-Sleep -Milliseconds 200
        } while ([DateTime]::UtcNow -lt $until)
        $events | ForEach-Object { Write-Host $_ }
        if (!($events -match 'first-reading')) { Write-Host 'No valid sensor reading during this interval.' }
    }
    if ($CloseAfterTest) {
        $quit = Start-Process -FilePath $Executable -ArgumentList '-exit' -PassThru
        if (!$quit.WaitForExit(10000) -or !$controller.WaitForExit(15000) -or $controller.ExitCode -ne 0) {
            throw 'Start menu failed to exit cleanly.'
        }
    }
} finally {
    if ($CloseAfterTest -and !$controller.HasExited) { $controller.Kill() }
    $controller.Dispose()
}
