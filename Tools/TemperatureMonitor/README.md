# Native taskbar CPU/GPU temperature monitor (experimental)

This feature is under development on `feature/native-temperature-monitor`. It is designed for
Windows 11 with the modern taskbar. **The native integration has not yet been tested on a
Windows 11 desktop.** Do not mistake a successful compile for a working installation.

## Architecture

- `Src/StartMenu/StartMenuDLL/NativeTemperatureTaskbar.cpp` creates a small **native
  Win32 child window inside Explorer's primary `Shell_TrayWnd`** on the existing
  Open-Shell taskbar thread. It renders `CPU 45°C  GPU 38°C` by GDI; it does
  not load .NET, probe sensors or perform blocking I/O on Explorer's UI thread.
- `Tools/TemperatureMonitor/NativeSensorHost` uses bundled
  `LibreHardwareMonitorLib` to read CPU and GPU temperatures in a separate,
  non-elevated process. Open-Shell launches it with `--native --parent <pid>`.
  It opens sensors only while monitoring is enabled, closes them when disabled,
  and retries failed hardware initialization after a 30-second backoff.
- The helper finds the Explorer-owned `OpenShell.NativeTemperature` window
  and submits only a validated 12-byte temperature packet over `WM_COPYDATA`
  with a 150 ms timeout. Missing data appears as `N/A`.
- The native window positions itself just before `TrayNotifyWnd` when it is
  present. On modern Windows 11 layouts without that anchor, it tries a
  conservative right-edge inset, hiding on narrow taskbars. The fallback cannot
  guarantee it will not overlap notification icons. Updates, screen changes and
  high-DPI scaling are handled by periodically rechecking the layout.
- The UI is destroyed and its window class unregistered when Open-Shell exits.
  On a new Explorer process, Open-Shell re-initializes its taskbar hook.

**Windows 11 does not expose an officially supported custom taskbar text-widget
API.** This approach is a native Open-Shell taskbar child, but is an *unsupported
Explorer customization* and Windows updates can alter the window hierarchy
or z-order. It does not yet reserve a guaranteed slot in Microsoft's XAML taskbar
layout, so overlap or hidden content remains a release-blocking test risk.

## Settings

Open **Open-Shell Menu Settings → Temperature Monitor**:

- Enable or disable the temperature display.
- Show CPU, GPU, or both.
- Set refresh interval (1–30 seconds; default: 2 seconds). Stale-value
  detection accounts for this interval, including 30-second polling.
- Set the warning temperature (default: 85°C).
- Choose normal text and high-temperature colours, and toggle the tooltip.

Changes are stored under
`HKCU\Software\OpenShell\StartMenu\Settings` and reloaded by
the normal Open-Shell settings mechanism. Clicking the native readout opens
Open-Shell Settings. The legacy floating widget remains available only if the
helper is launched manually **without** `--native`.

## Building

- Open-Shell's `StartMenuDLL.vcxproj` now includes the native Win32 source.
- The build workflow compiles the Windows binaries, publishes the self-contained
  x64 sensor host and packages it beside `StartMenu.exe` in the x64 MSI.
- The workflow additionally extracts the final setup EXE, verifies that
  `StartMenu.exe`, `StartMenuDLL.dll` and `NativeSensorHost.exe`
  are present, and has a clean Windows silent-install smoke test.
- The feature is supported only in the x64 Windows 11 package for now.
  Existing x86/ARM64 installers do not bundle this x64 helper.

The PowerShell prototype `TemperatureMonitor.ps1` is retained as a standalone
diagnostic, not used by the native integration.

## Release gates (not yet complete)

Validate on actual Windows 11 24H2, 25H2 and later: sensor readings for Intel
Core Ultra 9 285K, AMD CPUs and NVIDIA/AMD/Intel GPUs; visibility and positioning
against the notification cluster; taskbar auto-hide; Explorer restart/reload;
multi-monitor and 100–200% mixed DPI; sleep/resume; failure of the helper or
sensor library; and installer upgrade/repair from older Open-Shell versions.
Keep the branch unmerged until these tests pass.
