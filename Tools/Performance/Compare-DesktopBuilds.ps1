# Run only on a disposable x64 Windows runner. Administrative extraction
# does not register an MSI. Do not mix installations on a user's desktop.
param([Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Use a GitHub hosted runner' }
$dir = Join-Path $env:RUNNER_TEMP ('Comparison-' + [guid]::NewGuid().ToString('N'))
$null = New-Item $dir -ItemType Directory
function Get-ReferenceSetup($Repo,$Tag,$Name,$Pin) {
    $uri = "https://github.com/$Repo/releases/download/$Tag"
    if ($Pin -notmatch '^[0-9a-fA-F]{64}$') { throw 'Missing reference SHA-256' }
    $file = Join-Path $dir $Name
    Invoke-WebRequest "$uri/$Name" -OutFile $file
    if ((Get-FileHash $file).Hash -ne $Pin) { throw "Hash mismatch for $Name" }
    return $file
}
function Expand-MenuPackage($File,$Name) {
    $root = (New-Item "$dir\$Name" -ItemType Directory).FullName
    $app = Join-Path $root 'files'
    $p = Start-Process $File -ArgumentList 'extract64 /qn' -WorkingDirectory $root -PassThru
    if (!$p.WaitForExit(45000) -or $p.ExitCode) { throw "$Name extraction failed" }
    $msi = @(Get-ChildItem "$root\*.msi")
    if ($msi.Count -ne 1) { throw "$Name MSI missing" }
    $p = Start-Process msiexec.exe -ArgumentList ('/a "{0}" /qn TARGETDIR="{1}"' -f $msi[0].FullName,$app) -PassThru
    if (!$p.WaitForExit(60000) -or $p.ExitCode) { throw "$Name administrative extraction failed: $($p.ExitCode)" }
    $exe = @(Get-ChildItem $app -Recurse -Filter StartMenu.exe)
    if ($exe.Count -ne 1) { throw "$Name menu executable missing" }
    return $exe[0]
}
$targets = [ordered]@{}
$up = Get-ReferenceSetup 'Open-Shell/Open-Shell-Menu' 'v4.4.198' 'OpenShellSetup_4_4_198.exe' 'A4D2D4459DE55B5E962BA2A14F7BB794170511649138173DFA72949837B48C3F'
$base = Get-ReferenceSetup 'legion2000SR/Open-Shell-Menu' 'v0.0.23' 'LegionShell-v0.0.23-Windows-x64.exe' '95ebff465115a7912fa1e498c702234cb8d23d6572efc89f0edbee0c9f1475c8'
$targets['Upstream'] = Expand-MenuPackage $up 'Upstream'
$targets['Beta23'] = Expand-MenuPackage $base 'Beta23'
$targets['Candidate'] = Expand-MenuPackage (Resolve-Path $Candidate).Path 'Candidate'
$names = @($targets.Keys)
foreach ($label in $names) {
    $exe = $targets[$label]
    Write-Host "BINARY $label $($exe.VersionInfo.FileVersion) $((Get-FileHash $exe.FullName).Hash)"
}
# -backup loads the real DLL, reads configuration and serialises XML. The
# settings editor is a separate measurement of GUI initialisation and memory.
$rows = foreach ($round in 0..15) {
    foreach ($n in 0..2) {
        $label = $names[($round+$n)%3]
        $exe = $targets[$label]
        $xml = Join-Path $dir "$label.xml"
        Remove-Item $xml -ErrorAction SilentlyContinue
        $psi = [Diagnostics.ProcessStartInfo]::new($exe.FullName,'-backup ' + $xml)
        $psi.WorkingDirectory = $exe.DirectoryName
        $psi.UseShellExecute = $false
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $proc = [Diagnostics.Process]::Start($psi)
        try {
            if (!$proc.WaitForExit(10000)) { throw "Export timeout: $label" }
            $sw.Stop()
            if ($proc.ExitCode -or !(Test-Path $xml) -or !(Get-Item $xml).Length) { throw "Export failed: $label $($proc.ExitCode)" }
            if ($round) { [pscustomobject]@{Build=$label;Round=$round;ExportMs=$sw.Elapsed.TotalMilliseconds;CPUms=$proc.TotalProcessorTime.TotalMilliseconds} }
        } finally { if (!$proc.HasExited) { $proc.Kill() }; $proc.Dispose() }
    }
}
foreach ($label in $names) {
    $data = @($rows | Where-Object Build -eq $label | Sort-Object ExportMs)
    $cpu = @($data.CPUms | Sort-Object)
    Write-Host ('BENCH {0} exportMedianMs={1:F2} exportMaxMs={2:F2} medianCpuMs={3:F2}' -f $label,$data[7].ExportMs,$data[-1].ExportMs,$cpu[7])
}
$rows | Export-Csv -NoTypeInformation -Path "$env:RUNNER_TEMP\menu-comparison.csv"
# Upstream v4.4.198 compiles out -testsettings in BUILD_SETUP. Passing it
# there would follow normal shell startup. Restrict this isolated editor
# measurement to versions that implement the switch in the shipped binary.
$editors = @('Beta23','Candidate')
$editorRows = foreach ($round in 0..3) {
    foreach ($n in 0..1) {
        $label = $editors[($n+$round)%2]
        $exe = $targets[$label]
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $proc = Start-Process $exe.FullName -ArgumentList '-testsettings' -WorkingDirectory $exe.DirectoryName -PassThru
        try {
            do { Start-Sleep -Milliseconds 10; $proc.Refresh() } until ($proc.HasExited -or $proc.MainWindowHandle -ne 0 -or $timer.ElapsedMilliseconds -gt 12000)
            if ($proc.HasExited -or $proc.MainWindowHandle -eq 0) { throw "No settings window for $label" }
            $timer.Stop()
            if ($round -eq 0) { continue } # warm both editors before sampling either
            Start-Sleep -Seconds 3
            $proc.Refresh()
            $start = $proc.TotalProcessorTime
            Start-Sleep -Seconds 5
            $proc.Refresh()
            if ($proc.HasExited -or $proc.MainWindowHandle -eq 0) { throw "Settings window closed during sampling for $label" }
            [pscustomobject]@{
                Build=$label; Round=$round; VisibleMs=$timer.Elapsed.TotalMilliseconds
                PrivateMiB=$proc.PrivateMemorySize64/1MB; WorkingMiB=$proc.WorkingSet64/1MB
                Threads=$proc.Threads.Count; Cpu5sMs=($proc.TotalProcessorTime-$start).TotalMilliseconds
            }
        } finally {
            if (!$proc.HasExited) { $null=$proc.CloseMainWindow(); if (!$proc.WaitForExit(3000)) { $proc.Kill(); $proc.WaitForExit() } }
            $proc.Dispose()
        }
    }
}
$editorRows | Export-Csv -NoTypeInformation -Path "$env:RUNNER_TEMP\editor-comparison.csv"
foreach ($label in $editors) {
    $data = @($editorRows | Where-Object Build -eq $label)
    if ($data.Count -ne 3) { throw "Incomplete editor measurements for $label" }
    $median = foreach ($field in @('VisibleMs','PrivateMiB','WorkingMiB','Threads','Cpu5sMs')) {
        ($data.$field | Sort-Object)[1]
    }
    Write-Host ('EDITOR {0} n=3 medianVisibleMs={1:F2} privateMiB={2:F2} workingMiB={3:F2} threads={4} cpu5sMs={5:F2}' -f $label,$median[0],$median[1],$median[2],$median[3],$median[4])
}

# Exercise actual menu opens in a separate process for each extracted DLL.
# No Explorer hooks or user keyboard events. Compare both run orders.
$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'MSVC x64 unavailable' }
Push-Location $dir
try {
    & cmd.exe /d /c ('call "{0}\VC\Auxiliary\Build\vcvars64.bat" && cl.exe /nologo /O2 /EHsc /std:c++17 "{1}\MenuProbe.cpp" /link user32.lib ole32.lib psapi.lib' -f $vs,$PSScriptRoot)
    if ($LASTEXITCODE) { throw 'Menu probe build failed' }
} finally { Pop-Location }
$attempts = @('Upstream','Beta23','Candidate','Candidate','Beta23','Upstream')
$run = 0
# Set only the first-run marker on this disposable runner. Otherwise the
# first ToggleStartMenu call can open the style chooser instead of Start.
$profileKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\OpenShell\StartMenu')
$setMarker = $null -eq $profileKey.GetValue('ShowedStyle2')
try {
    if ($setMarker) { $profileKey.SetValue('ShowedStyle2',1,[Microsoft.Win32.RegistryValueKind]::DWord) }
    $opens = foreach ($label in $attempts) {
        $run += 1
        $folder = $targets[$label].DirectoryName
        $probe = Join-Path $folder 'MenuProbe.exe'
        Copy-Item "$dir\MenuProbe.exe" $probe -Force
        $output = Join-Path $dir "probe-$run.txt"
        $proc = Start-Process $probe -WorkingDirectory $folder -PassThru -RedirectStandardOutput $output
        try {
            if (!$proc.WaitForExit(85000)) { throw "Menu probe timed out for $label" }
            $lines = @(Get-Content -LiteralPath $output)
            if ($proc.ExitCode) {
                Write-Host ($lines -join [Environment]::NewLine)
                throw "Menu probe $label failed with code $($proc.ExitCode)"
            }
            $timings = @($lines | Where-Object { $_ -match '^OPEN \d+ [0-9.]+$' })
            $idle = @($lines | Where-Object { $_ -match '^IDLE [0-9.]+ [0-9.]+ [0-9.]+$' })
            $warmResources = @($lines | Where-Object { $_ -match '^WARM [0-9.]+ \d+ \d+ \d+$' })
            $endResources = @($lines | Where-Object { $_ -match '^END [0-9.]+ \d+ \d+ \d+$' })
            if ($timings.Count -ne 51 -or $idle.Count -ne 1 -or $warmResources.Count -ne 1 -or $endResources.Count -ne 1) { throw 'Incomplete menu probe' }
            $before = $warmResources[0] -split ' '
            $after = $endResources[0] -split ' '
            $stats = $idle[0] -split ' '
            foreach ($line in $timings) {
                $part = $line -split ' '
                [pscustomobject]@{ Build=$label;Run=$run;Iteration=[int]$part[1];OpenMs=[double]$part[2]
                    PrivateMiB=[double]$stats[1];WorkingMiB=[double]$stats[2];IdleCpu10sMs=[double]$stats[3]
                    WarmPrivateMiB=[double]$before[1]; EndPrivateMiB=[double]$after[1]
                    WarmHandles=[int]$before[2]; EndHandles=[int]$after[2]
                    WarmGdi=[int]$before[3]; EndGdi=[int]$after[3]
                    WarmUser=[int]$before[4]; EndUser=[int]$after[4] }
            }
        } finally {
            if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
            $proc.Dispose()
        }
    }
} finally {
    if ($setMarker) { $profileKey.DeleteValue('ShowedStyle2',$false) }
    $profileKey.Dispose()
}
$opens | Export-Csv -NoTypeInformation -Path "$env:RUNNER_TEMP\menu-opens.csv"
foreach ($label in $names) {
    $warm = @($opens | Where-Object { $_.Build -eq $label -and $_.Iteration -gt 0 } | Sort-Object OpenMs)
    $idle = @($opens | Where-Object { $_.Build -eq $label -and $_.Iteration -eq 0 })
    if ($warm.Count -ne 100 -or $idle.Count -ne 2) { throw 'Incomplete menu comparison' }
    Write-Host ('PROBE {0} simulated taskbar n=100 warmMedianMs={1:F3} p95Ms={2:F3} meanIdlePrivateMiB={3:F2} workingMiB={4:F2} cpu10sMs={5:F2}' -f $label,
        (($warm[49].OpenMs+$warm[50].OpenMs)/2),$warm[94].OpenMs,
        ($idle | Measure-Object PrivateMiB -Average).Average,($idle | Measure-Object WorkingMiB -Average).Average,
        ($idle | Measure-Object IdleCpu10sMs -Average).Average)
}

foreach ($entry in ($opens | Where-Object Iteration -eq 0)) {
    Write-Host ('ENDURANCE {0} run={1} afterWarmup=40 additionalOpens privateDeltaMiB={2:F3} handleDelta={3} gdiDelta={4} userDelta={5}' -f
        $entry.Build,$entry.Run,($entry.EndPrivateMiB-$entry.WarmPrivateMiB),($entry.EndHandles-$entry.WarmHandles),
        ($entry.EndGdi-$entry.WarmGdi),($entry.EndUser-$entry.WarmUser))
}
