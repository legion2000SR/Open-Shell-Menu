# Run only on a disposable x64 Windows runner. Administrative extraction
# does not register an MSI. Do not mix installations on a user's desktop.
param([Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Use a GitHub hosted runner' }
$dir = Join-Path $env:RUNNER_TEMP ('Comparison-' + [guid]::NewGuid().ToString('N'))
$null = New-Item $dir -ItemType Directory
function Get-ReferenceSetup($Repo,$Tag,$Name,$Pin) {
    $uri = "https://github.com/$Repo/releases/download/$Tag"
    if (!$Pin) {
        Invoke-WebRequest "$uri/SHA256SUMS.txt" -OutFile "$dir/checksums.txt"
        $row = (Get-Content "$dir/checksums.txt" -Raw).Trim()
        if ($row -notmatch ('^([a-fA-F0-9]{64})\s+\*?' + [regex]::Escape($Name) + '$')) { throw 'Invalid LegionShell checksum' }
        $Pin = $Matches[1]
    }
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
$base = Get-ReferenceSetup 'legion2000SR/Open-Shell-Menu' 'v0.0.20' 'LegionShell-v0.0.20-Windows-x64.exe' ''
$targets['Upstream'] = Expand-MenuPackage $up 'Upstream'
$targets['Beta20'] = Expand-MenuPackage $base 'Beta20'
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
foreach ($label in $names) {
    $exe = $targets[$label]
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $proc = Start-Process $exe.FullName -ArgumentList '-testsettings' -WorkingDirectory $exe.DirectoryName -PassThru
    try {
        do { Start-Sleep -Milliseconds 10; $proc.Refresh() } until ($proc.HasExited -or $proc.MainWindowHandle -ne 0 -or $timer.ElapsedMilliseconds -gt 12000)
        if ($proc.HasExited -or $proc.MainWindowHandle -eq 0) { Write-Warning "No settings window for $label"; continue }
        $timer.Stop()
        Start-Sleep -Seconds 3
        $proc.Refresh()
        $start = $proc.TotalProcessorTime
        Start-Sleep -Seconds 5
        $proc.Refresh()
        Write-Host ('EDITOR {0} visibleMs={1} privateMiB={2:F2} workingMiB={3:F2} threads={4} cpu5sMs={5:F2}' -f $label,$timer.ElapsedMilliseconds,($proc.PrivateMemorySize64/1MB),($proc.WorkingSet64/1MB),$proc.Threads.Count,($proc.TotalProcessorTime-$start).TotalMilliseconds)
    } finally {
        if (!$proc.HasExited) { $null=$proc.CloseMainWindow(); if (!$proc.WaitForExit(3000)) { $proc.Kill() } }
        $proc.Dispose()
    }
}
