# Windows 11 compatibility and performance baseline

This document records the validation gates for changes to the Start menu and Explorer integration. It does not claim that any Windows build has been tested.

## Installed Start menu and monitoring

- Launch the installed `StartMenu.exe` without switches. Verify its controller belongs to the launched process, responds to messages and shuts down cleanly with `-exit`. Repeat after removing Temperature Monitor.
- Verify that selecting the service leaves it stopped until the first request. Test disconnect, restart, tray removal and automatic cleanup when removing the monitor. Confirm System Information remains available.
- On a Windows 11 desktop, verify automatic launch after setup, the Start button and Windows key, physical sensor readings, UAC consent, restart after sign-in and recovery from a tray crash. The automated controller test does not cover these interactions.

## Supported-build detection

- Identify Windows by the actual NT build number, not a version returned through an unmanifested compatibility shim.
- Detect the availability of optional shell interfaces before using them.
- Never assume that private Explorer or Start menu implementation details remain stable across Windows updates.
- If an optional integration is unavailable, disable only that integration and keep the default Windows shell operational.
- Avoid patching Windows system files or replacing Windows DLLs.

## Regression matrix

Validate each supported Windows 11 release and architecture on a disposable VM, including after cumulative updates.

1. Start menu opens using the Start button and keyboard; closes cleanly.
2. Search, pinned items, recent items and context menus work.
3. Explorer restarts without entering a crash loop.
4. Multiple displays, mixed DPI, auto-hide and taskbar alignment work.
5. Light/dark themes, accessibility settings and keyboard navigation work.
6. Install, upgrade, uninstall and recovery preserve Windows shell operation.
7. Optional integration with other shell-customisation tools fails gracefully.

## Performance measurement

Collect **before and after** results from the same Windows build, VM/hardware and settings:

- Cold and warm Start menu open latency (median and p95).
- Idle CPU consumption and wakeups over five minutes.
- Private bytes, working set and GDI/USER object counts after repeated open/close cycles.
- Search and program-list refresh latency with small and large shortcut collections.
- Explorer startup and restart times.
- Allocation and handle growth after 1,000 menu open/close cycles.

Only describe an optimisation as a win when measurements show improvement without functionality or stability regressions. Avoid unbounded caches and synchronous filesystem enumeration on the UI thread.

## Build baseline

See `Src/BUILDME.txt` and `.github/workflows/build.yml` for the current build process. Validate the existing Visual Studio 2022 and Windows SDK toolchain before changing compiler or linker settings. Build failures must be distinguished from runtime compatibility failures.

## Release gate

Do not merge a Windows 11 compatibility change until CI passes and Windows VM smoke tests are recorded. Keep a rollback path for any code that runs inside Explorer.

## Directory migration and legacy retirement

Validate fresh installation to `C:\Program Files\LegionShell`, upgrade from v0.0.9 in the former Open-Shell directory, preservation of explicit custom install paths and skin settings, task retargeting, old-directory absence, custom-file backup, locked-file/reboot recovery and uninstall. Verify high-contrast and all classic layouts on Windows 11 and secondary Windows 10. Build #366 passed the automated standard-path upgrade; custom paths and live Explorer behaviour require separate testing. Older operating systems are unsupported; do not remove shared modern compatibility logic solely because its name refers to an older Windows version.

## Stacked displays, upgrades and monitoring

1. Place a 150% secondary above a 100% primary, then reverse the scales. With both taskbars visible, upgrade the previous beta. Confirm Start responds on each display. In System Information → Windows compare secondary taskbars before, checked, responding and final.
2. Repeat with taskbars on other displays disabled, then with the upper display disconnected during setup. A missing disconnected taskbar alone should never prompt. Repeat with auto-hide on.
3. On a disposable VM exercise missing and unresponsive secondary trays. Decline recovery, then repeat with consent. Check that an Explorer instance replaced while the prompt is open is left alone.
4. On the upper screen resize a widget with Ctrl + wheel, drag across a row gap, cancel with Esc, then save a move and reopen Start. Test compact CPU and GPU labels, mixed heights and old widget orders. Check a high-resolution wheel and locked settings.
5. With tray temperatures off, enable the two board widgets. Compare against labelled HAWK readings in System Information. Check zero RPM, missing Vcore and a service restart. Disable both and confirm polling stops when no other consumer remains.
6. Check each graph range, sleep/resume gaps and reset. Minimise the live dashboard and verify that one-second demand stops. On an extended run, compare the 24-hour view with minute samples and check memory plateaus.
