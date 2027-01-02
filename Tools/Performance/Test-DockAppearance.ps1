[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Executable
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Executable).Path

# Test the same registry types used by the settings dialog and
# right-click preferences. Each process loads fresh committed values.
$dockKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\OpenShell\StartMenu\Settings')
$dockSaved = @{}
foreach ($name in 'ShortcutDockOpacity','ShortcutDockCorners','ShortcutDockLocked') { $dockSaved[$name] = $dockKey.GetValue($name) }
function Check-DockSettings($opacity, $corners, $locked) {
  $check = Start-Process -FilePath $exe -ArgumentList "--verify-dock-settings $opacity $corners $locked" -PassThru
  if (!$check.WaitForExit(15000) -or $check.ExitCode -ne 0) { throw "Dock appearance settings failed to load: $opacity $corners $locked" }
}
try {
  foreach ($name in $dockSaved.Keys) { $dockKey.DeleteValue($name, $false) }
  Check-DockSettings 100 0 0
  $dockKey.SetValue('ShortcutDockOpacity', 73, [Microsoft.Win32.RegistryValueKind]::DWord)
  $dockKey.SetValue('ShortcutDockCorners', 'DockSquare', [Microsoft.Win32.RegistryValueKind]::String)
  $dockKey.SetValue('ShortcutDockLocked', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
  Check-DockSettings 73 1 1
  $dockKey.SetValue('ShortcutDockOpacity', 20, [Microsoft.Win32.RegistryValueKind]::DWord)
  $dockKey.SetValue('ShortcutDockCorners', 'DockRounded', [Microsoft.Win32.RegistryValueKind]::String)
  $dockKey.SetValue('ShortcutDockLocked', 0, [Microsoft.Win32.RegistryValueKind]::DWord)
  Check-DockSettings 20 0 0
  Write-Host "SHORTCUT DOCK APPEARANCE DEFAULTS AND PERSISTED SETTINGS VERIFIED"
} finally {
  foreach ($name in $dockSaved.Keys) {
    if ($null -eq $dockSaved[$name]) { $dockKey.DeleteValue($name, $false) }
    else { $dockKey.SetValue($name, $dockSaved[$name]) }
  }
  $dockKey.Dispose()
}
