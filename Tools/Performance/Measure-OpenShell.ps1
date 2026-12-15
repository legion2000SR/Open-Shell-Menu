#Requires -Version 5.1
<#
.SYNOPSIS
  Interactive Open-Shell L2K Fork menu-opening and memory benchmark.
.DESCRIPTION
  Run in a logged-in Windows desktop session with Open-Shell installed and running.
  Ctrl+Esc must be configured to open Open-Shell's menu. The script measures the
  time from key injection until the OpenShell.CMenuContainer HWND becomes visible.
  It also samples StartMenu.exe process memory, CPU time, handle and thread counts.
  It does not measure cold-start process launch, render-to-first-pixel or GPU work.
  Run the same script on master and on the optimisation PR with identical settings.
.EXAMPLE
  pwsh -NoProfile -File Tools/Performance/Measure-OpenShell.ps1 -Iterations 50 -OutputDirectory .\perf-results
#>
[CmdletBinding()]
param(
    [ValidateRange(1, 500)][int]$Iterations = 30,
    [ValidateRange(1, 300)][int]$IdleSamples = 20,
    [ValidateRange(100, 10000)][int]$SampleIntervalMs = 500,
    [ValidateRange(100, 10000)][int]$OpenTimeoutMs = 2000,
    [string]$OutputDirectory = '.\perf-results',
    [string]$BuildLabel = 'unspecified',
    [ValidateRange(0,100)][int]$WarmupIterations = 10
)

$ErrorActionPreference = 'Stop'
if (-not [Environment]::UserInteractive) { throw 'An interactive Windows desktop is required.' }

if (-not ('L2KPerf.Native' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace L2KPerf {
    public static class Native {
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        public static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte virtualKey, byte scan, uint flags, UIntPtr extraInfo);
        public static void CtrlEsc() {
            keybd_event(0x11, 0, 0, UIntPtr.Zero);
            keybd_event(0x1B, 0, 0, UIntPtr.Zero);
            keybd_event(0x1B, 0, 2, UIntPtr.Zero);
            keybd_event(0x11, 0, 2, UIntPtr.Zero);
        }
        public static void Escape() {
            keybd_event(0x1B, 0, 0, UIntPtr.Zero);
            keybd_event(0x1B, 0, 2, UIntPtr.Zero);
        }
        public static bool MenuVisible() {
            IntPtr hwnd = FindWindow("OpenShell.CMenuContainer", null);
            return hwnd != IntPtr.Zero && IsWindowVisible(hwnd);
        }
    }
}
'@
}

function Read-Stats {
    $procs = @(Get-Process -Name StartMenu -ErrorAction SilentlyContinue | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId)
    if ($procs.Count -eq 0) { throw 'StartMenu.exe is not running.' }
    $private = [long]0; $working = [long]0; $handles = 0; $threads = 0; $cpu = [double]0
    foreach ($p in $procs) {
        $p.Refresh()
        $private += [long]$p.PrivateMemorySize64
        $working += [long]$p.WorkingSet64
        $handles += [int]$p.HandleCount
        $threads += [int]$p.Threads.Count
        if ($null -ne $p.CPU) { $cpu += [double]$p.CPU }
    }
    [pscustomobject]@{
        Timestamp = (Get-Date).ToString('o')
        PrivateBytes = $private
        WorkingSetBytes = $working
        Handles = $handles
        Threads = $threads
        CpuSeconds = $cpu
    }
}
function Get-StatsSummary([object[]]$samples) {
    if ($samples.Count -eq 0) { throw 'No valid samples.' }
    $pvt = @($samples | ForEach-Object { $_.PrivateBytes })
    $ws = @($samples | ForEach-Object { $_.WorkingSetBytes })
    [ordered]@{
        AveragePrivateMiB = [math]::Round((($pvt | Measure-Object -Average).Average / 1MB), 3)
        PeakPrivateMiB = [math]::Round((($pvt | Measure-Object -Maximum).Maximum / 1MB), 3)
        AverageWorkingSetMiB = [math]::Round((($ws | Measure-Object -Average).Average / 1MB), 3)
        PeakWorkingSetMiB = [math]::Round((($ws | Measure-Object -Maximum).Maximum / 1MB), 3)
    }
}
function Get-Percentile([double[]]$sorted, [double]$percentile) {
    if ($sorted.Length -eq 0) { return $null }
    $index = [int][math]::Ceiling(($percentile / 100.0) * $sorted.Length) - 1
    return [math]::Round($sorted[[math]::Max(0, $index)], 3)
}

