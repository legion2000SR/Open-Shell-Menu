# Open-Shell CPU/GPU temperature monitor (Windows 11 experimental)

The Windows 11 integration now uses real **notification-area icons** rather
than a taskbar overlay or a custom Explorer child window. Two small icons
show live CPU and GPU temperatures (or "--" if the reading is unavailable).
Hover to see the full temperature in Celsius and the hardware sensor name.

## Usage

- Enable the temperature monitor in Open-Shell Settings -> Temperature Monitor.
- Select CPU and/or GPU, 1-30-second refresh, warning threshold and colours.
- Right-click a temperature icon to toggle the CPU/GPU readings, enable or
  disable monitoring, or open Open-Shell Settings.
- Double-click a temperature icon to open Open-Shell Settings.
- On Windows 11, new system-tray icons may first be in the hidden-icons
  overflow menu. Expand the up-arrow and move both temperature icons into
  the visible tray, or use the taskbar's system-tray icon settings.
- Open-Shell launches NativeSensorHost.exe with --tray, not --taskbar.
  There is no floating window, taskbar overlay or Explorer UI injection.
- Turning monitoring off removes **both** tray icons completely and stops
  hardware polling. No placeholder or OFF icon remains.
- Re-enable monitoring through Open-Shell Settings -> Temperature Monitor,
  or right-click the Open-Shell Start button and check
  "Show CPU/GPU temperatures". Both controls read the same saved setting.

## Architecture

The sensor helper runs out of process, using bundled
LibreHardwareMonitorLib 0.9.6. No HWiNFO dependency is required. The
sensor thread does not block Explorer or the Windows Forms tray UI,
and sensors are closed when monitoring is disabled. A failed hardware
initialisation is retried after 30 seconds.

CPU readings prefer CPU package/die sensors. If those names are absent,
the reader tries documented CPU core names, then uses the highest actual
temperature reported by the CPU hardware object. It never substitutes
motherboard/ACPI thermal-zone temperatures or invents readings.

If direct CPU hardware access fails, the tray helper also looks for a genuine
CPU temperature published over WMI by an **already running official Libre
Hardware Monitor** instance with its WMI interface enabled. It accepts only
CPU-associated temperature sensors, never arbitrary motherboard thermal
zones. This is optional and never starts or installs an external application.

For genuine missing CPU readings, local diagnostics include available CPU
temperature sensor names at:
%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log
This is a local log, not telemetry.

## Building and validation

GitHub Actions builds the x64 helper and packages it into the x64
Windows installer. CI cannot test a user's hardware readings or
confirm taskbar corner-overflow pinning, which needs desktop testing.

The old overlay and native taskbar child implementation are retained
for manual diagnostics only; neither is launched during normal operation.
Keep this feature branch unmerged until verified on Windows 11.

## Troubleshooting CPU N/A

If GPU temperature works but CPU still shows N/A, the CPU may not be
accessible through LibreHardwareMonitor's driver. Version 0.9.6 uses the
PawnIO hardware-access driver for many CPU sensors, which **this Open-Shell
installer does not install**. The absence of PawnIO cannot be fixed by
continually reopening the sensor reader.

To test this safely, launch the official Libre Hardware Monitor desktop app
from https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases
and allow it to install/update the official PawnIO driver if prompted.
Administrator access may be required for CPU sensors. Do **not** disable
Windows memory integrity or install untrusted drivers as a workaround.
Reopen Open-Shell after completing the driver setup. If the official app
cannot read CPU temperatures either, capture its diagnostic report and
the Open-Shell log rather than claiming a temperature that is not present.

The helper now searches nested CPU hardware sensors and logs detected CPU
hardware, sensor names, and values to
`%LOCALAPPDATA%\\OpenShell\\TemperatureMonitor.log` (no network telemetry).
Only actual CPU temperature values are accepted; we do not substitute
motherboard thermal-zone readings or distance-to-limit values.
