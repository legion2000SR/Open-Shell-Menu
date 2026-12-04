# Standalone Windows 11 temperature display. Run with Windows PowerShell 5.1 -STA.
# Optional: run LibreHardwareMonitor with its WMI interface enabled for CPU sensors.
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Get-Temperature([string]$kind) {
    try {
        $sensors = @(Get-CimInstance -Namespace 'root/LibreHardwareMonitor' -ClassName Sensor -ErrorAction Stop |
            Where-Object { $_.SensorType -eq 'Temperature' -and $_.Value -ge 0 -and $_.Value -lt 150 })
        $pattern = if ($kind -eq 'CPU') { 'CPU Package|CPU Tctl/Tdie|CPU Core' } else { 'GPU Core|GPU Temperature' }
        $sensor = $sensors | Where-Object { $_.Name -match $pattern -and $_.Identifier -match (if ($kind -eq 'CPU') { '/cpu/' } else { '/gpu-' }) } | Select-Object -First 1
        if ($sensor) { return [int][math]::Round($sensor.Value) }
    } catch { } # Hardware monitor not installed or its WMI provider is unavailable.
    if ($kind -eq 'GPU') {
        try {
            $exe = Get-Command nvidia-smi.exe -ErrorAction Stop
            $value = & $exe.Source --query-gpu=temperature.gpu --format=csv,noheader,nounits 2>$null | Select-Object -First 1
            if ($LASTEXITCODE -eq 0 -and "$value" -match '^\s*(\d{1,3})\s*$') {
                $temp = [int]$Matches[1]
                if ($temp -ge 0 -and $temp -lt 150) { return $temp }
            }
        } catch { }
    }
    return $null
}

$form = New-Object System.Windows.Forms.Form
$form.Text = 'Open-Shell temperatures'
$form.FormBorderStyle = 'None'
$form.ShowInTaskbar = $false
$form.TopMost = $true
$form.StartPosition = 'Manual'
$form.BackColor = [System.Drawing.Color]::FromArgb(32,32,32)
$form.ForeColor = [System.Drawing.Color]::White
$form.Width = 170
$form.Height = 28

$label = New-Object System.Windows.Forms.Label
$label.Dock = 'Fill'
$label.TextAlign = 'MiddleCenter'
$label.Font = New-Object System.Drawing.Font('Segoe UI',9)
$label.Text = 'CPU --°C  GPU --°C'
$form.Controls.Add($label)

$menu = New-Object System.Windows.Forms.ContextMenuStrip
$exit = $menu.Items.Add('Exit temperature monitor')
$exit.Add_Click({ $form.Close() })
$form.ContextMenuStrip = $menu

function Update-Position {
    $screen = [System.Windows.Forms.Screen]::FromPoint([System.Windows.Forms.Cursor]::Position)
    $area = $screen.WorkingArea
    # Above the right-hand end of the taskbar, without covering its controls.
    $form.Location = New-Object System.Drawing.Point(($area.Right - $form.Width - 8),($area.Bottom - $form.Height - 4))
}
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 2000
$timer.Add_Tick({
    $cpu = Get-Temperature 'CPU'
    $gpu = Get-Temperature 'GPU'
    $cpuText = if ($null -eq $cpu) { 'N/A' } else { "$cpu°C" }
    $gpuText = if ($null -eq $gpu) { 'N/A' } else { "$gpu°C" }
    $label.Text = "CPU $cpuText   GPU $gpuText"
    Update-Position
})
$form.Add_Shown({ Update-Position; $timer.Start() })
$form.Add_FormClosed({ $timer.Stop(); $timer.Dispose(); $menu.Dispose() })
[System.Windows.Forms.Application]::Run($form)
