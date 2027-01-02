# LegionShell — Release notes

## [LegionShell v0.0.23 beta — Dock Edition](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.23) — 2 January 2027

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.23/LegionShell-v0.0.23-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.23/SHA256SUMS.txt)

The optional **Shortcut Dock**, introduced in v0.0.22, now has its own settings page, adjustable opacity, selectable corners, a content lock and much more precise drag-and-drop placement. Organise favourite apps, games, files and folders into groups on any edge of your chosen display.

### New in Dock Edition

- **Dedicated Dock settings:** open **LegionShell Settings → Dock** without enabling Show all settings. Enable or disable the dock, set its edge, icon size, always-on-top behaviour, opacity, corner style and Lock dock. Apply saves changes and updates the running dock; Cancel discards unapplied edits. Previously saved preferences and shortcuts are retained.
- **Opacity:** choose 20–100% in settings or a preset in the dock's right-click menu. Transparency applies to the entire dock, including icons. Windows high contrast keeps it opaque.
- **Lock dock:** protect your layout against accidental additions, removals, reordering or separator changes. Check it in the dock context menu or Dock settings and clear it when you want to edit. The setting persists and defaults to unlocked. Existing shortcuts still launch; size, position, navigation and appearance remain available.
- **Rounded or square corners:** choose either style in settings or the dock menu. Appearance choices persist across restarts and display changes.
- **Precise drag-and-drop:** drag new desktop or File Explorer shortcuts directly between existing icons, dividers and spacers. The insertion line follows your pointer. Multiple shortcuts are inserted together in selection order. Drop on **+** to append. Existing shortcuts are not duplicated or moved by an external drop.
- **Reorder your dock:** drag existing icons, dividers or spacers before or after other items, including slightly past the last item. The insertion line shows the destination; wheel through long lists while dragging, or press Esc to cancel. The **+** button has a balanced, symmetrical glyph.

### Set up and customise the dock

1. Right-click **Start → Show Shortcut Dock**, or enable it in **LegionShell Settings → Dock** and select Apply. It is off by default and independent of Hardware Monitor.
2. Drag local desktop shortcuts onto the dock at your preferred position, or click **+** to browse. Click a pinned icon to launch it.
3. Right-click the last icon in each group and choose **Add divider after this item** or **Add blank spacer after this item**. Drag either marker to reorganise your groups, or use its menu to change style or remove it.
4. Right-click the dock to choose **Position → Top, Bottom, Left or Right** and select a **Display**. It grows with your shortcuts, using the available work area and display scaling; if the selected monitor disconnects, it falls back to the primary screen. Arrows and mouse-wheel navigation handle overflow.
5. Select **Small (16 px), Compact (20 px), Standard (32 px), Large (48 px)** or **Extra large (64 px)** under Size. Drag the short handle on the inside edge for a custom size from 16–64 logical pixels.
6. Clear **Always on top** to allow other windows to cover the dock, or enable it to keep the dock visible above normal windows. Hide it at any time without losing your layout.

The dock keeps private copies of Windows and internet shortcuts (.lnk and .url), including launch arguments. You can remove the desktop shortcut after pinning. Apps, files and folders pinned directly stay at their original paths. Removing a dock pin never deletes the original. Disabling the dock closes its window; the dock does not require a separate monitoring process.

### Other LegionShell features included

- Classic Start menu layouts including single-column Classic, Legion Midnight skin, custom accent colours and taskbar appearance with per-monitor and dynamic transparency options.
- Compact Start-button right-click menu with administrative tools using normal UAC prompts, taskbar folders, System Information, Hardware Monitor and update checks. Optional Everything search integration.
- Optional CPU/GPU/RAM/network and other hardware widgets with compact, standard, full-width and large graph sizes, Ctrl + mouse-wheel resizing, layout presets and drag ordering. Compact CPU and GPU temperature labels omit "temp".
- Live CPU/GPU/RAM/network dashboard, network rates and hardware history with views up to 24 hours (minute samples in the day view). Supported motherboard fan and CPU Vcore readings, DIMM SPD timing information and hardware inventory through the existing HAWK sensor backend. Hardware readings depend on sensor and controller support.
- Idle icon-cache trimming, shorter-lived spare search workers, event-driven recovery and optional fullscreen low-resource mode.
- Windows 11 Explorer/taskbar recovery after interactive upgrades, including previously visible secondary taskbars on connected monitors. System Information → Windows records recovery decisions and taskbar counts. Restarting Explorer requires consent.
- Opt-in verified automatic update installation, off by default, with release URL, size, SHA-256, attachment policy and build-number checks. Existing settings and upgrade compatibility are preserved.

These are included capabilities from earlier betas; the changes unique to v0.0.23 are listed above.

### Installing the beta

Download **LegionShell-v0.0.23-Windows-x64.exe**, the direct Windows x64 installer, and compare its SHA-256 hash with **SHA256SUMS.txt** before running it. The installer is unsigned. Back up your settings before upgrading.

