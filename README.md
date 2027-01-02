<img src="/Src/Setup/OpenShell.ico" width="80" align="left" alt="LegionShell icon"/>

# LegionShell

A classic Windows Start menu, Explorer enhancements, customisable Shortcut Dock and integrated hardware monitoring, modernised for Windows 11.

**Built on the work of Classic Shell and Open-Shell.** Classic Shell was created by [Ivo Beltchev](https://sourceforge.net/u/ibeltchev/profile/) ([original site](http://www.classicshell.net)); its development was continued by the [Open-Shell team](https://github.com/Open-Shell/Open-Shell-Menu). **LegionShell** is an independent community fork maintained by `legion2000SR`, not an official Classic Shell or Open-Shell release. Original authorship, licence terms and acknowledgements remain intact; see [LICENSE](LICENSE) and [heritage](#heritage-and-compatibility).

[![Windows build](https://github.com/legion2000SR/Open-Shell-Menu/actions/workflows/build.yml/badge.svg?branch=master)](https://github.com/legion2000SR/Open-Shell-Menu/actions/workflows/build.yml)
[![License](https://img.shields.io/github/license/legion2000SR/Open-Shell-Menu)](LICENSE)

## LegionShell v0.0.23 beta — Dock Edition

**[Download Windows x64 installer (.exe)](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.23/LegionShell-v0.0.23-Windows-x64.exe)** · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.23/SHA256SUMS.txt) · [Release page](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.23)

Dock Edition expands the optional [Shortcut Dock](#shortcut-dock) with a dedicated Dock settings page, adjustable opacity, rounded or square corners, a dock content lock, precise placement of newly dropped shortcuts, improved internal drag reordering and a symmetrical add button. It retains the dock's desktop drag-and-drop, separators, custom sizing, positioning and display selection from v0.0.22.

LegionShell also includes [classic Start layouts and Explorer enhancements](#features), compact Start context menus, [resizable live widgets](#start-menu-widgets-x64), [HAWK hardware monitoring](#hardware-monitor-x64), 24-hour graphs, [System Information](#system-information-viewer-windows-11), [optional verified updates](#l2k-release-update-checker), [fullscreen low-resource mode](#gaming-and-fullscreen-low-resource-mode), and Windows 11 taskbar recovery. See the [release notes](RELEASE_NOTES.md) and [changelog](CHANGELOG.md) for the full development history. LegionShell releases are published as GitHub pre-releases. Development installers are available from [GitHub Actions](https://github.com/legion2000SR/Open-Shell-Menu/actions).

**Links:** [Fork source](https://github.com/legion2000SR/Open-Shell-Menu) · [CI builds](https://github.com/legion2000SR/Open-Shell-Menu/actions) · [Fork releases](https://github.com/legion2000SR/Open-Shell-Menu/releases) · [Changelog](CHANGELOG.md) · [Issues](https://github.com/legion2000SR/Open-Shell-Menu/issues)

## Shortcut Dock

Right-click **Start** and choose **Show Shortcut Dock**, or open **LegionShell Settings → Dock → Show Shortcut Dock** and select **Apply**. The dock is off by default and works independently of Hardware Monitor.

The dedicated **Dock** settings page is visible without Show all settings. It groups the enable switch, edge, icon size, always-on-top toggle, opacity, corner style and **Lock dock**. Click Apply to update the running dock or Cancel to discard unapplied changes. Display selection and shortcut organisation are available from the dock menu.

- Drag one or more local desktop or File Explorer shortcuts directly to the position you want. The insertion line shows the boundary before or after an icon, divider or spacer. Multiple shortcuts are inserted together in selection order; existing pins are not duplicated. Drop on **+** to append, or click **+** to browse. Click a pinned icon to open it.
- The dock keeps its own copies of Windows and internet shortcuts (.lnk and .url), including launch arguments. You can remove the desktop shortcut after pinning. Dropping an app, file or folder directly pins its original path, so keep that item in place.
- Right-click the last shortcut in a group and select **Add divider after this item** or **Add blank spacer after this item**. You can also add either at the end by right-clicking **+**. Drag a separator to move it, or right-click it to switch styles or remove it.
- Right-click the dock to choose **Position → Top, Bottom, Left or Right**, select **Display** on a multi-monitor desktop, or hide it. You can also change the position in Dock settings. By default the dock sits at the top of the primary display, inside the usable desktop.
- Right-click the dock and select **Size** to choose Small (16 px), Compact (20 px), Standard (32 px), Large (48 px) or Extra large (64 px). Standard is the default. These sizes scale with the display.
- For a custom size, drag the short line on the edge facing the desktop. Pull towards the centre of the screen to enlarge the dock or towards the screen edge to shrink it. Release to save or press **Esc** to cancel.
- Clear **Always on top** in the dock menu to let app windows cover it. This starts enabled. You can also change the icon size and always-on-top setting in **Settings → Dock**.
- Choose **Opacity** in the dock menu for common percentages, or enter any value from 20 to 100 in **Settings → Dock → Shortcut Dock opacity**. This adjusts the whole dock, including icons. The dock stays opaque in Windows high contrast mode.
- Choose **Corner style → Rounded** or **Square**, also available in Dock settings. Both appearance preferences are saved and apply to every dock position.
- Check **Lock dock** in its right-click menu or **Settings → Dock** to prevent accidental additions, removals, reordering or separator changes. Clear the option to edit again. The lock is off by default and persists when enabled. Existing shortcuts still launch, and size, position and appearance remain adjustable.
- Drag a shortcut, divider or spacer towards either side of another item. The insertion line shows where it will go. Release at the indicated boundary to save, including slightly beyond the last item, use the mouse wheel while dragging to navigate longer lists, or press **Esc** to cancel. Right-click an icon for move commands or **Remove from dock**. Removing a pin leaves the original untouched. The strip grows with your shortcuts, then offers arrows and mouse-wheel navigation. Hiding it preserves the list.

## Gaming and fullscreen low-resource mode

Enable **General Behavior → Low-resource mode during gaming and fullscreen** in LegionShell Settings (Show all settings if needed). It is off by default. While a foreground application covers its monitor, LegionShell backs off non-interactive taskbar tint fallback work and defers new automatic update checks. Optional utilisation, memory, power and network indicators publish less frequently while no live graph or alerts are active; CPU/GPU/drive temperatures and fan readings are unaffected. Start menu access, manual updates and configured alerts remain available. Normal activity resumes on leaving fullscreen (the updater retries on its existing watchdog schedule). No application is throttled or suspended.

## L2K release update checker

The v0.0.11 beta hotfix recognises the branded `LegionShell-vX.Y.Z-Windows-x64.exe` release assets. Enable **Include pre-release versions** to receive eligible betas. Earlier affected versions may need a manual upgrade from the Releases page.

Right-click **Start → Check for LegionShell updates...** to open the updater. **Check now** searches this [fork’s published releases](https://github.com/legion2000SR/Open-Shell-Menu/releases). **Automatically check for new versions** enables background checks every hour, 6 hours, 12 hours, day (default), 2 days or week. By default you get a notification for each new version. **Download** saves the installer to Downloads.

New configurations include beta releases by default. Existing explicit **Include pre-release versions** preferences are respected; turn the option off to receive stable releases only. Draft releases are never eligible.

The checker selects the newest eligible release using GitHub's UTC **publication date** (`published_at`), not just a version-sort or the order of results in the API. It still compares the selected release's version against the installed release baseline before offering an upgrade, so an older version republished later isn't presented as an upgrade.

**Install updates automatically** is off by default. To opt in, enable automatic checks, select the installation checkbox and press **OK**. A scheduled check can then start a newer published x64 installer with progress visible. Windows may ask for approval. Setup can restart the menu and will ask before requesting an Explorer restart. Automatic setup does not request an automatic reboot.

The updater checks the exact GitHub release URL, file size, GitHub asset SHA-256 and the saved installer’s build number. It applies Windows attachment policy and checks the file again before launching it. The checksum comes from the same release provider and does not independently authenticate the publisher. Missing or mismatched metadata leaves installation manual. Drafts and Actions test builds are ineligible.

The Windows CI-generated version number (e.g. `0.0.261`) is used for unique MSI upgrades; it is **not** a published release version. CI embeds the latest reachable `vX.Y.Z` Git tag separately for update comparisons, so a future `v0.0.5` can still be offered to a development-build user. For locally compiled binaries without that generated metadata, the executable's normal file version is used. The maintainer-approved beta workflow embeds the intended release baseline before building, then creates the release tag only after Windows CI succeeds. Ordinary master and PR builds remain development installers.

## Heritage and compatibility

LegionShell follows this development lineage: **Classic Shell (Ivo Beltchev) → Open-Shell (the Open-Shell team) → LegionShell (legion2000SR)**. These earlier projects retain their individual credits and copyright notices. LegionShell uses its **own shield icon** rather than the original clamshell. The upstream [licences](LICENSE) and [original author notices](Src/LICENSE.txt) remain in force; this rebrand does not claim that LegionShell authored the original application.

For reliable upgrades from existing L2K/Open-Shell installations, the **internal executable filenames** (`StartMenu.exe`, `Update.exe`, `NativeSensorHost.exe`), WiX **UpgradeCode**, per-user settings and registry keys, shell extension identifiers, AppUserModel IDs remain unchanged. The **installed product display name**, Start-menu folder, taskbar/application icon, settings titles, update dialog and CPU/GPU tray tooltips instead use **LegionShell**. Existing pinned taskbar shortcuts or Windows 11 notification icon placement may require a refresh after the new icon is installed.

The GitHub source and Releases URLs remain at [legion2000SR/Open-Shell-Menu](https://github.com/legion2000SR/Open-Shell-Menu) until a deliberate repository rename; the updater continues checking this fork's published releases, not upstream.

## Features

### Classic Open-Shell functionality

- Classic-style Start menus (including the single-column Classic layout) on supported Windows versions.
- Customizable Start button, menu appearance, layouts and shortcuts.
- File Explorer toolbar and classic status-bar enhancements.
- Classic Explorer remains available for supported modern Windows versions; the Windows 7 classic copy replacement is no longer compiled. **Classic IE / Internet Explorer integration is no longer built or installed** by LegionShell; the Start menu and Classic Explorer are unaffected.

### Supported platforms and development policy

LegionShell is developed primarily for Windows 11, with x64 as the primary tested architecture and ARM64 core-menu compatibility a development priority. Windows 10 remains a secondary compatibility target where practical; Windows 7, 8 and 8.1 are no longer supported; the installer requires Windows 10 or newer. Existing legacy code may remain until its removal is tested safely. This policy does not imply that every Windows 11 build or ARM64 feature has been validated.

Prioritise Windows 11 Explorer recovery, multi-monitor and mixed-DPI correctness, taskbar integration, accessibility, native appearance, and measured latency and memory improvements. Preserve Windows security boundaries and existing user settings during upgrades. Do not claim performance gains or interactive compatibility solely from a successful server-based CI build.

### Windows 11 compatibility and resilience (December 2026)

- Safer Explorer process and taskbar ownership validation before attaching hooks.
- More defensive Start-button bitmap, animation and initialization handling to reduce crash risks.
- Per-monitor DPI-aware Start-button refresh and improved positioning on mixed-DPI, multi-monitor taskbars.
- Improved secondary-taskbar discovery and cleanup after display changes and monitor hot-plug.
- Refresh of Start-button state following changes in DPI, themes, display settings and scaling.
- Improved Windows build and installer validation, with a [Windows 11 regression checklist](docs/windows11-validation.md).
- More reliable recovery after Explorer restarts or starts late: a bounded initial wait on Windows 11, `TaskbarCreated`-driven reattachment, a three-second taskbar/process watchdog and careful handling of the successful `WM_CLEAR` injection acknowledgement. Healthy Explorer sessions are not repeatedly rehooked; recovery timers stop on exit.

These improvements are merged. Windows CI validates compilation and installer packaging, while the Explorer-restart, auto-hide, multi-monitor and mixed-DPI behaviours still need the interactive checks in [the Windows 11 checklist](Src/Tests/Windows11-MultiMonitor-Regression.md). No unmeasured speedup or universal compatibility is claimed.

### Start-button right-click quick tools

Right-click the **LegionShell Start button** to open its custom context menu. In addition to the existing Open-Shell commands, the menu provides **Run...** (the standard Windows Run/new-task dialog), **Task Manager**, **Command Prompt**, **Command Prompt (Administrator)**, **Windows PowerShell**, and **Windows PowerShell (Administrator)**. The administrator variants use Windows' normal UAC consent prompt; no privileges are bypassed and the Explorer process remains unelevated.

The same context menu also provides **Check for LegionShell updates...**, **System Information...** (on Windows 11 when the bundled helper is present), **Enable Hardware Monitor**, and **Show Shortcut Dock**. These entries appear in the **LegionShell context menu**, not the Windows-owned Win+X menu. If Windows shows Win+X on ordinary right-click, check **LegionShell Settings → Controls → Right-click opens** / Shift+right-click behaviour and use the Open-Shell menu. Use the current Dock Edition beta for the complete set of tools.

### Taskbar folders and layout (x64)

Right-click Start and choose **Taskbar Folders...**. Add folders or app shortcuts. Hover over a folder to browse it or choose **Open folder**. **Remove shortcut** only removes the entry from this menu. Each level lists up to 80 entries and the menu opens deeper levels in Explorer after ten levels.

For one-click access, find **Taskbar Folders (LegionShell)** in Start and choose **Pin to taskbar**. The shortcut requires the installer’s Start menu folder option. You can also enable **Middle-click Start for Taskbar Folders** in Settings → Taskbar. The menu runs on demand, independently of temperature monitoring.

Open **LegionShell Settings → Taskbar** or right-click Start → **Taskbar icon layout...**. Set folder icon size (16–40) and row spacing (0–16) in logical pixels. On Windows 11 builds supporting smaller taskbar buttons, choose standard, small, small when full, or Windows default. Windows determines app button spacing for each preset. Sign out and back in if Explorer delays the change. No additional software or administrator access is required.

In Settings → Main Menu, turn on **Enhanced application jump lists** to prioritise pinned items and tasks. Right-click a file in an application’s Start menu jump list to copy its path or open its location.

### Legion Midnight

Choose **Settings → Skin → Legion Midnight** in any of the three Start menu styles. The selection stripe follows your LegionShell accent colour. Switching skins leaves your widget choices intact.

### Start menu widgets (x64)

Install the optional Hardware Monitor and enable it in Settings. Open **Settings → Start menu widgets**, tick any combination of the 14 readings, click **Apply** and reopen Start. All widgets default to off. Select a ticked reading to change its colour and size on the same page. The corresponding tray icons can stay off.

Click a widget to open the matching pair of graphs. Readings with tray history use that history. Widget-only readings show up to 24 recent samples.

Hold **Ctrl** and roll the mouse wheel over a widget to resize it one step at a time. Right-click a widget to change its colour, remove it or choose a size. **Compact** shows a label and value, **Standard** adds a trend, **Full width** takes a row and **Large graph** adds height. On short displays, wide tiles can fall back to Standard and large graphs to Compact.

Choose **Layout: two columns**, **Layout: compact grid** or **Layout: spotlight this widget** to resize the visible widgets together. Spotlight gives that reading a large graph and makes the others compact. Disabled readings retain their size settings.

Drag a widget onto another position in Start to preview the new layout. The gaps between tiles follow the same row and column boundaries during a drag. Release to save immediately. Press Esc or drop outside the widget panel to cancel.

In **Settings → Start menu widgets**, use the arrow keys to select a reading and Space to tick or untick it. **Move up** and **Move down** skip unticked readings. Start fills each row from left to right. A reading on its own in a row spans the full width. **Reset order** restores the original sequence without changing colours or enabled readings. Click **Apply** and reopen Start.

The panel shows the latest reading and a 24-sample trend. Monitoring continues while Start is closed to keep the trends ready. Only an open menu draws them. The helper shares a small in-memory snapshot with the menu, so Explorer never opens hardware sensors. Missing values show `--`. Widget-only readings do not trigger tray alerts or full history logging. The panel uses up to a third of the available menu height and hides when there isn’t enough room.

### Live network activity (x64)

Right-click any Hardware Monitor tray icon and choose **Network activity** or click a Download or Upload widget in Start. **Live 60 s** shows both directions with independent vertical scales, current speed, minimum, maximum and average. The first sample sets the baseline. The live view samples once per second while visible and pauses when minimised, hidden or switched to a historical range. It does not enable tray icons, alerts or background history.

For longer periods use **5, 15, 30 or 60 min** with network history enabled. Live rates use decimal B/s, KB/s, MB/s or GB/s. Copied data uses MB/s. The totals include active interfaces except loopback and tunnel adapters, so virtual adapters can count traffic twice.

### Hardware Monitor (x64)

**Apply** saves changes without closing Settings or clearing the search. **OK** saves and closes. **Cancel** lets you discard edits since the last Apply. Utilisation and memory indicators show a percentage (e.g. 57%). Power indicators show watts (e.g. 285W).

Right-click an indicator → **Show indicators** to toggle individual readings. If you hide every icon, reopen **LegionShell Settings → Hardware Monitor**. The master switch preserves individual choices. Only CPU and GPU temperature are selected on a fresh installation.

- Available indicators include CPU and GPU temperatures, utilisation and power, RAM and VRAM usage, download and upload rates, GPU fan speed, the hottest drive, the fastest board fan and CPU Vcore. Unsupported readings show `--`. GPU fan speed uses the first reported GPU fan. Zero RPM can be normal on a cool GPU.
- **Fastest board fan** shows the highest motherboard fan speed in RPM, including a stopped fan at zero when no fan is faster. **CPU Vcore** requires a named CPU core voltage channel. Both are off by default and share the existing HAWK session. They refresh at most once every five seconds.
- Network rates use decimal MB/s across active non-loopback, non-tunnel interfaces. Virtual adapters may count traffic twice. The first sample establishes a baseline.
- Turn on **Show all settings** to set per-indicator colours, history, refresh intervals and warning levels. Zero seconds follows the global interval. Shared hardware is sampled together. Zero disables a warning. Fan warnings apply at or below the limit, all others at or above it. Optional Windows notifications fire on entry with a five-minute cooldown per indicator.
- Double-click or middle-click a reading to view its history group. **Performance History** has seven groups. Copy and reset affect the selected pair. Turning off history stops new recording for that indicator.
- RAM and network-only selections do not need the optional sensor service. Disabling monitoring or deselecting all hardware-backed readings, including widgets and the live dashboard, closes the service connection. The service exits after its last client disconnects.


**Hardware Monitor** is optional and selected by default in x64 setup. Deselect it to skip the hardware tray icons, widgets and sensor service. System Information remains available from Start.

**Install on-demand sensor service** is a separate option, off by default. You can also right-click either temperature icon and select **Install Sensor Service...** or **Uninstall Sensor Service...**. This machine-wide option requires administrator approval and the default Program Files location. The service stops after the last monitoring session disconnects. Hardware access uses the embedded portable HAWK driver; there is no separate driver installer.

- Compact, outlined temperature numerals with transparent icon backgrounds and DPI-aware rendering.
- Default **CPU blue `#3B82F6`** and **GPU neon green `#39FF14`**; set each number colour independently in **LegionShell Settings → Hardware Monitor**.
- Separate CPU/GPU visibility controls, monitoring on/off, refresh interval of **1–30 seconds**, temperature warning threshold and configurable warning colour.
- Tooltips identify the sensor and temperature in Celsius; unavailable readings show `--`.
- **Windows 11 Taskbar Settings labels:** the two separate icons now register under the stable names **CPU Temp** and **GPU Temp** before live hover tooltips update. Windows can retain older `.rbf` rollback-file entries from previous upgrades; see the [monitoring guide](Tools/TemperatureMonitor/README.md#cpu-temp-and-gpu-temp-names-in-windows-11-taskbar-settings).
- Toggle monitoring from the LegionShell Start-button context menu using **Enable Hardware Monitor**.
- Right-click either temperature icon for **LegionShell Settings**, **System Information...**, **Temperature History...**, **Monitor options**, administrator access when running unelevated, and **Disable Hardware Monitor**. Show indicators controls individual icons. Monitor options includes adaptive polling, CPU icon recovery and tray icon refresh.
- Hardware sensor sampling runs in a separate `NativeSensorHost.exe` process using **LibreHardwareMonitorLib 0.9.7-pre808** with the bundled **HAWK** driver from **BlackSharp.Driver 1.0.1**. Polling runs outside the Explorer and Start menu UI threads.
- Right-click a Hardware Monitor icon and choose **Live dashboard...** for 1, 5, 15 or 60 minutes or 24 hours of CPU load, GPU load, RAM usage and network traffic. The extra one-second polling stops on minimise or close. Closing clears the dashboard’s temporary samples.

**Hardware support varies.** A working GPU reading does not mean CPU temperature registers are accessible. In particular, CPU temperature reporting on Intel Core Ultra 9 285K hardware and unattended elevated start after reboot require device testing. This is an experimental feature, not a promise that all CPU/GPU combinations are supported.

### System Information viewer (Windows 11)

The v0.0.11 hotfix adds bounded first-open activation retries, displays each graphics adapter with its driver version without redundant processor rows, and makes **Copy tab** copy only the selected pane.

Open **System Information...** from the Start-button right-click menu, either temperature tray icon, or the installed **System Information (LegionShell)** Start-menu shortcut. Both tray icons also support **Monitor options → Show Window**. The standalone entry point is `NativeSensorHost.exe --system-info`; it works independently of sensor monitoring.

- **Single-click opening** — the tray creates System Information on the first request and shows it after the context menu releases focus. The Start button can request the same window even when the sensor helper is elevated, with a standalone fallback.
- **Compact window:** starts at approximately **610 × 390 pixels**, fits column widths and selected-tab content within sensible limits, allows user resizing, and shows complete long values in tooltips. The **Close** button or window close control exits the viewer without stopping temperature monitoring.
- **Hardware details:** Processor shows CPUID identification, instruction sets, physical topology, SMT/core classes and cache hierarchy alongside firmware-reported clock and socket details. Graphics shows DXGI adapter details including 64-bit dedicated VRAM, PCI IDs, shared-memory limit and matched Windows driver/display information; identical GPUs remain distinct. Memory lists reported module DDR type, speed, form factor, width and voltage. Overview includes all detected graphics adapters; separate tabs also cover motherboard/BIOS, storage, Windows and network. **Refresh** re-queries hardware; **Copy tab** copies the selected pane.
- **Sensor details** — When Hardware Monitor has access, Memory shows per-module SPD limits in nanoseconds and Motherboard lists available sensor readings. The SPD values describe the module’s specifications. They do not establish the current BIOS timing settings.
- **Inventory deadlines** — Hardware queries run on opening or refreshing the viewer, with up to three isolated workers at once. The sensor snapshot has an eight-second deadline. Other workers get four seconds each. Results appear as they arrive.

Hardware inventory is read-only, stays local and is not transmitted. The single-click improvement was tested by the user; broader Windows 11 configuration and Explorer-restart behaviour remains subject to regression testing. See the [Hardware Monitor and System Information guide](Tools/TemperatureMonitor/README.md) for sensor permissions, diagnostics and validation commands.

### Live temperature history

Double-click either CPU or GPU tray icon to open **Temperature History**. You can also middle-click either icon or choose **Temperature History...** from its right-click menu. Each open request returns the window to the primary display so that it remains easy to find, even with multiple monitors. You can move it to any other display after opening it. The separate window shows current, minimum, maximum and average temperatures for the selected 5, 15, 30 or 60 minutes or 24 hours. **Copy data** copies that period as tab-separated text. **Reset history** clears both sensors across all periods.

The monitor keeps up to an hour at the usual polling interval. The 24-hour view uses one sample per minute plus the latest reading. Its statistics cover those samples and can miss short spikes. Closing the window keeps the history and stops drawing graphs. Restarting the monitor clears it. Missing readings leave gaps and are excluded from averages. The charts use the tray colours configured in **Settings → Hardware Monitor**.

## Per-monitor taskbar appearance

Open **Settings → Show all settings → Taskbar → Windows 11 taskbar effects**. Enable **Display N – custom taskbar appearance** for each screen you want to customise. Choose a fixed opacity (50–100%) and colour, then click **Apply**. Leave the other displays unchecked to keep their shared or dynamic settings. Tint strength and the optional image are shared. Clear the image and set a non-zero tint strength to see the colour.

The controls follow connected Windows display names DISPLAY1 through DISPLAY8. Reopen Settings after connecting a monitor. If Windows renumbers a display after docking, check its settings again. Unrecognised displays use the shared appearance.

## Dynamic taskbar transparency

On Windows 11, enable **Settings → Taskbar → Windows 11 taskbar effects → Dynamic taskbar transparency**. Each monitor selects its own state using the same four profiles. The open LegionShell menu takes priority over pointer hover, then a visible maximised window, then the desktop.

Each profile has its own opacity (50–100%) and tint colour. Opacity affects the entire bar, including icons. Tint strength is shared, and a tint image takes precedence over colours. Windows may prevent opacity changes on some taskbar hosts. High contrast overrides effects. Disable dynamic mode to return to your original static settings.

## Optional Everything search

Install and run [Everything by voidtools](https://www.voidtools.com/) in your Windows session. The indexing service alone is insufficient. In LegionShell Settings, enable **Show all settings → Search Box → Search files → Prefer Everything for file and folder names**. This option is off by default.

When enabled, LegionShell sends Start menu search text to the running local Everything app using Windows IPC. It requests up to 32 matches and shows accessible files and folders on fixed local drives under **Everything**. The normal menu result limits still apply. UNC paths and paths of 260 or more characters are skipped. Program search, settings and path completion remain separate.

If Everything is closed, unresponsive or has no usable matches, LegionShell uses its usual Windows Search file results. Content search and category grouping apply to that fallback. **See more results** still uses Windows Search. Turning the option off restores the usual search immediately after applying settings.

## Install and download

New installations default to `C:\Program Files\LegionShell`. Upgrades from the standard `C:\Program Files\Open-Shell` path migrate automatically, retaining settings and existing eligible elevated sensor logon tasks. Custom installation paths are preserved. MSI removes its managed old files; the x64 migration helper removes empty legacy directories or renames unexpected remnants to a separate `LegionShell-legacy-backup-<id>` directory to avoid deleting personal files. Custom skins in that backup may need manual restoration. Locked files or migration failures may require a reboot or manual recovery. Do not delete the old folder before upgrading. The internal OpenShell registry names remain intentionally unchanged.

Build #366 passed automated upgrade testing from v0.0.9, including absence of the old directory and sensor task retargeting. Live desktop upgrades and custom-file recovery still require device testing. Immersive is the default for new settings; high-contrast fallback and existing explicit skin preferences remain.


Download published LegionShell builds from the [fork's Releases page](https://github.com/legion2000SR/Open-Shell-Menu/releases) and successfully built **development EXE installers** from [GitHub Actions](https://github.com/legion2000SR/Open-Shell-Menu/actions). These are distinct from [upstream Open-Shell releases](https://github.com/Open-Shell/Open-Shell-Menu/releases). The new bundled sensor helper targets **Windows x64**. Back up your settings before replacing an existing Open-Shell installation; development artifacts are not public releases and have not necessarily received all interactive Windows 11 compatibility tests.

Windows 11 may initially hide the temperature icons under the notification-area overflow menu; use Windows taskbar settings to show them.

> **Windows on ARM:** Upstream Open-Shell added ARM compatibility in [4.4.196](https://github.com/Open-Shell/Open-Shell-Menu/releases/tag/v4.4.196), but the fork's new sensor helper and temperature-monitor packaging target **x64**. ARM support for these added features has not been validated. Do not install older incompatible upstream versions on Windows ARM.

### Stale .rbf entries in Windows 11 Taskbar Settings

After an older MSI upgraded a still-running helper, Windows 11 may continue listing a random rollback filename such as `150606f.rbf` under **Settings → Personalization → Taskbar → Other system tray icons**. The tray helper now identifies and removes only confirmed obsolete LegionShell **.rbf** entries from the current user's notification history during normal startup. The cleanup creates a JSON backup of each removed entry at `%LOCALAPPDATA%\OpenShell\TrayHistoryBackups` and never wipes the entire Taskbar history or resets unrelated applications' pinned icons. It deliberately keeps any current `NativeSensorHost.exe` entries. To refresh an old taskbar Settings cache after cleanup, close Settings and sign out/in if needed. Cleanup cannot remove a stale record reliably until the failed MSI upgrade has finished and the old rollback-file process is no longer running.

### Upgrading while Windows Explorer is running

LegionShell integrates directly with the Windows Explorer Start button and optional Classic Explorer shell extensions. During upgrades, **Windows Installer may show “Files in Use — Windows Explorer”** because Explorer still has an old LegionShell DLL loaded. This is not a background temperature-reading fault.

The installer asks the menu and tray helper to exit before replacing files. Windows Installer may still report files in use. Save your work, close the listed applications where possible and follow Windows Installer’s instructions. A reboot may be required.

After a successful interactive upgrade, setup checks for a responsive Windows taskbar and confirms that LegionShell has connected. If the taskbar is missing or frozen, setup can offer a graceful Explorer restart after verifying the original Explorer process. Save open folder work before consenting. If you have a responsive taskbar but no menu controller, setup directs you to launch `StartMenu.exe` instead.

**If the taskbar fails to return**, press Ctrl+Shift+Esc, select Windows Explorer and choose Restart. If Explorer is absent, use Run new task and enter `explorer.exe`. Then open **LegionShell System Information → Windows** and choose **Copy tab**. Check the upgrade time and the initial and final taskbar states. **Taskbar recovery** records why setup offered, skipped or abandoned a restart. The latest interactive upgrade replaces the previous local record. Quiet installs do not replace it.

## Temperature-monitor setup and permissions

1. Open **LegionShell Settings → Hardware Monitor** and enable monitoring; choose CPU and/or GPU icons, colours and refresh interval.
2. If CPU shows `--` while GPU works, inspect the local diagnostic log at `%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log`.
3. If CPU readings remain unavailable, use **Monitor Options → Retry HAWK sensor access**, or approve **Run as Administrator** to grant the standalone helper temporary hardware access. No separate driver installation is required.
4. For persistent sensor access, right-click either icon and choose **Install Sensor Service...**. The service requires the default Program Files installation and administrator approval. Disable monitoring to release the connection. Choose **Uninstall Sensor Service...** to remove the service for all users.
5. Without the service, **Run as Administrator** elevates the sensor helper for one session. **Run temperature monitor as administrator at sign-in** sets up a per-user scheduled task. That task skips startup while the service is installed.

**Security and uninstall:** The embedded HAWK driver comes from the pinned BlackSharp.Driver package. CI checks its Authenticode signature and that the signed PE resource is present in the published helper. LegionShell does not disable Windows security features or broaden driver permissions. It opens HAWK only on hardware demand and closes the session when monitoring is disabled. **Disable the elevated-at-sign-in option before uninstalling** to remove its per-user scheduled task. Older shared PawnIO installations are left untouched for other applications.

See the detailed [Hardware Monitor guide](Tools/TemperatureMonitor/README.md) for troubleshooting, architecture and driver information.

## Building and testing

The fork's Windows [Build workflow](.github/workflows/build.yml) compiles and packages the application and x64 sensor helper. Browse the [latest Actions runs](https://github.com/legion2000SR/Open-Shell-Menu/actions) for the exact commit, result and available installer artifacts. CI checks the staged sensor helper, first-click tray commands, multi-GPU Overview, tray-icon recovery, WMI timeout protection and MSI contents/versioning. A successful run validates the automated checks and packaging, **not** actual CPU/GPU sensor readings, Explorer interaction or reboot behaviour. The combined 0.0.290 feature build passed CI and its System Information first-click fix was also confirmed on Windows 11; Explorer-recovery changes later merged from PR #37 passed their separate Windows CI before merge.

For development, clone this repository and follow the Visual Studio/Windows SDK and installer-tooling requirements in the repository's build configuration. Consult [Windows 11 validation guidance](docs/windows11-validation.md) before proposing release readiness.

## Documentation and support

- [Fork changelog](CHANGELOG.md) — feature history, improvements and verification notes.
- [Temperature monitoring](Tools/TemperatureMonitor/README.md) — setup, colours, permissions, HAWK and troubleshooting.
- [Windows 11 validation](docs/windows11-validation.md) — regression and stability checks.
- [Fork issues](https://github.com/legion2000SR/Open-Shell-Menu/issues) — report problems specifically with this fork.
- [Original Open-Shell homepage](https://open-shell.github.io/Open-Shell-Menu) and [upstream project](https://github.com/Open-Shell/Open-Shell-Menu).
- [Legacy translations](https://coddec.github.io/Classic-Shell/www.classicshell.net/translations/index.html): place the language DLL in the Open-Shell installation folder or `%ALLUSERSPROFILE%\OpenShell\Languages`.
- [Start menu skin tutorial](https://coddec.github.io/Classic-Shell/www.classicshell.net/tutorials/skintutorial.html) · [Custom Start buttons](https://coddec.github.io/Classic-Shell/www.classicshell.net/tutorials/buttontutorial.html) · [Classic Shell archive mirror](https://coddec.github.io/Classic-Shell/www.classicshell.net/).

Upstream's SignPath signing arrangements and upstream badges do not imply that this fork's development installers are signed or released under the same process.
