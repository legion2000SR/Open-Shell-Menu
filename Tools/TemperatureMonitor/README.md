# Windows 11 CPU/GPU temperature overlay (prototype)

This is an optional, standalone PowerShell/WinForms prototype. It is **not yet integrated into the Open-Shell installer or settings**. It places a small text-only window just above the right edge of the desktop work area, rather than embedding controls into the Windows 11 taskbar. It may overlap other applications or appear on a different display if the pointer moves between monitors.

## Run

From a local checkout, launch with Windows PowerShell 5.1:

```powershell
powershell.exe -NoProfile -STA -File .\Tools\TemperatureMonitor\TemperatureMonitor.ps1
```

Use the right-click menu to exit. Do not run as administrator unless your own sensor provider requires it.

## Sensors

- CPU temperature: requires LibreHardwareMonitor's WMI provider to be available at `root/LibreHardwareMonitor` and to expose a matching CPU sensor.
- GPU temperature: uses a matching LibreHardwareMonitor GPU sensor, or falls back to NVIDIA's `nvidia-smi.exe` if available on PATH.
- Missing or unsupported sensors display `N/A`; no fabricated readings.
- Polls every two seconds. Sensor enumeration and `nvidia-smi` are synchronous; this prototype needs an asynchronous worker before production use.

## Known limitations and release gates

- The window is taskbar-adjacent, **not inside** the Windows 11 taskbar.
- No AMD/Intel GPU fallback unless LibreHardwareMonitor exposes the corresponding sensor.
- No automatic startup, installer integration, or configurable positioning.
- Verify Windows 11 24H2/25H2/newer, multi-monitor, mixed DPI, taskbar auto-hide, Explorer restarts, and sleep/resume.
- Check sensor-provider performance and UI responsiveness; avoid blocking the UI thread in a production implementation.
- Do not claim validation or ship as a default feature before testing on a Windows 11 desktop.