Windows runner checks cover the installer, saved dock settings, window styles, shortcut drops and placement, multi-selection, lock/unlock, reordering, separators, resizing and upgrade/recovery paths. Layout and gesture tests exercise simulated inputs and real Windows test windows; physical mixed-DPI multi-monitor operation and hardware sensor readings still depend on device testing.

[README](https://github.com/legion2000SR/Open-Shell-Menu/blob/v0.0.23/README.md) · [Changelog](https://github.com/legion2000SR/Open-Shell-Menu/blob/v0.0.23/CHANGELOG.md) · [Changes since v0.0.22](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.22...v0.0.23)

## [LegionShell v0.0.22 beta — Shortcut Dock](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.22) — 1 January 2027

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.22/LegionShell-v0.0.22-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.22/SHA256SUMS.txt)

**The new Shortcut Dock** gives you a place for favourite apps, games, files and folders on any edge of your screen. It grows as you add shortcuts. The dock is off by default and works independently of Hardware Monitor.

### Set up your dock

1. Right-click **Start** and choose **Show Shortcut Dock**. You can also enable it in **LegionShell Settings → Taskbar** and select **Apply**.
2. Drag one or more desktop shortcuts onto the dock, or click **+** to browse. Click an icon to open it.
3. To group shortcuts, right-click the last icon in a group and choose **Add divider after this item** or **Add blank spacer after this item**. Drag the divider or spacer to move it. Right-click it to switch styles or remove it.

For example, put your browser and email together, add a divider, then put your games on the other side. The line turns with the dock when you move it to a different edge.

### Make it fit

- **Position and Display** let you pin the dock to the top, bottom, left or right of your chosen monitor. It follows Windows display scaling and falls back to the primary monitor if a screen disconnects.
- **Size** offers five presets from Small to Extra large. Try **Compact** for 20 px icons. Standard uses 32 px. For a custom size from 16 to 64 px, drag the short line on the inside edge of the dock. Release to save or press **Esc** to cancel.
- **Always on top** starts enabled. Clear it to let other windows cover the dock. Both size and window behaviour are also in Taskbar settings.
- **Reorder** icons by dragging them or using the move commands on the right-click menu. Use the arrows or mouse wheel when the dock fills the available space. **Hide Shortcut Dock** preserves your layout.

The dock keeps private copies of Windows and internet shortcuts (`.lnk` and `.url`). You can remove the desktop shortcut after pinning it. Apps, files and folders added directly stay at their original paths. **Remove from dock** leaves the original alone.

### Other changes since v0.0.21

- Start’s right-click menu now matches the temperature menu’s row height, separators and text size at 100% scaling. The standard dock sits closer around its icons while keeping the resize handle easy to grab.
- Resize a Start widget with **Ctrl + mouse wheel** or drag it into a gap to reorder it. Live dashboard and Performance History now include a 24-hour view.
- HAWK can show the highest motherboard fan speed and CPU Vcore when the board identifies those sensors. Each reading can have its own widget, tray indicator and history.
- Start trims its unused icon cache, retires idle spare search workers after ten seconds and stops cancelled searches earlier.
- After interactive upgrades, setup checks previously visible secondary taskbars on connected displays. Restarting an unresponsive Explorer still requires consent. **System Information → Windows** shows the taskbar counts.

### Installing the beta

Download **LegionShell-v0.0.22-Windows-x64.exe** below. The Windows x64 installer is unsigned. Compare its SHA-256 hash with the attached **SHA256SUMS.txt** before running it.

Windows runner checks cover the installer, shortcut drops, saved layouts, separators, resizing and menu sizing. Mixed-DPI layouts and drag gestures are simulated. Physical multi-monitor desktops and motherboard sensor availability depend on your hardware.

[Changes since v0.0.21](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.21...v0.0.22)

## [LegionShell v0.0.21 beta — Happy New Year 2027!](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.21) — 1 January 2027

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.21/LegionShell-v0.0.21-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.21/SHA256SUMS.txt)

**Happy New Year 2027!** Thank you for testing LegionShell and sharing screenshots and bug reports. Your feedback helped us find missing memory readings and make it easier to diagnose a taskbar that fails to return after setup.

### Start menu and idle memory

- Start checks the shortcut index before looking up folders and registry entries for new-program highlighting. It checks again each time you open the menu so new shortcuts can still appear.
- If the icon cache is idle when the last menu closes, LegionShell releases temporary and replaced icon images. Icons that have never been displayed can use up to half the idle bitmap budget.
- Spare search workers exit after 30 seconds of inactivity. One worker stays ready for the next search.
- The Start context menu scales to the display you clicked, including when monitors use different scaling settings.

### Widgets and hardware monitoring

- Compact temperature widgets now say **CPU** and **GPU** to give the readings more room. Other sizes keep their full labels.
- Choose a compact grid, two columns or a spotlight layout, or give a widget a larger graph. Right-click a Hardware Monitor icon and choose **Live dashboard** to see CPU, GPU, RAM and network activity together.
- **System Information → Memory** compares Windows and firmware inventories, lists the more complete set of modules and reports how many expose SPD timings. HAWK can recover additional DDR3, DDR4 and DDR5 specifications on supported controllers. These are the modules’ rated timings in nanoseconds. Active controller timings in cycles remain unavailable.
- **System Information → Motherboard** shows supported temperatures, voltages, fan speeds, current and power. HAWK remains the hardware monitoring backend.

