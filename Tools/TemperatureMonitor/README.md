# Open-Shell Windows 11 taskbar temperature monitor (experimental)

This test build displays CPU and GPU temperatures **on top of the visible
Windows 11 taskbar surface**, not in the system tray or a floating window
above the taskbar.

Windows 11 provides no public extension point for reserving arbitrary text
space inside its XAML taskbar. The readout is therefore an independent,
borderless, non-activating companion window placed within the taskbar's
screen rectangle. It is visually part of the taskbar, but not a Microsoft
native element and does not reserve a guaranteed layout slot.

## Architecture

- Open-Shell starts \`NativeSensorHost.exe --taskbar --parent <pid>\` on Windows 11.
- The helper uses bundled \`LibreHardwareMonitorLib\` for CPU package/die
  and GPU-core temperatures. Sensor polling occurs outside Explorer.
- The helper repositions the readout against the real \`Shell_TrayWnd\`
  rectangle on a 300 ms timer, avoiding unnecessary moves.
- When \`TrayNotifyWnd\` is available, the readout sits just to its left.
  Otherwise it leaves a conservative right-hand inset for notification
  icons and the clock. On small or unsupported taskbars it hides rather
  than deliberately cover system controls.
- The window is borderless, does not appear as its own taskbar button,
  and does not steal keyboard focus. Display changes and Explorer
  restarts trigger repositioning.
- The earlier injected native child is retained for diagnostics but
  disabled by default; it could be obscured by the XAML taskbar.
- \`--native\` remains experimental; running the helper without either
  mode remains a standalone floating diagnostic.

## Settings

Use **Open-Shell Menu Settings → Temperature Monitor** or the Start-button
right-click toggle. Show CPU/GPU individually, set refresh rate (1–30s),
warning threshold, colours, and tooltip. Settings are read from
\`HKCU\Software\OpenShell\StartMenu\Settings\`.

No HWiNFO dependency is introduced. If hardware readings cannot be
obtained, they display \`N/A\`.

## Validation

The build can be compiled and packaged in GitHub Actions. CI cannot prove
the display is actually visible or correctly positioned on a real Windows
11 desktop. Test on Windows 11 24H2/25H2 and later, across multiple
resolutions, mixed DPI, Explorer restart, sleep/resume, auto-hide, and
taskbar overflow. Report any overlaps or missing readings. Do not merge
the experimental branch before visual validation.

## Compact display and click behaviour

The taskbar readout is now 174×26 logical pixels for CPU+GPU, or 98×26
when showing one sensor, using an 8pt bold font. The helper checks whether
Windows Explorer's taskbar has moved above the readout in the top-level window
stack, and only then reasserts its topmost position without activating or
stealing keyboard focus. This is still an unsupported visual integration on
Windows 11; confirm it does not cover existing taskbar controls.
