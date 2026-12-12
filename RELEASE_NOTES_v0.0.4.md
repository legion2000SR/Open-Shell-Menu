# Open-Shell L2K Fork v0.0.4 — System Information Accessibility Fix

**Windows x64 preview · 12 December 2026 · Independent community fork**

This update addresses reports that **System Information...** was missing from the temperature-tray context menu even though its source code was present. The earlier installer did not verify the actual menu in the packaged helper, and older test installations could leave an outdated sensor helper running.

## Changes since v0.0.3

- **New Start-button shortcut:** Right-click the Open-Shell Start button to choose **System Information...**. This gives a second, visible route to the bundled hardware viewer, even if the temperature icons are hidden or disabled. The command appears on Windows 11 when the bundled helper is installed.
- **New standalone hardware viewer:** Run `NativeSensorHost.exe --system-info` in the Open-Shell installation directory to open System Information without starting temperature monitoring or requiring a second application.
- **Verified tray commands:** CI now launches the packaged sensor helper in a no-polling test mode and checks that **both real NotifyIcon menus** include **System Information...**. Builds fail if that action disappears.
- **More useful diagnostics:** The monitor logs the running helper path and whether both tray menus contain the System Information entry. This helps diagnose a stale or incorrectly installed sensor helper.
- **Versioned upgrade:** The MSI and bootstrapper use a newer version than v0.0.3, so Windows Installer can replace older release/test binaries.
- **Updated troubleshooting documentation:** Explains the Open-Shell tray-icon tooltips, previous helper instances, and alternate ways to launch the viewer.

The hardware viewer still provides a read-only overview, Windows and architecture information, CPU/GPU, memory, motherboard/BIOS, disks and network information. It reads WMI only on opening/refresh; **Refresh** and **Copy summary** remain supported. No hardware inventory is uploaded.

## Other features retained

All v0.0.3 features remain: Start-button Run, Task Manager, standard/admin Command Prompt, standard/admin PowerShell, integrated CPU/GPU temperature icons and colour settings, Windows 11 multi-monitor/DPI protections, optional sensor access, L2K installer branding and licence attribution, and the user-temp MSI extraction fix.

## Validation and known limitations

Automated Windows CI compiles and packages the Windows installer, verifies MSI licence attribution and extraction, validates the bundled sensor executable, and checks both actual tray context menus. This is **not** proof that a user has installed the updated build, that every Windows desktop displays the icon as expected, or that all WMI fields are available.

An old `NativeSensorHost.exe` process may remain active after an upgrade. If the menu is still absent, end only the old sensor-helper process from Task Manager, then restart Open-Shell or sign out/in. Do not terminate Explorer or the entire Start menu to troubleshoot sensor icons. For details see `Tools/TemperatureMonitor/README.md`.

This is a prerelease preview; no unmeasured RAM or Start-menu latency advantage over upstream is claimed. Original Classic Shell/Open-Shell credits and licences are preserved. The fork is independent, not an official upstream Open-Shell distribution.

**Source and issues:** https://github.com/legion2000SR/Open-Shell-Menu