### Setup and updates

- If the taskbar fails to return after setup, open **System Information → Windows** and choose **Copy tab**. The tab records the last interactive upgrade and the Explorer recovery decision.
- **Install updates automatically** is off by default. When enabled, scheduled checks verify the release URL, file size, SHA-256 digest and installer build number. Windows attachment policy still applies, and Windows may ask for approval.

### Before installing

The Windows x64 installer is unsigned. Compare its SHA-256 hash with the attached `SHA256SUMS.txt` before running it. Start opening time and total idle memory use vary by desktop. The automated checks do not measure those changes on a physical multi-monitor PC.

[Changes since v0.0.20](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.20...v0.0.21)

## [LegionShell v0.0.20 beta — Idle resource use and taskbar recovery](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.20) — 30 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.20/LegionShell-v0.0.20-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.20/SHA256SUMS.txt)

### Installer and taskbar recovery

- Windows Installer now uses the standard Files in Use dialog instead of asking Restart Manager to close applications automatically. Locked files may require manual closure or a reboot.
- After an interactive upgrade, setup checks taskbar visibility, size, responsiveness and the connection to LegionShell. This includes upgrades that require a reboot.
- If the taskbar stalls or a running controller fails to reconnect, setup can offer a graceful Explorer restart. It asks first because folder windows may close. Restarting Explorer does not replace a required reboot.
- Defer attachment to an unresponsive taskbar and ignore duplicate shutdown requests during cleanup.

### Idle CPU and memory

- With all required event and pointer hooks active, dynamic taskbar tint checks every two seconds on an idle desktop, down from once a second. Active timing stays unchanged.
- Release copies of indexed search results when Start closes while preserving category shortcuts.
- Lower the normal idle icon cache thresholds from 1,024 icons and 8 MiB to 768 icons and 6 MiB. Under memory pressure the thresholds drop to 384 icons and 3 MiB. Skip the cache walk when all icons are guaranteed to fit. Some evicted icons may reload on next use.

### Compatibility

