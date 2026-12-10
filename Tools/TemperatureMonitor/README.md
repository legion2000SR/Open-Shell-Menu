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
- If CPU sensors remain unavailable, Open-Shell can offer to install the
  **official PawnIO 2.2.0 driver**. This is optional, requires explicit
  confirmation and Windows administrator approval, and does not install
  another temperature-monitoring program.
- You can also choose **Set up CPU sensor access (PawnIO)...** by
  right-clicking either active temperature tray icon. Declining the automatic
  prompt suppresses it on later starts; the manual option remains available.

## Architecture

The sensor helper runs out of process using bundled
LibreHardwareMonitorLib 0.9.6. No separate LibreHardwareMonitor desktop
program or HWiNFO installation is needed. The experimental HAWK backend
was rolled back because it caused CPU and GPU readings to become unavailable.
The sensor worker does not block Explorer and sensors close when disabled.
CPU hardware readings may require the separate **system-level PawnIO
driver**, not another desktop monitor application. The Open-Shell installer
includes a copy of the official signed PawnIO 2.2.0 setup as a dormant
file in the Open-Shell installation folder. No driver is installed until the
user explicitly chooses Yes in Open-Shell and approves Windows UAC.
The bundled setup is verified against the upstream SHA-256 checksum
`1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032`.
This permits offline consent after Open-Shell has been installed.
Open-Shell does not disable Windows security features to gain access.

CPU readings prefer CPU package/die sensors. If those names are absent,
the reader tries documented CPU core names, then uses the highest actual
temperature reported by the CPU hardware object. It never substitutes
motherboard/ACPI thermal-zone temperatures or invents readings.

Missing CPU values are logged, but they no longer cause the entire sensor
backend to reopen repeatedly and interrupt working GPU readings. There is
no dependency on another monitoring program or WMI publisher.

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

If GPU temperature works but CPU shows N/A, the CPU may be detected
without permission to read its hardware temperature registers. The first
time this happens, Open-Shell offers the bundled PawnIO driver setup
with explicit Yes/No consent and Windows UAC. You can decline without
losing GPU monitoring. After success, Open-Shell reopens its sensors once.
If the installer asks for a reboot, reboot Windows before retrying.

If CPU still shows N/A after PawnIO is installed, low-level access may
require an elevated sensor process or CPU-specific support. The driver is
not configured for unrestricted non-administrator access. A successful
build or driver installation does **not** establish that your Intel Core Ultra
9 285K temperatures are available, and we never invent temperatures.

PawnIO is a shared Windows system driver. Uninstalling Open-Shell removes
its bundled copy of the driver setup but does not automatically uninstall
the system driver, since other programs may depend on it.

The driver is from the official
[PawnIO.Setup 2.2.0 release](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0).
PawnIO is GPL-2.0-licensed software; see its
[source code and license](https://github.com/namazso/PawnIO).
Open-Shell does not copy or modify Tray-Temps source code.

The helper now searches nested CPU hardware sensors and logs detected CPU
hardware, sensor names, and values to
`%LOCALAPPDATA%\\OpenShell\\TemperatureMonitor.log` (no network telemetry).
Only actual CPU temperature values are accepted; we do not substitute
motherboard thermal-zone readings or distance-to-limit values.
