# Windows 11 multi-monitor regression checklist

This checklist is for a Windows 11 interactive desktop test machine. A Windows Server 2022 CI build validates compilation only; it cannot validate taskbar behavior on physical monitors.

## Build gate
- [ ] GitHub Actions `Build` job succeeds on the full feature branch.
- [ ] Review compiler warnings and ensure setup binaries are produced.
- [ ] Install a locally built, unsigned test build on a disposable Windows 11 VM or test machine.

## Interactive test matrix
Repeat the following with 100%, 125%, 150%, and 200% scaling, including mixed scaling on two displays:
- [ ] Primary and secondary Start buttons appear on the correct taskbars.
- [ ] Start buttons remain correctly aligned at left, right, top and bottom taskbar edges where supported.
- [ ] Button image is crisp, correctly sized, and clipped to its monitor.
- [ ] Clicking the button opens the menu on the intended display.
- [ ] Moving the primary display does not misplace the secondary button.
- [ ] Connecting and disconnecting the second monitor does not duplicate buttons or leave stale taskbar records.
- [ ] Changing scaling while logged in repositions and redraws the button.
- [ ] Restarting Explorer restores the correct buttons and drop targets.
- [ ] Auto-hide taskbars do not leave orphaned buttons on screen.
- [ ] RTL layout and custom Start-button offsets retain expected alignment.
- [ ] No crash, hang, or excessive resource growth occurs after 20 monitor connect/disconnect cycles.

## Explorer restart and hook lifecycle (Windows 11)
Use a disposable test machine or VM with a supported Windows 11 build:
- [ ] Launch Open-Shell at sign-in with Explorer already running. The Start button is available without a second manual launch.
- [ ] Restart Windows Explorer from Task Manager. The Open-Shell Start button reappears and opens the menu without re-running the installer or StartMenu.exe.
- [ ] Restart Explorer ten times in succession; confirm no duplicate Start buttons, orphaned menus, hangs or accumulating StartMenu.exe instances.
- [ ] Check the startup log: an injection request should be followed by `Explorer DLL initialised` (the `WM_CLEAR` handshake); the 3-second watchdog must **not** request a new injection repeatedly while Explorer is healthy.
- [ ] Simulate Explorer starting late during logon. The Open-Shell process remains responsive and can attach when Explorer becomes available.
- [ ] Confirm the tray CPU/GPU icons and System Information viewer still open after Explorer restarts; normal closing of the viewer must not stop temperature monitoring.
- [ ] Test primary-display changes, taskbar auto-hide, and mixed 100%/150% DPI after Explorer recovery.
- [ ] Exit Open-Shell while the Explorer recovery timer is active. The process shuts down without spawning a replacement hook.
- [ ] Record idle CPU use and handle count before/after ten Explorer restarts; investigate any sustained growth.

Record Windows build, Explorer version, monitor resolutions, DPI settings, actual outcomes, and screenshots for failures. Do not mark tests passed without running them.