- Remove the Windows 7 application resolver and pre-Windows 8 startup checks. Keep Windows 10 support and classic menu layouts. See the [compatibility audit](https://github.com/legion2000SR/Open-Shell-Menu/blob/v0.0.20/docs/legacy-windows-audit.md).

### Beta testing

The original multi-monitor freeze has not been reproduced on physical hardware. The timer and cache figures describe policy changes. Total CPU and RAM savings depend on the desktop and have not been measured.

The Windows x64 installer is unsigned. Compare its SHA-256 hash with the attached `SHA256SUMS.txt` before running it.

[Changes since v0.0.19](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.19...v0.0.20)

## [LegionShell v0.0.19 beta — Start menu recovery and System Information](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.19) — 28 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.19/LegionShell-v0.0.19-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.19/SHA256SUMS.txt)

### What's new

- **Upgrades and repairs.** Setup waits for running LegionShell components to close, checks that Start responds after installation and retries a failed launch. Removing only Hardware Monitor also restores Start.
- **Start button shortcuts.** The right-click menu now identifies the current user's Start menu folder, the all-users folder and the pinned shortcuts folder.
- **CPU details.** System Information shows one clean model name, readable manufacturer names and more detail about hybrid cores and caches where available. CPUID supplies the model if Windows omits it.
- **GPU memory.** Each adapter's dedicated memory is matched to that device. On supported NVIDIA cards, LegionShell checks physical VRAM against the driver. The refreshed tabs also show additional PCIe and GPU details when available.
- **Responsiveness.** Start can open while shortcut details are still loading. Some badges may appear on the next opening. Shutdown cancels stale search work.

### Installation and testing

Download `LegionShell-v0.0.19-Windows-x64.exe` and compare its SHA-256 hash with `SHA256SUMS.txt`. The installer is unsigned. The optional hardware monitor retains the embedded HAWK backend.

Windows CI checks upgrades, repairs and monitor removal. Multi-monitor recovery on physical Windows 11 systems still needs testing.

[Changes since v0.0.18](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.18...v0.0.19)

## [LegionShell v0.0.18 beta — Portable HAWK hardware monitoring](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.18) — 27 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.18/LegionShell-v0.0.18-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.18/SHA256SUMS.txt)

### What's new

- **CPU and GPU temperature recovery:** switch the hardware-monitoring helper to the embedded portable HAWK driver using LibreHardwareMonitorLib 0.9.7-pre808 and BlackSharp.Driver 1.0.1. Both the local tray backend and optional sensor service explicitly use HAWK.
- **Remove the separate PawnIO dependency:** new installers no longer bundle or offer PawnIO setup or repair. Independently installed copies remain untouched for other applications. Hardware Monitor is still optional, and the optional on-demand sensor service retains its existing consent and lifetime behaviour.
- **Fix hardware backend initialization:** target the self-contained .NET 10 Windows runtime, resolving the session initialization failure seen in the earlier HAWK experiment with .NET 8. CI exercises CPU-only, GPU-only and combined session open/read/close.
- **Improved recovery and diagnostics:** explicitly elevated helpers try local hardware access before using the optional sensor-service fallback. Monitor Options includes a manual HAWK retry, with rate-limited diagnostics and full exceptions in the local log.
- Preserve the existing temperature icons, history, live Start widgets, adaptive sampling, fullscreen low-resource mode and System Information.

### Installation and verification

- Windows x64 installer; Windows 11 is the primary target. No separate sensor driver installer or .NET runtime install is needed. Windows may still require administrator approval for isolated sensor access.
- Development build #517 passed the Windows installer/upgrade tests and the HAWK session checks. The maintainer confirmed the temperature-monitor fix on an Intel Core i9-8950HK laptop. Broader Intel and AMD hardware coverage, driver policy compatibility and on-device overhead remain to be tested.
- The embedded HAWK driver signature and presence in the published helper are checked in CI; the standard setup executable itself is not Authenticode-signed. The attached `SHA256SUMS.txt` checks installer integrity.
- This beta is rebuilt from the merged source; publishing is gated on successful Windows CI, and the release assets are downloaded and checksum-verified.
- LegionShell remains an independent Classic Shell / Open-Shell fork with original authorship and licensing retained.

[Changes since v0.0.17](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.17...v0.0.18)

## [LegionShell v0.0.17 beta](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.17) — 26 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.17/LegionShell-v0.0.17-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.17/SHA256SUMS.txt)

### What's new

- **Detailed System Information:** Processor now includes CPUID, family/model/stepping, instruction sets, topology, hybrid-core classes, cache details, reported clocks and virtualisation capabilities. Graphics adds native DXGI adapter data, 64-bit dedicated VRAM, PCI IDs, driver details and display information. Memory adds DDR technology, module location, form factor, widths and configured voltage, and Motherboard receives additional BIOS information. Each detected GPU remains distinct; ambiguous driver records are not guessed.
- **Hardware-monitor optimisation:** demand-based local CPU/GPU/storage sampling, fewer allocations during sensor selection, and coalesced elevated-service queries. RAM and network updates no longer trigger unrelated hardware-driver reads. Existing temperature warnings, adaptive polling, graphs and recovery remain available.
- **Gaming and fullscreen low-resource mode:** opt in under **Settings → General Behavior → Low-resource mode during gaming and fullscreen**. LegionShell reduces noninteractive background taskbar and optional metric work and defers scheduled release checks when a foreground application covers its monitor. It restores normal operation when fullscreen ends, keeps Start accessible and retains temperature and configured alert sampling.
- **Native performance improvements:** event-driven taskbar tint with bounded fallbacks, cached taskbar geometry, and widget updates limited to visible or actually changed readings.
- **Configurable release notifications:** automatic checks can run hourly, every 6 or 12 hours, daily (default), every two days or weekly. A new eligible release produces one notification; click it to open LegionShell Update. In new configurations, beta releases are included by default; existing explicit preferences are respected. Updates are not installed automatically.

### Installation and verification

- Windows x64 installer; Windows 11 is the primary target. Windows 10 is the minimum supported OS. Hardware Monitor remains optional.
- Master build #510 passed the automated Windows checks. This beta is rebuilt from the merged source with the v0.0.17 updater baseline; publication requires successful Windows CI and the published installer is checked against its SHA-256 checksum.
- The standard CI installer is not Authenticode-signed. The attached `SHA256SUMS.txt` verifies file integrity.
- System Information is read-only and retrieves static hardware inventory only when opened or refreshed. Vendor-specific GPU memory technology, shader counts, PCIe link speeds and live core voltages are not fabricated. Actual hardware readings, gaming behaviour, power use and performance improvements still require on-device testing; no measured CPU or frame-rate gain is claimed.
- LegionShell retains its Classic Shell and Open-Shell heritage, original attribution and licensing.

[Changes since v0.0.16](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.16...v0.0.17)

## [LegionShell v0.0.16 beta](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.16) — 24 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.16/LegionShell-v0.0.16-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.16/SHA256SUMS.txt) · [Full release notes](docs/releases/v0.0.16.md)

- Interactive Start widgets with drag-and-drop ordering, unified widget settings, improved Compact sizing and live network graphs.
- Installer restart recovery.

## [LegionShell v0.0.15 beta](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.15) — 23 December 2026

[Windows x64 installer](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.15/LegionShell-v0.0.15-Windows-x64.exe) · [SHA-256 checksum](https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.15/SHA256SUMS.txt)

### What’s new

- **Legion Midnight** brings dark menus, a matching search box and a selection stripe in your LegionShell accent colour. Choose **Settings → Skin → Legion Midnight** in Classic, Classic with two columns or Windows 7 style. Your existing skin stays selected.
- **12 optional live Start menu widgets** show temperatures, utilisation, power, RAM, VRAM, network speeds, GPU fan speed and drive temperature. Each has its own colour and 24-sample graph. On x64, install and enable Hardware Monitor, open **Settings → Start menu widgets**, choose readings and click **Apply**. Reopen Start to see them. All are off by default and independent of the tray icons.
- **Per-display taskbar controls** let you set a fixed colour and opacity (50–100%) for Windows displays 1–8. Open **Show all settings → Taskbar → Windows 11 taskbar effects**. Unchecked screens retain their shared or dynamic settings. Tint strength and the background image remain shared.

### Before testing

The widget panel uses up to a third of the available menu height and hides when space is limited. Check display assignments if Windows renumbers monitors after docking. Mixed-DPI layouts and the skin’s appearance still need desktop testing.

[Changes since v0.0.14](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.14...v0.0.15)

## [LegionShell v0.0.14 beta](https://github.com/legion2000SR/Open-Shell-Menu/tree/v0.0.14) — 23 December 2026

[Archived release notes](docs/releases/v0.0.14.md) · [Current beta](https://github.com/legion2000SR/Open-Shell-Menu/releases)

### What’s new

- **Choose from 12 hardware indicators.** Right-click a tray reading and select **Show indicators**. Track CPU and GPU temperatures, utilisation and power, RAM and VRAM usage, network download and upload rates, GPU fan speed and the hottest drive. Existing temperature preferences carry over. The ten new indicators start off.
- **See an hour of performance history.** Double-click a reading to open its graph. Switch between six pairs of charts, compare minimum, maximum and average readings, or copy the data. Choose colours, refresh intervals, warning thresholds and optional notifications in **Settings → Hardware Monitor**.
- **Pin folders to the taskbar.** Right-click Start → **Taskbar Folders** to add folders and shortcuts. Pin **Taskbar Folders (LegionShell)** from Start to browse nested folders in one click. Adjust shortcut size and row spacing separately from Windows 11’s taskbar button presets.
- **Apply changes without closing Settings.** Keep your current page and search while testing options. Cancel can discard edits made since the last Apply.
- **Enhanced jump lists.** Enable this option under **Settings → Main Menu** to put pinned items and tasks first and add **Copy path** and **Open file location** for files.

### Fixes and performance

- Keep tray submenus on the parent display, including screens above or to the left of the primary monitor. Usage readings show `%` and power readings show `W` at a consistent text height.
- Recover from sensor service interruptions and retry missing sensors with increasing delays. RAM and network monitoring can run without the elevated service.
- Reduce duplicate settings and translation loading at sign-in. Launch the tray separately so it no longer blocks Start menu startup. Add an opt-in startup profiler.

### Installation

Download **LegionShell-v0.0.14-Windows-x64.exe**. This unsigned beta includes **SHA256SUMS.txt** for verification. The installer’s internal build number differs from the beta version.

Hardware Monitor is optional and selected by default. System Information remains available without it. Sensor availability depends on hardware and driver access. Some readings may require PawnIO approval. Windows controls the spacing of its own app buttons within each preset.

## [LegionShell v0.0.13 beta](https://github.com/legion2000SR/Open-Shell-Menu/tree/v0.0.13) — 21 December 2026

[Archived release notes](docs/releases/v0.0.13.md) · [Current beta](https://github.com/legion2000SR/Open-Shell-Menu/releases)

### Startup and installation

- **Startup fix for build 460.** LegionShell could exit before the Start menu appeared while applying Temperature Monitor settings. Build 461 fixes this for installations with or without the monitor.
- **Temperature Monitor is optional** in x64 setup and selected by default. Deselect it to skip the tray icons and bundled PawnIO installer. System Information stays available from Start.
- **LegionShell Sensor Service** is a separate, opt-in choice. Select **Install on-demand sensor service** during setup or right-click either temperature icon to install or uninstall it later. Installation requires administrator approval and the default Program Files folder.

### Temperature monitoring

- The service runs as Local System on demand. It stops after the last monitoring session disconnects. The tray and Explorer can run without elevation. Some hardware still requires the separately approved PawnIO driver.
- Double-click or middle-click either icon to open Temperature History. Right-click for System Information and monitor options.
- Adaptive polling slows down when readings are stable. Opening a visible graph restores the configured refresh rate. The Start menu retries unexpected tray exits with a limit on rapid restarts.

### Start menu and taskbar

- Defer the hardware viewer, search workers and search rankings until needed. Load visible icons first in delayed-icon mode and trim the cache after menus close.
- Reduce redundant work during menu scrolling, animation and taskbar tint updates. Improve recovery after Explorer restarts and display changes.
- Clean up obsolete build inputs and load several optional Windows libraries only when used.

### Verification

[Windows build 461](https://github.com/legion2000SR/Open-Shell-Menu/actions/runs/50911343033) verified a responsive Start menu controller and clean exit with the monitor installed and removed. The service tests covered demand start, client disconnect, idle shutdown, restart and removal. Physical CPU and GPU readings, multi-monitor behaviour and performance gains still need desktop testing.

See the [full changelog](CHANGELOG.md), [sensor setup guide](Tools/TemperatureMonitor/README.md) and [published release history](https://github.com/legion2000SR/Open-Shell-Menu/releases).

---

## Historical release notes

## LegionShell v0.0.5 — First rebranded prerelease

**Published 13 December 2026 · Windows x64 · Independent community fork**

LegionShell continues the work of **Classic Shell (Ivo Beltchev)** and the **Open-Shell team**. This is an independent fork maintained by `legion2000SR`, not an official Classic Shell or Open-Shell release. Their authorship, licences and copyright notices are preserved.

## New LegionShell identity

- New crimson, charcoal and silver **LegionShell shield** replaces the original clamshell in application resources and Windows icons.
- Updated installer backgrounds and licence-page artwork; renamed the installer, Start-menu shortcuts, settings windows, updater, temperature tray tooltips and System Information viewer.
- Kept the historical **Classic Explorer** and **Classic IE** feature names and the original contributor credits.
- Preserved MSI UpgradeCodes, internal executable names, Windows integration identifiers, settings/registry keys and the existing `Program Files\Open-Shell` directory to support upgrades from L2K builds. The source repository URL has not changed.

## Built-in CPU and GPU temperature monitoring

**Included in v0.0.5 (originally introduced in the earlier L2K previews):**

- Separate Windows **system-tray icons** show live CPU and GPU temperatures in **°C**, including sensor details on hover. An unavailable reading displays `--`; it is not replaced with an invented temperature.
- Independent colour and visibility settings: **CPU blue** (`#3B82F6`) and **GPU neon green** (`#39FF14`) by default, with user-selectable colours.
- Configurable **1–30-second polling**, warning threshold and warning colour, enable/disable controls, and Start-button context-menu toggle.
- Right-click either temperature icon to open **System Information...**, show or hide readings, open LegionShell Settings, select **Restore missing CPU icon**, or **Refresh temperature tray icons**. Double-click opens System Information.
- Monitoring runs in the bundled `NativeSensorHost.exe` using **LibreHardwareMonitorLib 0.9.6**, separate from Explorer's UI thread. No additional desktop monitoring application is required. Disabling monitoring stops sensor polling and removes both tray icons.

### Optional PawnIO driver for CPU sensors

- The x64 installer **bundles the official signed PawnIO 2.2.0 setup**, which may enable access to CPU temperature sensors. **PawnIO is not silently installed**.
- If the CPU reading remains unavailable after three successful polls, LegionShell can offer the driver installation **once**. Installation requires the user's explicit agreement and **Windows UAC approval**. Declining leaves the GPU monitor working and suppresses repeated prompts; manual setup remains available via **Set up CPU sensor access (PawnIO)...** in the tray menu.
- **Run temperature monitor as administrator...** can elevate only the sensor helper for the current session. Optionally, **Run temperature monitor as administrator at sign-in** creates a per-user scheduled task after explicit consent/UAC, so the helper can start elevated at subsequent logins. This requires an administrator Windows account. Neither Explorer nor the Start menu is elevated.
- PawnIO and administrator access **do not guarantee** a CPU reading for every processor or Windows configuration. Missing CPU readings remain `--`. Diagnostics are stored locally at `%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log`, not uploaded.

## Windows 11 usability and reliability

- **System Information opens on the first click**, with a small prewarmed window, auto-sized columns and detailed hardware information loaded only when requested. The first-click correction was confirmed on a Windows 11 desktop before the rebrand.
- The Overview displays **all detected graphics adapters**, including integrated and discrete GPUs. WMI inventory queries have bounded timeouts so an unresponsive provider need not freeze the viewer.
- Improved Explorer restart and delayed-start recovery, taskbar-hook checks, Windows 11 multi-monitor support and mixed-DPI handling. Interactive verification across all hardware configurations is still ongoing.
- The **Check for LegionShell updates...** menu command checks published releases in this fork's GitHub repository, not upstream Open-Shell or Windows Update. Since v0.0.5 is a **prerelease**, enable **Include pre-release versions** when appropriate.

## Download, validation and known limitations

The v0.0.5 download has been retired. The release was produced by successful [Windows CI run #302](https://github.com/legion2000SR/Open-Shell-Menu/actions/runs/49146801150), which checked compilation, installer extraction, packaged sensor helper and MSI contents. This CI-published prerelease **is not SignPath-signed**.

Back up customised settings before upgrading. A green CI run does not guarantee every CPU/GPU sensor, elevation-at-logon configuration, Explorer restart or Windows 11 display arrangement has been tested on a real desktop. The exact installer build number may differ from the `v0.0.5` public release tag to keep successive development MSI upgrades ordered.

**More information:** [Complete changelog](https://github.com/legion2000SR/Open-Shell-Menu/blob/master/CHANGELOG.md) · [CPU/GPU monitoring and PawnIO guide](https://github.com/legion2000SR/Open-Shell-Menu/blob/master/Tools/TemperatureMonitor/README.md) · [Classic Shell](http://www.classicshell.net/) · [Open-Shell](https://github.com/Open-Shell/Open-Shell-Menu).

---

## Historical release notes — Open-Shell L2K Fork v0.0.1

**First public preview · branded Windows x64 installer · 11 December 2026**

Open-Shell L2K Fork is based on [Open-Shell](https://github.com/Open-Shell/Open-Shell-Menu), descended from Classic Shell. This is an independent fork, **not** a replacement for or an official release by upstream. The comparison below covers fork-specific changes relative to the upstream feature set, including the [upstream v4.4.202 preview](https://github.com/Open-Shell/Open-Shell-Menu/releases/tag/v4.4.202) (12 October 2026). Upstream already has Windows 11 support, accessibility improvements, dark-mode Explorer features and security fixes; those are not claimed as L2K inventions.

## Performance and responsiveness highlights

**What's actually faster in L2K:** the Start menu search code avoids redundant sorting when its program or autocomplete collections are already ordered. In upstream's examined search path, `std::sort` is invoked on each results refresh; L2K checks `std::is_sorted` and only runs the full sort if needed ([PR #19](https://github.com/legion2000SR/Open-Shell-Menu/pull/19)). That reduces work during repeated searches on unchanged ordered lists.

| Performance area | Upstream baseline | L2K v0.0.1 | Evidence |
| --- | --- | --- | --- |
| Already-sorted program/autocomplete lists | Unconditional full sort on results refresh | Linear order check; skip full sort when already ordered | Verified source change; faster in a synthetic sorted-list microbenchmark |
| Unsorted lists | Full sort | Order check, then full sort | A small extra check may cost time; no general win claimed |
| Search-result allocations | Existing implementation | No new persistent search cache or allocations from this optimisation | Source-level inspection, **not** a measured RAM reduction |
| Menu opening and interaction | Existing upstream implementation | Windows 11 taskbar/DPI and defensive initialization refinements | Functional changes; **no** controlled menu-opening latency comparison yet |
| Temperature polling impact | No integrated L2K tray temperature helper | Monitoring runs in a separate helper, off the Start menu/Explorer UI thread | Architecture prevents polling on the UI thread; total system memory/CPU may increase when enabled |
| Repeatable speed and memory tests | Existing upstream tooling | Added `Tools/Performance/Measure-OpenShell.ps1` for median/p95 menu visibility latency, private bytes, working set, CPU, handles and thread count | Instrumentation available; no upstream-vs-L2K desktop results yet |

### Synthetic sorting benchmark (not an application benchmark)

In a native C++ **Linux/GCC -O2** microbenchmark of already-sorted lists, the check-before-sort technique was measured at roughly **79.8%–93.6% less time in the isolated sorting operation** for lists from 100 to 20,000 entries. This measures an algorithmic scenario, **not the actual Open-Shell search implementation running on Windows 11**, and must **not** be interpreted as a 79%–94% faster Start menu. For shuffled inputs the measured difference was negligible. These are development observations, not official release performance guarantees.

**Bottom line:** v0.0.1 includes a concrete search hot-path optimisation, extra responsiveness-oriented Windows 11 handling and reproducible profiling tools. **An overall speed, idle RAM or CPU advantage over upstream has not yet been demonstrated**. A fair claim will require A/B runs of upstream and L2K builds on the same Windows 11 hardware, configuration and program set, with temperature monitoring controlled consistently.

## How L2K differs from upstream

| Component | Existing upstream Open-Shell | L2K Fork addition / refinement |
| --- | --- | --- |
| Classic Start menu, Explorer toolbar | Customisable Start menu, Start button and Explorer customisation | Preserved, while maintaining additional Windows 11-specific hardening |
| Explorer process identification | Existing Explorer integration and hooks | Verify process image identity via limited-query permissions before hook injection; fail safely on process/name lookup errors |
| Taskbar window ownership | Existing primary and secondary taskbar support | Additional checks that discovered taskbar windows actually belong to Explorer; prevent accidental attachment to unrelated windows |
| Secondary taskbars | Existing multi-monitor implementation | Detect duplicate secondary taskbars, avoid repeated subclass/drop-target registration, rescan after display changes, prune stale records |
| Per-monitor DPI | Existing DPI and scaling handling | Refresh Start-button fonts/bitmap for DPI changes and calculate placement from each taskbar's real monitor bounds and live dimensions |
| Display and theme changes | Existing settings and display handling | Explicit Start-button bitmap/position synchronization after scaling, theme, settings and display changes |
| Start-button bitmap/animation | Custom images and animated button support | Check for absent or malformed bitmap data, animation headers and dimensions before accessing pixels or creating DIBs |
| Explorer initialization | Existing startup path | Avoid unverified desktop-window fallbacks, guard worker thread creation, handle missing desktop/process data defensively |
| CPU/GPU temperature UI | No L2K-style bundled temperature tray monitor | Two actual notification-area icons with compact outlined Celsius numerals; separate colour settings and visibility toggles |
| Sensor polling | Not provided as this integrated fork feature | Bundled x64 `NativeSensorHost.exe` and LibreHardwareMonitorLib 0.9.6 run outside the Explorer and Start menu UI thread |
| Monitor controls | Not applicable | Open-Shell Settings page: enable/disable, CPU/GPU toggles, polling every 1–30 seconds, warning temperature and colour, tooltips; Start-button context-menu toggle |
| Temperature colours | Not applicable | CPU default blue `#3B82F6`, GPU default neon green `#39FF14`, independently configurable |
| Privileged CPU sensor access | Not applicable | Optional official PawnIO 2.2.0 driver setup with explicit consent and integrity checks; only isolated sensor helper elevated when selected |
| Elevated startup | Not applicable | Optional per-user Task Scheduler interactive logon task, rather than elevating Explorer; post-reboot behaviour still needs hardware verification |
| Search sorting | Existing program-list and autocomplete sorting | `std::is_sorted` guard skips a full `std::sort` when data is already ordered |
| Performance visibility | Existing CI and development tooling | Interactive PowerShell benchmark samples menu keypress-to-visible-window latency and `StartMenu.exe` private memory, working set, CPU, handles and threads |
| Installer validation | Existing build and installer pipeline | Verify x64 sensor host, optional driver payload, MSI inputs, setup/bootstrapper extraction and benchmark script syntax in CI |

### 1. Windows 11 taskbars and multiple monitors

L2K adds targeted code for duplicate secondary-taskbar prevention and cleanup when external monitors disconnect, taskbars are recreated or display topology changes. The Start button is re-synchronised with taskbar monitor bounds and live dimensions, and graphics/fonts are refreshed when per-monitor DPI changes. See [Windows 11 development changes](https://github.com/legion2000SR/Open-Shell-Menu/pulls?q=is%3Apr+is%3Amerged) and [regression checklist](docs/windows11-validation.md).

**Why it matters:** these changes address specific scenarios that can otherwise cause misplaced buttons, old taskbar records, duplicate hooks and incorrect scaling. They do **not** establish that every mixed-DPI configuration has been tested.

### 2. Explorer safety and resource handling

The fork adds checks for actual Explorer process identity and taskbar window ownership before hooking, safer handling of unavailable desktop information, failed worker-thread creation and malformed/missing Start-button resources.

**Why it matters:** the intended result is safer failure behaviour and a lower chance of some Explorer/Start-menu crashes. No independently measured crash-rate comparison is available. Upstream also maintains its own ongoing reliability fixes.

### 3. Built-in CPU/GPU temperatures

L2K's most visible addition is **two separate system-tray temperature icons**. Users can change CPU/GPU number colours, hide either reading, configure warning colours and thresholds, adjust the 1–30-second refresh interval, and use the Settings page or Start-button context-menu toggle. A missing reading displays `--`.

Hardware polling runs inside a bundled sensor helper rather than the Explorer UI thread. A separate desktop monitoring application is not required. Optional signed PawnIO installation is explicit, and optional elevation is scoped to the helper rather than the Start menu or Explorer. Hardware coverage and unattended elevated startup still need on-device validation. See [monitor documentation](Tools/TemperatureMonitor/README.md).

### 4. Search latency and memory measurement

Search program and autocomplete lists can already be sorted. In that case, L2K uses an order check to avoid unnecessary full sorting. This improves the specific sorted-list algorithm path but is **not** evidence of faster overall Start menu opening.

The fork also ships [an interactive Windows measurement tool](Tools/Performance/README.md) to measure Ctrl+Esc-to-visible-window latency, private memory, working set, CPU, handles and threads. Use identical hardware, OS and settings to compare L2K with upstream before making percentage claims.

**Not demonstrated:** an overall memory reduction, lower CPU use in real-world activity, fewer Explorer crashes or faster end-to-end Start-menu opening than upstream.

### 5. Packaging and validation

The new x64 sensor helper and optional PawnIO installer payload are packaged within the **same Open-Shell setup EXE**. There is no compulsory second desktop monitoring installer. Windows CI checks compilation, installer assembly, extracted MSI payload and PowerShell benchmark syntax. The validated build passed [Windows CI run #48806739368](https://github.com/legion2000SR/Open-Shell-Menu/actions/runs/48806739368).

## L2K identity in Windows

The **rebuilt v0.0.1 installer** now identifies itself as **Open-Shell L2K Fork** in Windows file-version product/company metadata, setup naming and Windows installed-app details. Open-Shell Settings is titled as the L2K fork, the homepage action opens this fork's GitHub repository, and the installer support/website links point to the fork. Original Classic Shell and Open-Shell author credits remain intact. Existing internal executable names, installation directory and MSI UpgradeCode remain unchanged for compatibility. As this is a reissued preview under the same version, check the installer upgrade behaviour on your system and back up settings before replacing the earlier build.

## First preview archive

The original preview installer has been retired. [Get the current beta](https://github.com/legion2000SR/Open-Shell-Menu/releases).

The first branded preview superseded the earlier pre-branding build.

**Preview limitations:** CI proves the package built and extracted, not that all Windows 11 taskbar configurations, hardware temperatures, elevated logon tasks or long-running memory usage work on all devices.

Further details: [CHANGELOG.md](CHANGELOG.md) · [Windows 11 validation](docs/windows11-validation.md) · [Temperature Monitor](Tools/TemperatureMonitor/README.md) · [Performance benchmarking](Tools/Performance/README.md).
