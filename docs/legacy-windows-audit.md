# Start menu compatibility audit

Reviewed the v0.0.21 baseline on 1 January 2027. Scope covers the Start controller, Explorer menu DLL, item manager and search paths. Windows 10 remains the minimum supported desktop. Windows 11 is the primary target.

## Removed

- StartMenu.cpp startup dispatch used a pre-Windows 8 version test. Preserve the explicit -startup versus -autorun distinction, upgrade detection and beta Shift bypass. Keep g_winVer for upgrade bookkeeping.
- ItemManager.cpp CreateAppResolver selected a Windows 7-only interface ID. Keep the Windows 8 interface ID used on both supported systems and the existing null result on unsupported shells.

- Both GetItemInfo overloads formerly suppressed packaged-app lookup before Windows 8. The MetroApps folder watcher used the same gate. Windows 10 and 11 keep the existing resolution, refresh and notification paths.
- FindTaskBar formerly enumerated top-level Button windows only on Windows 7. Removed this discovery callback and its sole guarded call. The matching Explorer PID, taskbar lookup and hook lifecycle are unchanged.

## Retain or investigate separately

- MenuContainer.cpp uses s_bWin7Style for the selectable two-column layout. Test keyboard navigation, jump lists and All Programs before changing any layout code.
- StartMenuDLL.cpp has old taskbar and hotkey branches near the Windows 8 checks. Trace hook installation and removal as a pair before pruning them. Verify Win, Ctrl+Esc, Win+X, Explorer restart and secondary taskbars on both supported OS families.
- ItemManager.cpp and SearchManager.cpp still resolve packaged apps and Settings. Metro names alone do not identify obsolete paths. Test pinned Store apps and Settings search.
- Keep MenuCommands.cpp power options and MenuContainer.cpp reboot detection in a separate review. A change to these branches needs a pending Windows Update, remote session and Shift-shutdown test.
- Keep the taskbar timer fallback when event hooks fail. Windows 10 does not install the Windows 11 pointer hook.
- Retain installer migration paths for previous Open-Shell installations. Test upgrades, repairs and monitor-only removal independently of OS support.

## Validation

Run the Windows build and installed-menu checks. On physical Windows 10 and 11 systems verify sign-in, launch a packaged shortcut, search then open a category, and reopen Start after an icon-heavy session. Check pointer entry and maximised windows on each monitor. CI cannot establish physical desktop latency or total idle power use.
