# Open-Shell L2K Fork v0.0.5 — System Information Visibility Repair

**Windows x64 preview · 12 December 2026 · Independent community fork**

This update addresses user reports that **System Information...** was absent or did not appear when selected, even after the v0.0.4 release. In the older build, the tray-menu test only checked the menu label and did not activate its command or verify a visible window.

## Changes since v0.0.4

- **TrayTemps-style access:** **Show Window** is now the first Open-Shell CPU/GPU tray-menu item, and double-clicking either temperature icon opens the read-only hardware-information window. We retain the explicit System Information command and separate Settings option.
- **Window visibility:** Restores, displays, brings forward and activates the information window with a normal taskbar entry. The independent WinForms implementation follows the same interaction pattern as TrayTemps; it does not copy TrayTemps source code.
- **Fix Windows Forms tray threading:** The CPU/GPU notification-area icon context menus now run on a dedicated STA UI thread, the expected apartment type for Windows Forms desktop UI and clipboard interactions.
- **Verified click path:** Windows CI invokes **Show Window** and **System Information...** in the actual packaged sensor-host tray menu and verifies the hardware-information form becomes visible. A missing item or non-working click now fails the build.
- **Searchable Windows shortcut:** **System Information (L2K)** is installed in the Open-Shell Start program group on x64, available from Windows Start search or All apps even if a temperature icon is hidden. It runs the existing bundled `NativeSensorHost.exe --system-info` command; no second download is needed.
- **Installer validation:** CI checks the x64 MSI Shortcut table for this launcher and correct `--system-info` arguments, then runs a quiet install on a clean Windows runner, verifies the installed shortcut's target and executes the installed helper's click-through window test.
- **Documentation:** Clarifies the difference between the real **Open-Shell CPU/GPU temperature** notification icons and unrelated tray or taskbar menus.

## How to open System Information

After installing, search in Windows Start for **System Information (L2K)** or open **All apps → Open-Shell → System Information (L2K)**. Alternatively, right-click an **Open-Shell CPU temperature** or **Open-Shell GPU temperature** notification icon and select **Show Window** (or **System Information...**), or double-click either icon, or right-click the custom Open-Shell Start button and use its System Information command.

The window shows system overview and Windows version, CPU core/thread counts, GPU adapters and graphics drivers, RAM module size/model/speed, motherboard and BIOS, physical drives and volume capacity/free space, and network adapters. The information is read-only and gathered locally on demand, with Refresh and Copy summary controls.

## Existing functionality retained

Run and Task Manager, normal/admin Command Prompt and PowerShell, tray CPU/GPU temperatures and colour settings, installer licence credits and GitHub attribution, the user-temp installer extraction repair, and other L2K Windows 11 improvements remain unchanged.

## Verification and limitations

The Windows build validates MSI contents and extraction, the packaged helper's menu click, and the Start shortcut. **A CI pass does not prove how a specific user's desktop or existing installation behaves**. After updating, sign out and back in if an older sensor-helper process remains running. This is a prerelease and has not been exhaustively tested across all Windows configurations or hardware inventory providers.

This is an independent Open-Shell community fork. The original Classic Shell and Open-Shell credits and licence terms are preserved. Source and issue tracker: https://github.com/legion2000SR/Open-Shell-Menu