# Establish a quiet, reproducible state. Do not close user applications.
if ([L2KPerf.Native]::MenuVisible()) { throw 'Close the Open-Shell menu before benchmarking.' }
$session = (Get-Process -Id $PID).SessionId
$process = @(Get-Process StartMenu | Where-Object SessionId -eq $session)
if ($process.Count -ne 1) { throw 'Expected one StartMenu process in current session.' }
$binary = $process[0].Path
$installDir = Split-Path -Parent $binary
$binaryHash = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
$installedBytes = (Get-ChildItem -LiteralPath $installDir -File -Recurse -ErrorAction Stop | Measure-Object Length -Sum).Sum
$cpuName = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name
$os = Get-CimInstance Win32_OperatingSystem
$baseline = Read-Stats
$idleWatch = [Diagnostics.Stopwatch]::StartNew()
$idle = @()
for ($i = 0; $i -lt $IdleSamples; $i++) {
    $idle += Read-Stats
    Start-Sleep -Milliseconds $SampleIntervalMs
}

$idleWatch.Stop()
$idleEnd = Read-Stats
$idleCpu = [math]::Round(100 * ($idleEnd.CpuSeconds - $baseline.CpuSeconds) / $idleWatch.Elapsed.TotalSeconds / [Environment]::ProcessorCount, 4)
$latencies = [System.Collections.Generic.List[double]]::new()
$measurements = @()
for ($i = 1; $i -le ($Iterations + $WarmupIterations); $i++) {
    if ([L2KPerf.Native]::MenuVisible()) { throw "Menu still visible before trial $i. Close it and retry." }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    [L2KPerf.Native]::CtrlEsc()
    $found = $false
    while ($sw.ElapsedMilliseconds -lt $OpenTimeoutMs) {
        if ([L2KPerf.Native]::MenuVisible()) { $found = $true; break }
        Start-Sleep -Milliseconds 1
    }
    $sw.Stop()
    if (-not $found) {
        [L2KPerf.Native]::Escape()
        throw "Trial ${i}: Open-Shell menu did not become visible within $OpenTimeoutMs ms. Verify Ctrl+Esc opens Open-Shell (not Windows Start), the interactive session, and the Start menu configuration. No latency result was recorded."
    }
    if ($i -gt $WarmupIterations) {
        $latencies.Add($sw.Elapsed.TotalMilliseconds)
        $measurements += (Read-Stats | Select-Object *, @{Name='LatencyMs';Expression={$sw.Elapsed.TotalMilliseconds}})
    }
    [L2KPerf.Native]::Escape()
    $closed = $false
    $closeWatch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($closeWatch.ElapsedMilliseconds -lt $OpenTimeoutMs) {
        if (-not [L2KPerf.Native]::MenuVisible()) { $closed = $true; break }
        Start-Sleep -Milliseconds 5
    }
    if (-not $closed) { throw "Trial ${i}: menu did not close cleanly." }
    Start-Sleep -Milliseconds 150
}
$orderedTimes = [double[]]@($latencies | Sort-Object)
$final = Read-Stats
$summary = [ordered]@{
    Benchmark = 'LegionShell / upstream Open-Shell interactive menu visible latency'
    BuildLabel = $BuildLabel
    BinarySHA256 = $binaryHash
    BinaryVersion = (Get-Item -LiteralPath $binary).VersionInfo.FileVersion
    CPU = $cpuName
    LogicalProcessors = [Environment]::ProcessorCount
    OSVersion = $os.Version
    OSBuild = $os.BuildNumber
    InstalledMiB = [math]::Round($installedBytes / 1MB, 3)
    IdleCpuPercent = $idleCpu
    WarmupIterations = $WarmupIterations
    Timestamp = (Get-Date).ToString('o')
    Iterations = $Iterations
    IdleSamples = $IdleSamples
    SampleIntervalMs = $SampleIntervalMs
    MenuOpenLatencyMs = [ordered]@{
        Min = [math]::Round($orderedTimes[0], 3)
        Median = (Get-Percentile $orderedTimes 50)
        P95 = (Get-Percentile $orderedTimes 95)
        Max = [math]::Round($orderedTimes[$orderedTimes.Length - 1], 3)
    }
    IdleMemory = (Get-StatsSummary $idle)
    DuringMenuMemory = (Get-StatsSummary $measurements)
    PrivateMemoryGrowthMiB = [math]::Round(($final.PrivateBytes - $baseline.PrivateBytes) / 1MB, 3)
    CpuSecondsGrowth = [math]::Round($final.CpuSeconds - $baseline.CpuSeconds, 4)
    Note = 'Key-injection to HWND visible, not first pixel; measures all StartMenu.exe processes. Repeat with same OS, user settings, warmup and hardware.'
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$json = Join-Path $OutputDirectory "l2k-perf-$stamp.json"
$csv = Join-Path $OutputDirectory "l2k-perf-$stamp.csv"
$summary | ConvertTo-Json -Depth 6 | Set-Content -Path $json -Encoding UTF8
$measurements | Export-Csv -Path $csv -NoTypeInformation -Encoding UTF8
$summary | ConvertTo-Json -Depth 6
Write-Host "Saved summary: $json"
Write-Host "Saved process samples: $csv"
