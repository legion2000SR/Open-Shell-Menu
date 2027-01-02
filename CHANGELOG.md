# Changelog

## Unreleased

### Windows 11 compatibility and resource endurance

- Coalesce folder changes without repeatedly rearming already-dirty directory watches during the same debounce window. Changes during indexing trigger the next scan; Exit remains immediately responsive.
- Hardware graph groups retain their own sample cadence; Start widget sparklines advance only when their metric is sampled. Shared widget frames remain fresh without writing on unrelated worker wakes. The existing HAWK backend and sampling/alert settings remain unchanged.
- Recover transient Windows 11 taskbar tint upload failures on the existing bounded fallback scan, without repeatedly allocating surfaces on active timer ticks or retrying intentionally disabled overlays.
- Compare against the preceding v0.0.23 Dock Edition beta and upstream using 100 warm menu opens per build, idle CPU and memory, and before/after resource counts in the isolated Windows runner.

## v0.0.23 beta — Dock Edition (2 January 2027)

[Release notes](docs/releases/v0.0.23.md) · [Changes since v0.0.22](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.22...v0.0.23)

### Shortcut Dock

- Added a dedicated Dock page in settings, available without Show all settings. Moved the six existing preferences from Taskbar, preserving saved values. Apply updates the running dock and Cancel discards unapplied changes.
- Added a persistent, optional Lock dock setting and checked context-menu entry. Locks shortcut/separator additions, removals, reordering and changes until unlocked; retains launch, navigation and appearance controls. Off by default.
- Added persistent opacity from 20–100% and rounded or square corners in settings and the dock menu. The defaults retain the solid, rounded appearance. High contrast keeps the dock opaque.
- Newly dropped desktop and File Explorer shortcuts now insert at the pointer's indicated boundary, including between dividers or spacers. Multiple selected shortcuts stay together in source order; the add button still appends. Duplicate, cancelled, outside-window and move-only drops leave the existing order unchanged.
- Improved internal dock reordering with a visible insertion line, before/after placement, slight end overrun, dragging to the end, mouse-wheel paging during a drag and cancellation. Corrected the add button's symmetrical plus glyph.
- Retains optional enablement, all four edges, per-display positioning and mixed-DPI layout, five size presets and custom edge resizing, always-on-top toggle, dividers and spacers, growing/paged layout and private shortcut copies from v0.0.22.

### Documentation and validation

- Updated the README, release notes and changelog to cover the complete dock and existing Start, monitoring, performance, recovery and update features. Published beta uses a direct x64 EXE with SHA-256 checksum.
- Expanded Windows regression coverage for external file drops, multi-selection placement, duplicate and cancelled drops, lock/unlock, saved settings, drag reordering, window opacity and corner styles. Added drop-boundary checks at multiple DPI scales and all four edges.

## v0.0.22 beta — Shortcut Dock (1 January 2027)

[Release notes](docs/releases/v0.0.22.md) · [Changes since v0.0.21](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.21...v0.0.22)

### Shortcut Dock and Start

- Added an optional Shortcut Dock. Enable it in Taskbar settings or by right-clicking Start, then drop desktop shortcuts onto any part of the dock. Choose a screen and edge, reorder icons and page through longer lists. Removing a pin leaves the original in place.
- Group related shortcuts with a divider line or a blank spacer. Both can be dragged, converted to the other style or removed. Section breaks take less room than icons and persist with the shortcut order.
- Start's right-click menu uses shorter rows, smaller icons and tighter spacing to match the temperature tray menu. The dock now sits closer around its icons while retaining the resize handle's full mouse target.
- The dock now has a Compact preset and a draggable inside edge for custom icon sizes from 16 to 64 px. Turn off **Always on top** to let other windows cover it. Both preferences are available in the dock menu and Taskbar settings.

### Setup, monitoring and performance

- After an interactive upgrade, setup checks previously visible secondary taskbars that are still on connected secondary displays. System Information → Windows reports the taskbar counts. Restarting an unresponsive Explorer still requires consent.
- Added two optional HAWK readings for the highest motherboard fan speed and a named CPU Vcore sensor. Both have widgets, tray indicators and history. Unidentified voltage inputs remain unavailable.
- Resize a Start widget with **Ctrl + mouse wheel**. Drag into the gap between widgets to reorder them. Old layouts keep their order and compact CPU/GPU labels stay short.
- The live dashboard now offers 15 minutes, one hour and 24 hours alongside one and five minutes. Performance History adds a 24-hour view. Day views retain minute samples in memory.
- Start trims only cold icon candidates when only the cold budget is exceeded. Idle spare search workers exit after ten seconds and cancelled searches stop traversing PATH and packaged app lists.
- Removed the Windows 7 Start button search and obsolete version checks during shortcut lookup. Added a Windows runner comparison of extracted menu builds using a simulated taskbar.

## v0.0.21 beta — Happy New Year 2027! (1 January 2027)

[Release notes](docs/releases/v0.0.21.md) · [Changes since v0.0.20](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.20...v0.0.21)

### Start menu and desktop

- Start skips registry and known-folder lookups for new-program highlighting when the current index has no eligible shortcuts. Each opening checks for additions.
- Start releases transient and replaced icon images after the last menu closes when the cache is idle. Never-painted icons can use at most half the normal idle bitmap budget. Painted icons retain their existing budget.
- Start reads the widget switches together and skips shared sensor memory when all tiles are off. Painting skips tiles outside the damaged area. The controller handles periodic release checks independently of opening Start.
- Idle spare search threads exit after 30 seconds. The first worker remains available for the next query.
- The Start context menu uses the clicked display for scaling and spacing. Icons, selection and hover states follow the theme. Widget dragging uses a DPI-scaled threshold.
- Compact CPU and GPU temperature widgets use the shorter labels **CPU** and **GPU**. Other widget sizes retain the full labels.
- Start widgets gain a large graph size and presets for two columns, a compact grid or a spotlight reading. Dragging still sets the order.

### Setup and monitoring

- System Information → Windows shows the last interactive upgrade and the taskbar recovery decision, including cases in which no Explorer restart prompt appeared.
- The live dashboard graphs CPU, GPU, RAM and network activity while visible. System Information can show supported motherboard readings and DIMM SPD timings through the existing HAWK backend.
- The sensor service returns memory readings before the board scan. If a DIMM exposes no usable timing sensors, System Information checks its local report for SPD timings and explains missing readings.
- The Memory tab compares Windows and firmware inventories, lists the more complete set of modules and reports SPD readability separately. A read-only HAWK fallback checks accessible DDR3, DDR4 and DDR5 base timings on supported controllers. Large sets of timing readings share space across modules.
- Automatic update installation is optional and off by default. It checks release identity, size, SHA-256, Windows attachment policy and a newer numeric installer build before launch.

### Validation

- Added Windows checks for the dashboard lifecycle, HAWK inventory requests, update metadata, widget settings, worker expiry and recovery decisions. The [performance guide](Tools/Performance/README.md) separates runner measurements from interactive Windows 11 testing.

## v0.0.20 beta — Idle resource use and taskbar recovery (30 December 2026)

[Release notes](docs/releases/v0.0.20.md) · [Changes since v0.0.19](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.19...v0.0.20)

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

## v0.0.19 beta — Start menu recovery and System Information (28 December 2026)

[Release notes](docs/releases/v0.0.19.md) · [Changes since v0.0.18](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.18...v0.0.19)

### Expanded processor and graphics inventory

- System Information now shows the CPU model once in the Processor tab and uses the same name in Overview. It falls back to CPUID if Windows omits the model, removes trademark markers and shows Intel or AMD as the manufacturer while retaining the raw CPUID vendor ID.
- Processor: report CPUID frequency specifications (where enumerated), TSC frequency, physical/virtual address widths, Intel VT-x or AMD-V, NX, invariant TSC, cache-line size and hybrid capability. Show Windows core efficiency/performance classes with physical core and logical thread counts. Include a separately labelled Windows power-manager operating-clock snapshot on single processor-group machines; these are not instantaneous measured clocks or boost limits.
- Graphics: collect current and device-maximum PCIe link generation and lane width from the exact Windows PnP devnode across supported vendors. Keep the device capability separate from the negotiated link and dedicated video RAM separate from system memory.
- On NVIDIA cards, query the public NVAPI for GPU architecture and chip IDs, GPU core count, video-memory bus width, VBIOS version, bus type and current/base/boost core clocks plus memory/video-engine clock snapshots. Match every result to the exact adapter LUID. A separate bounded vendor-detail worker cannot invalidate the independently collected VRAM reading when the detailed query times out.
- Display the reported WMI video-memory technology when available. Windows' legacy WMI enumeration and public NVAPI do not reliably identify GDDR generation; do not guess GDDR6/GDDR7, memory manufacturer, or GPU process node. Vendor-specific extra metrics unavailable on unsupported drivers are omitted.
- Add deterministic ABI, frequency-unit, PCIe-link formatting and hybrid-topology parsing tests, and mixed-GPU attribution regression cases. No new sensor driver, HAWK session, background timer or continuous polling is introduced.

- Fix the live MSI repair handover regression caught by Windows builds #520 and #521. Capture the intended controller launch after feature validation and launch from the embedded setup helper only after commit, with a bounded responsiveness check and at most one retry if its initial launch fails/exits. Preserve full-uninstall and NOSTART suppression; the CI repair and monitor-removal tests remain mandatory and now print MSI action diagnostics on failure.

### System Information graphics and presentation

- Resolve dedicated GPU memory by the exact Windows adapter LUID. Cross-check DXGI with DXCore; on NVIDIA cards, prefer the physical framebuffer capacity from the installed NVAPI driver when its single physical GPU maps unambiguously to that same LUID. Preserve differing OS-reported values and identify the source. Never substitute shared system RAM or another adapter's memory; WMI-only cards show unavailable VRAM.
- Keep the optional NVIDIA query in its own deadline-bounded inventory worker, with no new driver, service, or periodic polling. Add regression coverage for reversed integrated/discrete adapter order, incorrect Windows-reported VRAM, unmatched vendor results and fallback behaviour.
- Refresh the first-party System Information styling: clearer accent-highlighted GPU/model headings, more readable text and spacing, larger top tabs, meaningful Overview ordering, and fewer automatic size changes during collection. Preserve high contrast support, copy, refresh and close behaviour.

### Start button context menu

- Clarify the three folder-opening commands: **Open Start menu folder (current user)**, **Open Start menu folder (all users)**, and **Open pinned shortcuts folder**. Existing destinations, policies, and pinned-folder visibility are unchanged. New localisation keys fall back to the explicit English labels until translated.

### Installer recovery and native lifecycle optimisation

- Retry graceful controller exit while a modal menu/drag prevents shutdown, within a fixed 15-second deadline. Do not force-kill Explorer or other applications. Wait for the original process rather than treating the exit-command launcher as the completed shutdown.
- Close the registered LegionShell updater, signal the current-session sensor tray, ask standalone sensor windows to close, and wait on verified process handles within bounded deadlines. Retain Windows Installer Files in Use and reboot handling when a process cannot exit.
- During successful interactive installation, verify a responsive replacement Start menu rather than just an existing hidden window. Make at most one fallback launch and check Explorer attachment separately. On unsuccessful upgrades, attempt to restore the previously running controller after rollback.
- Extend the post-install mutex handover, avoid full settings initialization for manual reload, close owned mutex handles and explicitly report handover failures. Restore Start after removing only Hardware Monitor; honour NOSTART and full uninstall.
- Remove the indefinite Explorer UI-thread wait for background shortcut preload: defer frequent-program enrichment and new-program badges until a subsequent menu open if the preload is still pending. Ordinary program discovery and directory-change detection remain intact.
- Cancel stale search enumeration during manager shutdown and decode installer payload in fixed-size blocks instead of allocating whole sections. No change to the HAWK backend, polling preferences or hardware capabilities.
- Add Windows CI tests for active controller reload, repair with a running controller, and monitor-only removal with responsive Start replacement. Real Windows 11 and multi-monitor reload behaviour still needs testing.

## v0.0.18 beta — Portable HAWK hardware monitoring (27 December 2026)

[Release notes](docs/releases/v0.0.18.md) · [Changes since v0.0.17](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.17...v0.0.18)

### Portable HAWK hardware monitoring

- Build #515 exposed a hardware-session ArgumentNullException both in the elevated tray and the sensor service. Target the modern .NET 10 Windows runtime supported by the pinned upstream HAWK library and its dependencies (the prior .NET 8 package combination produced unsupported-framework warnings). Add real CPU-only, GPU-only and combined session open/read/close regression checks before packaging, and record full exception details locally in both providers. Build #517 passed Windows CI and the maintainer confirmed the temperature-monitor fix on an Intel Core i9-8950HK laptop. Broader hardware compatibility remains to be tested.

- Replace LegionShell's separate PawnIO installer and repair workflow with the embedded portable HAWK driver (LibreHardwareMonitorLib 0.9.7-pre808 and BlackSharp.Driver 1.0.1). Explicitly use HAWK for the tray, optional service and old diagnostic modes; there is no automatic driver fallback.
- Keep the same isolated elevation and service settings, adaptive polling, history and low-resource behaviour. The last sensor session closes on disable or disconnect; the upstream driver manages kernel-service cleanup. Add a manual retry under Monitor Options and rate-limited backend diagnostics.
- Remove the old driver setup payload from new MSI builds; preserve the optional monitor registry feature and service controls. Upgrade smoke tests check that the obsolete payload is gone. Existing shared PawnIO installations are not modified.
- Verify the embedded HAWK PE resource in the self-contained helper and the driver's Authenticode signature in CI. The preceding experiment had missing temperatures, and build #514 recovered CPU sensing by repairing PawnIO. Build #517 confirmed the replacement HAWK approach on the affected laptop without a separate PawnIO dependency.

### CPU temperature recovery

- Retain the service/direct-provider selection fix: the explicitly elevated sensor helper attempts direct hardware access first, using the service only after a local exception. Normal helpers remain service-first.
- Preserve the one-time isolated CPU elevation offer and rate-limited diagnostics of missing readings, now for HAWK rather than the retired separate driver installer.

## v0.0.17 beta — Detailed hardware information and low-resource mode (26 December 2026)

[Release notes](docs/releases/v0.0.17.md) · [Changes since v0.0.16](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.16...v0.0.17)

### Detailed System Information

- Expand Processor with native x86 CPUID family/model/stepping, specification, OS-enabled instruction sets, Windows physical-core and processor-package topology, SMT and hybrid performance classes, and per-level cache sizes, counts, line size and associativity. Show firmware-reported socket, clocks, widths and virtualisation capability when available. Clock values are inventory snapshots, not live frequency telemetry.
- Expand Graphics with native DXGI adapter enumeration, 64-bit dedicated video memory (including cards over 4 GiB), dedicated/shared system-memory limits, PCI vendor/device/subsystem/revision IDs, Windows driver version/date and display mode, colour depth and refresh rate. Merge driver and native records only on unique PCI IDs or unambiguous names; keep separate identical adapters and do not guess driver attribution.
- Expand memory modules with SMBIOS DDR generation, slot/bank, form factor, reported speed, data/total width and configured voltage; add BIOS release date and SMBIOS version. Omit unreported values rather than fabricating specifications.
- Keep current dark theme, top tabs, per-tab Copy and read-only local inventory. Native probes use the existing isolated, deadline-bounded worker mechanism, with no additional sensors, driver, continuous polling or D3D device. Add CI checks for native CPUID worker, DXGI ABI/worker, >4 GiB memory formatting and multiple/identical GPU merging.

### Hardware monitor driver and sampling optimisation

- Separate the CPU/GPU/storage driver schedule from RAM and network updates. Fast traffic or memory readings no longer trigger hardware-driver or elevated-service reads when no driver-backed indicator is due. The local reader updates only due hardware groups, while the existing service protocol remains compatible with older clients and requests all configured groups only when a driver sample is due.
- Keep CPU/GPU temperature samples fresh for the existing adaptive polling policy; cached readings are not counted as additional stability samples. Retain configured intervals, warning behaviour, history, missing-sensor recovery, fullscreen settings and prompt backend retry. A slow driver operation cannot publish another group's stale reading against a newly elapsed deadline.
- Replace per-poll LINQ sensor-list allocations with one bounded priority scan of the hardware tree, reusing selected sensor arrays for extended metrics. Keep Intel, AMD and NVIDIA temperature selection and validation rules.
- Do not close and reopen the same hardware groups when switching between temperature-only and extended metrics. The optional elevated service coalesces identical concurrent requests within 200 ms and invalidates its cache on backend changes or failures.
- Add deterministic deadline, partial-snapshot merge and retry checks. Driver calls are reduced by design in mixed-refresh configurations; actual CPU, RAM and power savings require on-device measurements.

### Gaming and fullscreen low-resource mode

- Optional **General Behavior → Low-resource mode during gaming and fullscreen** automatically detects a fullscreen foreground application on its own monitor; ordinary maximised windows and the desktop are excluded.
- After interaction settles, extend event-driven taskbar tint fallback checks from 1 to 2 seconds and full scans from 6 to 12 seconds; foreground events, menu opening and taskbar interaction still wake the scheduler immediately. Hook failures retain the original bounded fallback.
- Defer new automatic update checks while fullscreen; the check stays due and is retried by the existing watchdog. Manual checks remain available.
- Back off noncritical utilisation, memory, power and network-indicator sampling/publication to at least 5 seconds when alerts and live graphs are inactive. Preserve temperature, drive, fan and configured alert sampling, existing history, and longer user-selected intervals. Restore normal cadence when fullscreen ends or settings/graph demand changes.
- Default off; no process suspension, priority adjustment or extra polling thread. Actual gaming CPU, frame-time and power improvements require on-device measurement.

### Native performance and event-driven processing

- Dynamic taskbar tint now wakes on foreground, minimize/restore and move/resize-end events. With all hooks registered, the quiet fallback timer runs every 1 second instead of 500 ms, and the full window scan every 6 seconds instead of 1.5 seconds. Interactive cadence is unchanged; hook failures retain the previous bounded fallback.
- Cache taskbar rectangles, visibility and monitor assignment until a geometry event or fallback scan. Ordinary cursor movement away from the taskbar no longer promotes the tint scheduler to its active rate.
- Start menu widget refreshes stop while search or a short display hides the panel. Timestamp-only feed changes and hidden readings do not trigger repaints; Compact tiles ignore history-only changes; changed tiles invalidate their own rectangles. Stable layout, drag previews and stale-feed handling are retained.
- Keep automatic update scheduling inside the existing native Start menu DLL, rather than linking its settings/dialog implementation into the lightweight controller executable.
- Extend deterministic policy and widget snapshot checks. The timer-rate reduction is a design property; CPU, power, responsiveness and hardware-specific behaviour still require matched on-device measurement.

### Update notifications

- Show a Windows notification with the new release version once per available beta or stable release. Selecting the notification opens LegionShell Update; updates are never installed automatically.
- Right-click Start → **Check for LegionShell updates...** and select a check period: hourly, every 6 or 12 hours, daily (default), every 2 days or weekly. Existing explicit pre-release preferences are respected; new configurations include beta releases by default.
- Reuse the existing Start menu watchdog to check when the interval is due, even while the menu is closed. Automatic checks are coordinated across Start and Explorer, retry failed requests after at least one hour, and run network work off the UI thread. Manual checks remain immediate.

## v0.0.16 beta — Interactive Start widgets and live network graphs (24 December 2026)

[Release notes](docs/releases/v0.0.16.md) · [Changes since v0.0.15](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.15...v0.0.16)

### Start menu widgets

- Choose which of the 12 readings to show, set their colours and sizes, and arrange them on one **Settings → Start menu widgets** page. **Move up** and **Move down** skip unticked readings. **Reset order** preserves your other choices.
- Drag widgets directly in Start to preview and save a new layout. Press Esc or release outside the tiles to cancel. Each reading keeps its size and colour when moved.
- Right-click a widget to change its colour or size, or remove it from Start without affecting its tray indicator.
- **Compact** tiles stay short beside **Standard** tiles and fit the label and value on one line when space permits. **Standard** shows a trend graph. **Full width** gives the reading its own row.
- On short displays, Full width can temporarily switch to Standard without resetting Compact tiles. Clicking the gap below a Compact tile no longer activates the reading.

### Live graphs

- Click a Start menu widget to open its performance graph. Widget-only readings use the latest 24 samples without enabling tray history.
- Open **Network activity** from the tray or a network widget to see separate download and upload graphs for the last 60 seconds. The scales adapt to small transfers. Live sampling pauses while the window is hidden or minimised.

### Installation and upgrades

- Retry Start menu launch after an interactive upgrade if the installer fails to bring it back. Wait for the previous instance to release its desktop mutex before starting the replacement.

- Keep the Windows upgrade test working after old beta downloads are retired. Verify the original v0.0.9 installer by SHA-256 and use the pinned source revision if the build artifact and cache expire.

## v0.0.15 beta — Legion Midnight, live widgets and per-display taskbars (23 December 2026)

[Release notes](docs/releases/v0.0.15.md) · [Changes since v0.0.14](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.14...v0.0.15)

[Full history since the fork](docs/DEVELOPMENT_HISTORY.md) · [Version index](#version-index) · [Current beta](https://github.com/legion2000SR/Open-Shell-Menu/releases)

### What’s new

- **Legion Midnight** brings dark menus, a matching search box and a selection stripe in your LegionShell accent colour. Choose **Settings → Skin → Legion Midnight** in Classic, Classic with two columns or Windows 7 style. Your existing skin stays selected.
- **12 optional live Start menu widgets** show temperatures, utilisation, power, RAM, VRAM, network speeds, GPU fan speed and drive temperature. Each has its own colour and 24-sample graph. On x64, install and enable Hardware Monitor, open **Settings → Start menu widgets**, choose readings and click **Apply**. Reopen Start to see them. All are off by default and independent of the tray icons.
- **Per-display taskbar controls** let you set a fixed colour and opacity (50–100%) for Windows displays 1–8. Open **Show all settings → Taskbar → Windows 11 taskbar effects**. Unchecked screens retain their shared or dynamic settings. Tint strength and the background image remain shared.

## v0.0.14 beta — Hardware Monitor and Taskbar Folders (23 December 2026)

[Release notes](docs/releases/v0.0.14.md) · [Changes since v0.0.13](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.13...v0.0.14)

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

## v0.0.13 beta — Optional monitoring, startup fixes and performance (21 December 2026)

[Release notes](RELEASE_NOTES.md) · [Changes since v0.0.12](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.12...v0.0.13)

### Startup and installation

- Fix the Start menu startup crash when applying Temperature Monitor settings with or without the optional feature.
- Make Temperature Monitor an optional x64 setup feature, selected by default. Keep System Information available independently.
- Offer a separate on-demand sensor service in setup and on both tray icons. Stop after the last client disconnects and recover the normal tray after an unexpected exit.

- Recover from unexpected exits of the normal tray helper using the existing Start menu watchdog. Limit rapid restarts to three and skip clean exits.
- Add installed-program regression tests for normal Start menu launch and exit with and without monitoring, service demand start and shutdown, and removal of the optional monitor feature.

### Performance and Windows integration

- Create System Information on first request and load search ranking data only for a ranked search or a ranking update. Temperature History and empty searches leave these components unloaded.

- Trim persistent icon bitmaps after the last menu closes, prioritising recently painted icons. Normal thresholds are 1,024 icons or 8 MiB of estimated pixels, reduced to 512 or 4 MiB when Windows reports at least 85% physical memory load. Evict to 75% of the thresholds on overflow. Skip busy caches and retain shortcut metadata, default icons and the existing temporary-icon lifecycle.
- Remove the unused clean.cmd wrapper, retired Classic IE projects and policy inputs, orphaned English IE help page and unbuilt Windows 7 Classic Copy handler files. Keep translated help still referenced by help projects and legacy uninstall support. Update the standalone policy script to use the current build output paths.

- Pace menu fade and slide animations using a per-animation timer and skip unchanged slide positions. Preserve the configured duration and final frame. Avoid copying the entire menu background on partial left-to-right repaints and use the buffered paint pixels directly for simulated glass.
- Long, ordered scrolling submenus locate visible rows with binary searches. Retain the original scan for unordered layouts and paint fixed controls separately. Limit search wheel invalidation to the content area. Installed regression checks compare clipped ranges with a full scan of 4,096 rows. Interactive smoothness and latency remain to be measured.

- Start native search workers on the first non-empty search. Reuse idle workers, allowing up to four concurrent workers for overlapping requests. Clearing a query cancels pending work without signalling a worker. Prioritise shutdown and release both search events after joining all workers.
- Close detached thread handles for menu commands, shortcut creation, power actions, fades and DLL exit. Release launch arguments on failure, retain ownership of rejected window regions and dispose of replaced icon bitmaps at shutdown.
- Enable global data optimisation (/Gw) and explicit non-incremental link-time code generation on non-debug StartMenu.exe and StartMenuDLL.dll builds. Record binary sizes in CI. Added installed worker-lifetime and GDI cleanup checks. Real-world launch times, wake-ups, resource use and search responsiveness under contention remain unmeasured.

- Double-clicking either CPU or GPU tray icon now opens Temperature History. System Information remains available from the right-click menu.

- Adaptive Windows 11 taskbar tint rendering: check at 120 ms during menu/hover/activity, 250 ms after 1.5 seconds of quiet, and 500 ms after five seconds of quiet. Foreground changes, taskbar notifications, menu transitions and the existing thread-local mouse hook wake the scheduler; a bounded timer and periodic maximised-window scan remain as fallbacks.
- Reuse matching uploaded taskbar tint pixels instead of allocating and uploading an identical bitmap. Track dimensions, colour, strength and image generation; preserve opacity ownership checks, high-contrast handling and child-layer recovery. No persistent extra taskbar-sized DIB. Add an installed deterministic cadence/identity/priority regression; visual and measured resource regressions require interactive Windows testing.

- Optimise native DLL dependencies: resolve WinINet only during a download, Windows multimedia on the first menu sound (retained for safe asynchronous playback), and Remote Desktop session APIs only when disconnecting. Resolve from the Windows system directory only; optional API failures do not prevent the Start menu from loading. Keep graphics, shell and other core APIs linked normally.
- Verify the x86, x64 and ARM64 Start menu binaries have no direct WinINet, WinMM or WTSAPI32 imports, and exercise optional API resolution and URL parsing offline in the installed executable. Other Windows components may independently load those DLLs; resource savings and first-use latency have not yet been measured.

- In delayed-icon mode, ordinary folder menus request icons only when a row enters the paint clip; off-screen entries do not compete with visible ones. Synchronous icon loading remains available, and shortcut metadata discovery is unchanged. Full background icon pre-caching is now opt-in by default (existing explicit settings are respected).
- Native icon loading allocates per-thread WIC factories and scratch image lists only when used. The existing disk cache retains shortcut metadata but eagerly restores no more than 1,024 bitmaps or 8 MiB of pixel data; remaining icons are loaded on demand. Read bitmap data directly into the DIB and reject malformed/oversized payloads. This is a startup budget, not a hard lifetime cap.
- Icon refresh requests coalesce per item, promote visible requests ahead of preloading, signal only when work transitions from empty, and skip already resolved flags. Directory changes are coalesced within a bounded one-second event wait that exits promptly on shutdown.
- Temperature tray refreshes promptly on sensor and registry notifications; parent exit and elevation handoff use registered notifications, with a five-second fallback heartbeat for missed notifications and display changes.
- Added native DIB/budget/queue and real registry notification regression checks. Interactive icon appearance, cold/warm launch and idle resource measurements remain to be tested on real Windows systems.

- Adaptive temperature polling (enabled by default, optional in settings and tray Monitor Options): retain the configured normal interval whenever readings change, are missing, approach the warning threshold or history is visible; gradually extend cool, stable polling to twice and then three times that interval, capped at ten seconds without shortening longer configured intervals. Changes are detected at the next scheduled sample.
- Temperature history stores the actual scheduled interval, handles cadence changes when drawing gaps, and estimates average temperatures using interval-weighted readings. The graph remains inactive while closed.
- Native Start menu search tokenises each query once per result pass, avoids matching settings twice, and indexes exact names for broad result sets rather than scanning all previously accepted program matches. Existing locale-sensitive matching, ranking and application identity checks remain in place.
- Add automated adaptive-cadence, variable-interval history and native search matching regression checks; real-device power/CPU and search latency measurements remain to be performed.

- Windows 11 Explorer recovery: require a matching, fully attached taskbar HWND/process/thread acknowledgement, ignore stale acknowledgements, and defer explicit menu requests during a shell outage. Reattach a recreated primary taskbar on the existing Explorer GUI thread without duplicating managers or process hooks.
- Handle delayed secondary taskbars with bounded rescans following display/work-area/taskbar-creation notifications. Discard destroyed tray button handles, close menus anchored to removed taskbars, and fall back to live window geometry if appbar metadata is unavailable.
- Add an isolated installed-program regression check for taskbar identity and late acknowledgements. Actual Explorer restart, same-process taskbar recreation, and mixed-DPI hot-plug require interactive Windows testing; this check does not restart Explorer.

- Replace the temperature tray menu's checkbox-style Monitor Options and Enable/Disable commands with DPI-scaled slider and green/red power icons. Actual CPU/GPU checkboxes and Windows high-contrast handling are unchanged.

- Temperature tray settings now use registry change notifications, with an automatic polling fallback; unchanged readings avoid formatting new icon and tooltip strings.
- Temperature history starts with a small buffer and grows on demand to the existing one-hour limit; resetting history releases the unused allocation.
- Dynamic taskbar tint skips repeated monitor geometry checks when the cursor, menu and taskbar positions remain unchanged; foreground and periodic maximised-window scans remain active.
- Start menu opening reuses session-stable clipboard format IDs, a per-open Start Menu folder path and a 15-second advisory Windows Update indicator. Actual shutdown actions, policy checks and shortcut discovery are unchanged.
- Automated regression checks cover settings notifications and history buffer reset. Matched interactive Windows benchmarks remain necessary before claiming numerical improvements.

## v0.0.12 beta — Customisation, monitoring and responsiveness (18 December 2026)

Changes since v0.0.11, including the user-confirmed Start menu transparency improvement from build #391 and temperature history fix from build #434.

### Highlights

- Both Temperature History and System Information display the branded LegionShell taskbar and title-bar icon. Native icon checks passed in build #438.

- **Live CPU and GPU temperature history** — open a dedicated graph from either sensor tray icon using the right-click menu or middle-click. Select 5, 15, 30 or 60 minutes, see current/minimum/maximum/average temperatures, copy readings and reset history. Graph colours follow the sensor configuration. Fixed native-window visibility and elevated-helper startup so the graph can reopen reliably.
- **Optional Everything file search** — integrate the running Everything app for fast file and folder name searches. The integration is disabled by default and falls back to Windows Search if Everything is unavailable.
- **Dynamic Windows 11 taskbar transparency** — independent desktop, maximised-window, hover and Start-menu profiles for each monitor, with adjustable opacity and tint. Static taskbar opacity, tint and image controls remain available.
- **Configurable Start menu transparency** — 50–100% opacity across the Start menu, submenus and user picture, with high-contrast fallback.
- **Refreshed LegionShell appearance** — modern dark Settings and System Information layouts, a themed Start-button context menu, configurable accent colours, updated Aero and Classic Start buttons, and revised English Help.

### Startup, performance and reliability

- Non-blocking Explorer attachment, shorter sign-in retries and improved recovery after Explorer restarts.
- Fewer redundant shortcut scans, icon-cache lookups, repaints, registry reads and taskbar geometry queries. New shortcuts can still be discovered.
- Reduced avoidable search allocations, oversized temporary buffer retention and idle sensor work.
- Continued Windows 11 taskbar, mixed-DPI and multi-monitor improvements, with high-contrast fallbacks.

### Installation and validation

- Windows x64 installer; Windows 11 is the primary target and Windows 10 is the minimum supported OS.
- User-confirmed temperature history fix in development build #434 on a multi-monitor Windows 11 desktop. The merged master build #435 passed automated Windows compilation, graph-window recovery, installer and upgrade checks. This release is rebuilt and published only after CI succeeds.
- Performance changes reduce unnecessary work in the source code; no numerical speedup or memory reduction is claimed without matched benchmarks. Broader hardware and live desktop compatibility still require testing.
- Existing settings are retained during supported upgrades. The installer is not Authenticode-signed; SHA256SUMS.txt is supplied to verify the download.

LegionShell is an independent fork of Classic Shell and Open-Shell, with original attribution and licensing preserved.

## v0.0.11 beta hotfix — 15 December 2026

- Recognise branded LegionShell release installers in the update checker, including opted-in prereleases.
- Retry System Information activation briefly after an explicit opening request to address foreground focus races.
- Remove redundant graphics processor rows; retain each adapter and driver version.
- Copy tab copies only the selected pane; add an automated selected-tab formatting regression check.
- Development build #373 passed CI. Real-desktop foreground behaviour remains subject to testing.

## v0.0.10 beta — Windows 11-first cleanup and installation migration (15 December 2026)

- Require Windows 10 or newer; Windows 11 is the primary target. Correct MSI version detection using the Windows build registry property.
- Default to `C:\Program Files\LegionShell`; migrate standard Open-Shell installations while retaining custom paths, settings and upgrade identifiers.
- Retarget eligible existing elevated sensor startup tasks on x64. Remove empty old directories; preserve unexpected remnants in an isolated sibling backup rather than recursively deleting user files.
- Default to Immersive with high-contrast fallback; retain selectable classic layouts and existing explicit preferences.
- Remove Windows 7 copy hooks from compilation, Windows 8 hot-corner and boot-to-desktop paths, and obsolete pre-Windows 10 taskbar composition branches. Some historical source and compatibility paths remain.
- Build #366 passed compilation, packaging and v0.0.9 upgrade checks including old-directory removal and scheduled-task retargeting. Real desktop, locked-file and custom-remnant scenarios remain to be validated.


## v0.0.9 beta — Classic IE removal and System Information (14 December 2026)

- Restore the direct System Information launch path for the first click on Windows 11 and add a regression check for that path.

- Remove the obsolete Internet Explorer toolbar/BHO feature from the installer feature list, including all x86, x64 and ARM64 ClassicIE binaries, IE Settings shortcuts, and IE-specific detection.
- Stop building ClassicIE and ClassicIEDLL as part of OpenShell.sln. Remove their installer staging, translation-extraction input, ADMX generation and symbol archival steps.
- Preserve Start Menu, Classic Explorer, update checker, temperature monitor, and System Information.
- Add Windows CI checks to reject Classic IE feature, binary and shortcut references in every generated MSI and to verify the installer staging folders contain no ClassicIE binaries.
- **Upgrade behaviour:** Windows Installer's major-upgrade mechanism should remove old MSI-managed IE components. Confirm on an existing v0.0.8 installation as well as clean Windows 11 installation; do not manually delete unrelated Internet Explorer settings or user files.
- Previous ClassicIE source and historical localized documentation may remain in version control for project history; they are not part of released builds.


## v0.0.8 — Windows DLL safety and Loaris compatibility hotfix (14 December 2026)

This follow-up hotfix packages the DLL safety improvements already introduced in v0.0.7, with clearer release information following a successful user retest using **Loaris Trojan Remover**. The user reported that the updated LegionShell files **were no longer flagged** in their Loaris scan. This is one user-reported test result, **not** a guarantee against detections by other scanners or future database versions.

### Security and reliability improvements

- **Safer DLL initialization:** StartMenuDLL.dll no longer creates an initialization worker thread from DllMain under the Windows loader lock; InitOnceExecuteOnce coordinates lazy initialization.
- **Safer module loading:** The Explorer integration path now uses address-based GetModuleHandleEx to retain the currently loaded module rather than LoadLibrary by DLL filename.
- **Preserved functionality:** Windows 11 Start menu, Explorer integration, taskbar and multi-monitor support are maintained. Hooks necessary for these features remain.
- **Prior hotfix retained:** v0.0.6 avoids unnecessary Explorer shutdown during upgrades and uses traditional Files in Use and reboot handling.

### Antivirus clarification

Previous **Loaris heuristic detections** on StartMenu.exe and StartMenuDLL.dll were reported absent by the maintainer after installing the new build. We describe this as improved Loaris compatibility, not proof the application is malware-free or confirmation that one specific code change caused Loaris to change its result. No obfuscation, scanner bypass or antivirus exclusions were introduced.

### Packaging and verification

Released from master after successful Windows CI, providing a Windows x64 installer and SHA256SUMS.txt. Standard CI builds are not Authenticode-signed.

**Release scope:** No new Explorer-hook architecture changes relative to v0.0.7. This is a follow-up packaging and documentation hotfix highlighting the validated Loaris retest and previous safety improvements.

LegionShell remains an independent fork of Classic Shell and Open-Shell with original credits and licences preserved.

## v0.0.7 beta — Explorer DLL startup and lifetime (14 December 2026)

- Start the Start menu worker outside the Windows DLL loader lock.
- Retain the loaded Start menu module by address so Windows keeps the correct DLL in memory. The following beta documented the antivirus retest.

## v0.0.6 beta — Explorer recovery and tray identities (13 December 2026)

### Explorer upgrades and stale rollback icons

- Setup records whether Explorer was running and avoids shutting it down in advance. If the desktop shell disappears during setup, the installer attempts to restore it after success, cancellation or failure. After a successful upgrade, it also restarts LegionShell.
- Earlier test builds offered a Restart Manager preflight prompt. The [shipped setup code](https://github.com/legion2000SR/Open-Shell-Menu/blob/v0.0.6/Src/Setup/Setup.cpp) left that prompt disabled.
- At normal sensor tray startup, inspect only the current user's Windows 11 `NotifyIconSettings` entries with obsolete `.rbf` executables and LegionShell-owned paths or known CPU/GPU tooltips. Create a complete JSON backup before deleting matched entries. Preserve current `NativeSensorHost.exe` records, unrelated apps' taskbar preferences and pinned icons. Windows may require sign-out/in to refresh cached Taskbar Settings.
- Add CI checks for both the purely deterministic stale-icon matching rules (no actual registry deletion during CI) and the bootstrapper's ability to create/end a Restart Manager session safely (no Explorer shutdown during CI).
- **Desktop testing limitation** — hosted Windows CI does not simulate a live Explorer shell with injected Classic Explorer DLLs or stale taskbar history.

### Stable CPU Temp and GPU Temp labels in Windows 11

- Fix the names used when LegionShell first registers its two notification-area icons: Windows 11's **Personalization → Taskbar → Other system tray icons** can now record the independent, stable **CPU Temp** and **GPU Temp** labels, instead of initial changing temperature strings. Detailed hover tooltips still show temperature and hardware sensor when enabled, prefixed by the short name.
- Add explicit **LegionShell** product and file-description metadata to the bundled `NativeSensorHost.exe` as a fallback identity for Windows.
- Request graceful shutdown of the existing, potentially **administrator-elevated** sensor helper during MSI upgrades before its executable is replaced. This avoids Windows Installer temporarily renaming a still-running EXE to a random `.rbf` rollback filename, which could otherwise become a cached taskbar Settings label. Do not forcibly kill processes, reset the sensor driver or modify Windows tray preferences.
- Extend Windows CI to check both initial icon identities, N/A tooltips, installer-session shutdown signalling and the executable product name. Existing tray-icon recovery and first-click System Information tests remain enabled.
- Windows may retain **historical** `.rbf` entries in its per-user notification history; a newly registered icon cannot automatically rename old records. The application does not delete the user's cached taskbar icon placements.
- Improve installer reliability for the **Files in Use — Windows Explorer** prompt: explicitly quote the Start-menu executable path and wait for the **original running** Start-menu process to exit, rather than merely waiting for the one-off `-exit` command. Allow the Explorer hook's delayed cleanup thread to unload before MSI's InstallValidate detects locked files.
- Keep the installer’s in-use file checks and avoid forcibly terminating Explorer.
- Add CI verification that `CloseStartMenu` is scheduled before `InstallValidate` and that the MSI retains its Restart Manager Files in Use dialog. Existing installed MSI smoke checks also remain enabled.
- Verify tray identities on an actual Windows 11 desktop because notification history can persist across upgrades.

## v0.0.5 — LegionShell rebrand and Windows 11 improvements (published 13 December 2026)

**Published prerelease:** [LegionShell v0.0.5](https://github.com/legion2000SR/Open-Shell-Menu/tree/v0.0.5), **13 December 2026**, with `LegionShell-v0.0.5-Windows-x64.exe` and `SHA256SUMS.txt`. [Windows CI build #302](https://github.com/legion2000SR/Open-Shell-Menu/actions/runs/49146801150) and its release job completed successfully. The released installer was built from the validated rebrand on `master`; the prerelease is not SignPath-signed.

This published prerelease combines the approved LegionShell name, new logo and installer artwork with earlier merged development builds from 12 December 2026. **Release tag v0.0.5 is separate from the monotonically increasing MSI build number** used to upgrade development installers. A successful automated Windows build does not establish complete Windows 11 hardware compatibility.

### LegionShell identity and heritage-preserving rebrand (13 December 2026)

- Adopt **LegionShell** as the name of the independent continuation of Classic Shell and Open-Shell, crediting Ivo Beltchev, the Open-Shell maintainers and existing contributors in the README and original licence agreements.
- Replace the original clamshell in the compiled installer, Start menu, settings DLL, updater and Programs and Features entry with the approved red, silver and black LegionShell shield. The English installer licence illustration now uses the new artwork without removing the original Classic Shell and Open-Shell credits.
- Rework **all three WiX installer bitmap backgrounds** (banner, welcome/feature panels) in coordinated charcoal, silver and crimson, removing the remaining original clamshell images while retaining original resource sizes and readable light content panels. The application ICO includes 16, 24, 32, 48, 64, 128 and 256-pixel versions.
- Rename English-facing installer, update dialog, Start-menu shortcuts, settings and CPU/GPU notification labels to LegionShell. The Start button's update checker continues using published releases from `legion2000SR/Open-Shell-Menu`, not upstream or Windows Update.
- **Preserve upgrade compatibility:** the original WiX UpgradeCodes/component IDs, executable and extension filenames, install directory `Program Files\\Open-Shell`, registry/settings paths, APPIDs, sensor IPC and Windows shell class identifiers remain unchanged.
- Keep Classic Explorer and Classic IE feature names as recognisable historical components, maintain the upstream licence, and do not rewrite copyright notices. CI validates the new MSI product name, credits, file icon and Start-menu shortcuts.
- The first branded **v0.0.5 prerelease** has been explicitly requested. A new Windows installer is required; existing-installation upgrade behaviour should still be checked on Windows 11.

### Included CPU/GPU tray monitoring and optional PawnIO access (introduced in the L2K preview, retained in LegionShell v0.0.5)

- Retain the bundled `NativeSensorHost.exe` and LibreHardwareMonitorLib 0.9.6. Separate Windows notification-area icons show live CPU and GPU temperatures (°C), or `--` when a sensor reading is unavailable. Monitoring is independent of Explorer's UI thread.
- Configure individual CPU/GPU visibility and number colours (default CPU blue `#3B82F6`, GPU neon green `#39FF14`), the polling interval (1–30 seconds) and warning-temperature colour/threshold through LegionShell Settings. Disabling monitoring removes both icons and stops polling.
- Include the official **PawnIO 2.2.0** setup in the installer as an **optional**, dormant CPU-sensor-access component, not a separately required monitoring app. After three successful polls with CPU temperature still unavailable, the helper can offer setup **once**, and only installs the driver with explicit user consent and Windows UAC. Declining does not interfere with GPU monitoring; manual retry is available in the tray icon menu.
- Optional `Run temperature monitor as administrator...` elevates only the sensor helper for a session; a separately consented per-user scheduled task can elevate the helper at sign-in without elevating `StartMenu.exe` or Explorer. An administrator account is required for the persistent task.
- Preserve CPU/GPU tray recovery menu commands and local diagnostics. **Hardware support varies:** neither the driver nor CI guarantees a real CPU temperature on every machine; a missing reading stays `--` rather than using invented data.

### Windows 11 Explorer restart and hook recovery (12 December 2026)

- Retry attaching the Open-Shell Start-menu hook after a transient Explorer startup failure instead of exiting or waiting indefinitely for another `TaskbarCreated` broadcast.
- On Windows 11, limit the initial blocking wait for Explorer to approximately five seconds (rather than one minute); after that, keep retrying from the message loop so startup remains responsive.
- Rehook after Explorer recreates the taskbar; stop unhooking on every retry and lower retry frequency from 100 ms to a controlled 500–1000 ms interval.
- Check every three seconds on Windows 11 that the hook targets a live taskbar owned by the current desktop Explorer process. Recover when that association is lost, including if the taskbar notification was missed.
- Respect the DLL's `WM_CLEAR` **successful-injection acknowledgement**: release the temporary hook without misidentifying the running Explorer integration as failed. Retry unacknowledged injections only after a bounded delay, and stop monitoring on normal shutdown.
- Windows Server CI checks compilation, but a physical Windows 11 test remains required for Explorer restart, taskbar auto-hide, multiple monitors, and mixed-DPI displays. The first branded public release is gated on CI; real-world Explorer restart testing is still recommended.

### System Information first-click foreground and elevated-tray fix (12 December 2026)

- Defer the CPU/GPU tray menu's Show command by a short one-shot UI timer, allowing Windows 11 to finish closing the popup before the first activation. A first-click focus boost temporarily raises the viewer into view without leaving it always on top.
- Pass foreground activation permission from the user-invoked Start-button context menu to the tray helper when opening System Information, rather than requiring a second click to bring it forward.
- Fix the Start-button-to-elevated-tray event's access permissions: create a per-user, per-session medium-integrity event (no low-integrity writes), so an unelevated Explorer can signal an already-running elevated temperature-monitor helper without restarting it or accessing sensor privileges.
- Run a single-click regression for each real tray action and a native OpenEvent/SetEvent signal of the prewarmed window. The test fails if the first click never makes the form visible.

### Instant, compact System Information (12 December 2026)

- Preconstruct the lightweight System Information viewer when the CPU/GPU tray starts. Baseline Windows information is ready immediately; no expensive WMI processes run until the user opens the window.
- Defer tray-menu first-click activation until the context menu has dismissed. The native Start-button **System Information...** command signals the already-running helper to show its prewarmed viewer without starting a second managed process, retaining a standalone fallback when no tray helper is accessible.
- Replace the fixed 850×570 window and 215/570-pixel columns with a compact starting window, content-aware columns and bounded auto-sizing per tab. Long paths and hardware names retain full tooltips; manual resizing remains respected.
- Extend the actual tray-menu click regression to check a hidden, ready viewer, deferred first-click activation, a compact first-show window, and signalling from the native Start-button path.

### Show all graphics adapters in System Information Overview (12 December 2026)

- Show every graphics adapter returned by Windows `Win32_VideoController` in the **Overview** tab, rather than taking only the first. Preserve numbered labels for multiple devices (including identical GPU models) and keep their detailed driver information in the **Graphics** tab.
- Reuse the existing isolated WMI graphics query; no extra sensor polling, background processes, or display-driver access is added.
- Add a deterministic Windows CI check with integrated and multiple discrete adapter examples to prevent the Overview from silently hiding additional GPUs.

### CPU/GPU tray icon recovery after Windows 11 upgrades (12 December 2026)

- Add **Restore missing CPU icon** to the surviving GPU tray's context menu: re-enable the CPU display preference and re-register both icons on demand, even if the CPU setting was disabled.
- Add **Refresh temperature tray icons** to either notification icon's context menu. Re-register CPU and GPU icons after Explorer restarts or upgrades without resetting sensors, changing user preferences or requiring administrator elevation.
- Preserve both icons when CPU or GPU sensor readings are unavailable, displaying `--` instead of hiding a device.
- Add a regression check that constructs real CPU/GPU notification icons on an STA Windows thread with no hardware access, and invokes the real refresh command.
- Record selected visibility settings and the re-registration result in the existing local diagnostic log. Windows 11 can independently place icons in the hidden overflow; users must pin them through Taskbar settings.

### L2K GitHub release update checker (12 December 2026)

- Redirect the in-app update checker and update-dialog web link from upstream Open-Shell to `legion2000SR/Open-Shell-Menu` GitHub Releases.
- Select the most recently **published** eligible `vX.Y.Z` release by GitHub UTC `published_at` (with version as tie-breaker), then compare versions to avoid downgrade offers. This is independent of release-feed ordering. Ignore draft releases and artifacts that are not published release installers; verify downloads come from the fork's GitHub release URLs.
- Rename the existing `Nightly` UI checkbox to **Include pre-release versions** (keep the existing preference value for upgrades). Stable-only checks do not offer preview releases; opting in includes them.
- Embed the most recent Git release tag separately from the monotonically increasing Windows MSI build number, so development snapshots do not hide future published releases.
- Preserve user choice over automatic weekly checks; downloading an offered release does not silently install it. Normal development builds do not publish GitHub Releases. The separate v0.0.5 publication was explicitly requested.

### Unique installer builds and stale sensor-helper diagnostics (12 December 2026)

- Fixed test installers repeatedly reporting the same numeric MSI ProductVersion (`0.0.5`) despite different PR suffixes. Windows Installer only compares three numeric version components when deciding upgrades.
- Assign every Windows CI build a **unique, monotonic numeric MSI patch** derived from the workflow run sequence, permitting new development builds to upgrade previous test installs without creating a GitHub Release.
- Verify that the MSI ProductVersion matches the workflow version, and that the **installed** `NativeSensorHost.exe` SHA-256 matches the exact helper staged into that installer.
- Show the sensor helper's **real build identity and executing file path** in System Information, to identify a leftover old process or installed EXE. Embed the CI version in the bundled managed executable.
- Existing automatic release publishing remains disabled. Regular CI builds alone do not publish a GitHub Release.


### Prevent System Information WMI loading hangs (12 December 2026)

- Fixed the hardware viewer waiting indefinitely for a single blocked Windows Management Instrumentation query before showing any details.
- Display Windows/CPU baseline information immediately and incrementally populate each hardware tab as its queries finish.
- Isolate each WMI query in a separate, bounded-lifetime subprocess, run at most three simultaneously, and terminate a nonresponsive worker after four seconds. Show explicit **Timed out** or **Unavailable** values without hanging the UI.
- Ensure Refresh and closing the form can cancel pending queries while the CPU/GPU temperature monitor continues unaffected.
- Add deterministic GitHub Actions tests simulating a 25-second blocked WMI provider. Verify both staged and installed executables finish the probe within the four-second deadline.
- Initially tested in development artifacts; formal release publication requires an explicit request and successful validation.


### Hardware viewer visible launcher and UI-thread fix (12 December 2026)

- Studied TrayTemps' WinForms approach: added **Show Window** as the first CPU/GPU tray-menu option and made **double-clicking either temperature icon** open the local hardware viewer. The existing System Information entry remains available.
- Updated the hardware window to restore before bringing forward and activating, with a normal taskbar entry, and expanded the click test to require both tray commands to open a visible window.

- **Fixed Windows Forms threading:** the actual CPU/GPU tray notification menus run on an STA message-pump thread, needed for reliable desktop UI and clipboard handling.
- **New searchable Windows shortcut:** `System Information (L2K)` (renamed to `System Information (LegionShell)` in v0.0.5) under the Open-Shell Start-menu program group (x64 install), accessible even when the tray context menu is hidden or an old helper remains active.
- **Stronger CI regression check:** clicks the real `System Information...` tray-menu item and verifies a visible hardware viewer opens; earlier CI only checked the presence of menu text.
- **Installer validation:** verifies the x64 MSI actually includes the new Windows Start shortcut with `--system-info` arguments.
- **Documentation:** distinguishes our two notification icons from other monitoring apps and explains the standalone hardware-viewer route.


## v0.0.4 — System Information accessibility fix (published 12 December 2026)

**Published prerelease:** [v0.0.4](https://github.com/legion2000SR/Open-Shell-Menu/tree/v0.0.4) · Windows x64 installer and SHA-256 checksums. The following entries match the published release notes; subsequent fixes listed under v0.0.5 were not present in this binary.

### System Information accessibility and installer validation

- Added **System Information...** to the Open-Shell Start-button context menu, as a fallback when the CPU/GPU tray icons are hidden, disabled, or still running an outdated helper.
- Added a standalone `NativeSensorHost.exe --system-info` entry point to open the hardware overview independently of temperature monitoring.
- Added a **packaged-helper CI check** verifying that both actual `NotifyIcon` context menus contain the System Information action. Builds now fail if it disappears from the sensor helper.
- Improved diagnostics to log the active helper path and presence of the menu action, aiding detection of stale installations. Existing hardware inventory remains read-only and on-demand.
- Source and CI changes require a new, higher-versioned installer for reliable upgrades from earlier test builds; historic v0.0.2/v0.0.3 installers are not retroactively modified.


## v0.0.3 — Maintenance reissue (12 December 2026)

- **No new application features** since v0.0.2; versioned rebuild and release documentation update.
- Continues the v0.0.2 Start-button quick tools, System Information view, user-temp MSI extraction fix, and L2K/legion2000SR attribution in the installer licence screen.
- Desktop UI and upgrade testing remained necessary after the Windows build passed.


## v0.0.2 — L2K hardware viewer, quick tools and setup fixes (11 December 2026)

- Introduce the System Information window from the temperature tray and add a Windows build after every merge to master. Later previews fixed launch and inventory collection problems.

### L2K installer licence attribution

- Added **Open-Shell L2K Fork** identification, the official fork repository URL (`https://github.com/legion2000SR/Open-Shell-Menu`) and a concise list of fork-only improvements to the **English installer licence-agreement page**.
- Preserved the existing Classic Shell and Open-Shell credits, licence provisions and source-asset notices; the L2K section is clearly marked as informational attribution rather than a new licence restriction.
- Mirrored the attribution on the English HTML licence page and added a Windows CI check of the compiled MSI licence dialog.


### Installer extraction repair

- Fixed the bootstrapper attempting to write its unpacked MSI to the shared `C:\\ProgramData` folder, which may be unwritable for ordinary Windows users.
- Extracts to a uniquely reserved `.msi` path in the invoking user's temporary directory and deletes it after installation.
- Checks for failed or partial MSI writes and cleans up incomplete files.
- Adds a non-installing Windows CI smoke test of the **normal** extraction path, in addition to the existing explicit `extract64` payload test.
- The already-published v0.0.1 EXE is not changed by this source fix; use a successfully validated newer build.


### Start-button quick tools

- Added **Run...** and **Task Manager** to the Open-Shell Start-button context menu.
- Added normal and administrator **Command Prompt** and **Windows PowerShell** launchers. Administrator variants request elevation through Windows UAC; Explorer and Open-Shell are not elevated.
- Kept the existing context-menu commands and the native Win+X alternative.
- Windows CI compilation and practical UI tests are required before claiming release availability.

## v0.0.1 — first L2K preview (11 December 2026)

Includes merged Windows 11 taskbar and Explorer safeguards, x64 CPU/GPU temperature monitoring, the PR #19 search-list sorting optimisation, and repeatable interactive Windows latency/memory measurement tooling. Windows build and installer packaging passed. No measured end-to-end Windows 11 speed or memory advantage over upstream is claimed. See [release notes](RELEASE_NOTES.md) for the upstream comparison and known verification limits.


This changelog covers changes developed in the `legion2000SR/Open-Shell-Menu`
fork from **3 December 2026** onwards. It records the **resulting functionality**
rather than treating every experimental commit as a shipped feature. Entries
distinguish work merged into `master` from experiments that were
reverted or remain unverified on Windows hardware. Upstream Open-Shell history predating these changes is not
duplicated here.

## Early development — native CPU/GPU temperature monitoring (8–11 December 2026)

**Status:** merged into `master` on **11 December 2026** via
[PR #18](https://github.com/legion2000SR/Open-Shell-Menu/pull/18)
(merge commit [`4661524524a8`](https://github.com/legion2000SR/Open-Shell-Menu/commit/4661524524a8f143573bfcefa89aed7ba7312fbb)).
Windows build and installer checks passed. Real-machine behaviour,
especially unattended elevated startup, still requires verification. The
last validated draft installer before merge was
`OpenShellSetup_4_9_218-pr-23ced91.exe`; no public release is claimed.

### Temperature monitoring and Windows 11 integration

- Added an integrated x64 CPU/GPU temperature monitor using a bundled,
  out-of-process `NativeSensorHost.exe` and `LibreHardwareMonitorLib 0.9.6`.
  The ordinary monitor does not require an additional desktop application,
  HWiNFO installation or .NET injection into Explorer.
- Added a **Temperature Monitor** page inside Open-Shell Settings with
  enable/disable, individual CPU/GPU visibility, refresh interval (1–30
  seconds), high-temperature threshold, warning colour and tooltip options.
- Replaced experimental taskbar-adjacent floating/overlay displays and native
  Explorer taskbar-child rendering as the normal UI with **two real Windows
  notification-area icons**. The old display implementations remain for
  manual diagnostics, but are not launched during normal operation.
- Added compact, bold, outlined temperature numerals on fully transparent
  icon backgrounds, with DPI-aware rendering and no coloured square tiles.
  Missing readings display `--` instead of removing the icons.
- Added independently configurable **CPU number colour** and **GPU number
  colour** in Open-Shell Settings (not the tray context menu). Defaults are
  vivid blue `#3B82F6` for CPU and neon green `#39FF14` for GPU; the
  warning colour takes precedence above the configured threshold.
- Fixed the Settings tree's colour-preview swatches by assigning independent
  image-list palette slots to CPU, GPU and warning colours. Previously all
  three preview squares could display the last edited (often red) colour
  even though the tray icons used the selected values correctly.
- Added hover tooltips with the hardware sensor name and temperature in
  degrees Celsius, plus icon double-click/right-click options.
- Added a **Show CPU/GPU temperatures** toggle to the Open-Shell Start-button
  context menu, synchronized with the saved temperature-monitor enable
  setting. Disabling removes both tray icons and stops sensor polling.
- Fixed **Open Open-Shell Settings** from the tray menu when the sensor helper
  is elevated. It now sends the existing settings command to Open-Shell's
  normal-privilege Start menu process instead of showing an administrator
  warning or starting an elevated Start menu.

### CPU sensor access, privileges and security

- Added CPU package/die and nested-core sensor discovery, diagnostics for
  missing temperature sources, and safeguards against substituting arbitrary
  motherboard/ACPI temperature readings for actual CPU temperatures.
- Isolated CPU sensor failures from working GPU readings so CPU `N/A` does
  not repeatedly reset the LibreHardwareMonitor backend or interrupt GPU
  monitoring.
- Bundled the **official PawnIO 2.2.0 driver installer** as an optional,
  dormant payload within the Open-Shell x64 installer. The driver is **not
  installed automatically**. Its integrity is checked against a pinned
  SHA-256 and Authenticode signature during packaging; installation requires
  explicit consent and Windows UAC approval.
- Added a one-time PawnIO installation offer after repeated successful sensor
  polls return no CPU temperature, with a manual retry command in the
  notification-area menu and persisted decline preference. A failed hardware
  backend does not itself trigger driver installation.
- Added **Run temperature monitor as administrator...** for one-session CPU
  sensor access. Only the isolated sensor helper is elevated; Explorer and
  the Start menu are not elevated.
- Added opt-in **Run temperature monitor as administrator at sign-in** in the
  Temperature Monitor settings page. After confirmation and initial UAC
  approval it registers a per-user, highest-privilege, interactive Windows
  Task Scheduler logon task using the built-in COM API (no stored password,
  second monitoring application, external script or service).
- Added scheduled elevated-helper takeover signalling to release an existing
  normal-privilege tray instance and reduce duplicate tray icons at logon.
  The task can be removed by disabling the setting, with the required Windows
  approval. Automatic startup is designed for administrator accounts with
  Open-Shell installed in a protected Program Files directory.
- Protected the privileged helper from launching Open-Shell Settings as an
  elevated child process. PawnIO device permissions are not globally relaxed
  for non-administrator processes.

### Reliability and diagnostics

- Reworked tray startup and single-instance handling so an installer upgrade
  can wait briefly for the previous sensor helper to exit instead of silently
  losing both tray icons.
- Handled notification-area icon rendering, Windows token inspection,
  driver-setup dialog and sensor-reader errors more defensively, with
  fallbacks that preserve the tray where possible.
- Kept hardware polling on a worker thread rather than blocking Start menu
  startup or Explorer. Closing or disabling monitoring releases the
  LibreHardwareMonitor hardware backend.
- Added local sensor startup, missing CPU/GPU sensor, permissions and setup
  diagnostics under
  `%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log` (no network telemetry).
- Improved recovery and registry synchronization when monitoring is toggled
  from Open-Shell Settings or the Start-button context menu.

### Build, packaging and test infrastructure

- Integrated the x64 sensor helper and the optional PawnIO installer payload
  into the **existing Open-Shell setup** rather than requiring a separate
  temperature-monitor installer.
- Added a dedicated experimental Windows temperature-monitor workflow and
  expanded the full Windows build workflow to run on development-branch
  pushes and draft pull requests.
- Added installer smoke checks for the final GUI bootstrapper/MSI payload,
  including `StartMenu.exe`, `StartMenuDLL.dll` and
  `NativeSensorHost.exe`, as well as driver-payload integrity checks.
- Fixed fragile MSI extraction/waiting logic, development-build installer
  versioning, WiX source paths, branch build triggers and workflow/PowerShell
  issues encountered during iteration.
- Updated `Tools/TemperatureMonitor/README.md` with architecture, usage,
  driver security boundaries, installation requirements and troubleshooting.

### Superseded experiments — not active in the normal monitor

- The early floating-window, taskbar overlay and native taskbar-child
  temperature displays were replaced by system-tray icons.
- The experimental HAWK sensor backend was rolled back after it caused
  missing CPU/GPU readings; the monitor returned to the proven bundled
  LibreHardwareMonitor backend.
- An external LibreHardwareMonitor WMI polling fallback was removed so
  ordinary operation is self-contained and cannot disrupt the GPU reader.
- An early colour picker in the icon's right-click menu was removed in
  favour of the built-in **Temperature Monitor** Settings controls.

**Remaining verification:** Passing CI confirms compilation and packaging,
not CPU sensor support on every system, one-time UAC behaviour, successful
Task Scheduler startup after reboot, or Windows 11 UI interaction on actual
hardware. The per-user elevated startup option must be disabled before
uninstalling Open-Shell if its scheduled task is to be removed.

## 4 December 2026 — Windows 11 follow-up (merged 11 December)

**Status:** merged into `master` with [PR #18](https://github.com/legion2000SR/Open-Shell-Menu/pull/18)
on 11 December 2026 (not part of the earlier 3 December merge).

### Fixed and improved

- Resynchronized Start-button bitmap and position after Windows display,
  scaling, DPI, settings and theme changes.
- Tightened Explorer integration so a missing `Progman` desktop window
  cannot accidentally trigger a global desktop hook.
- Guarded Explorer initialization against failed worker-thread creation.
- Made build failures more explicit for missing MSBuild tools, package
  restoration and required installer payloads.

### Removed

- Removed the experimental **LegionSkin** dark/charcoal/red theme, its
  project/assets, installer integration and CI artifacts after compatibility
  problems with the Classic single-column Start menu. The separate
  [LegionSkin PR #17](https://github.com/legion2000SR/Open-Shell-Menu/pull/17)
  was closed without merging. LegionSkin is **not a currently shipped
  feature**.

## 3 December 2026 — Windows 11 compatibility and hardening

**Status:** merged into `master` via
[PRs #10–#15](https://github.com/legion2000SR/Open-Shell-Menu/pulls?q=is%3Apr+is%3Amerged).

### Start menu, taskbar and multiple monitors

- Improved Start-button placement using each taskbar's actual monitor
  bounds and live dimensions, including mixed-DPI setups.
- Refreshed Start-button graphics and fonts on per-monitor DPI changes.
- Rescanned secondary taskbars after display topology changes and monitor
  hot-plug events; removed stale taskbar records and avoided duplicate
  secondary-taskbar hooks.
- Strengthened ownership checks before using Explorer/taskbar integration
  fallbacks, avoiding attachment to windows not owned by Explorer.

### Explorer and resource safety

- Verified Explorer process identity before hook setup and handled failed
  process inspection or desktop-name discovery without assuming success.
- Added defensive handling for failed Start-button bitmap loads and
  malformed animation metadata to reduce crashes and invalid resource use.
- Improved Windows 11 initialization safety around Start menu and taskbar
  integration.

### Build and validation

- Added `docs/windows11-validation.md` with Windows 11 regression cases,
  multi-monitor/mixed-DPI checks, Explorer-restart safety and performance
  measurements.
- Repaired Windows GitHub Actions YAML/PowerShell syntax, no-tag PR builds
  and feature-branch validation. The CI improvements were merged with the
  Windows 11 hardening work.
- Defined a validation baseline for Start menu responsiveness, Explorer
  stability, resource usage and installer behaviour; performance gains
  should not be claimed without corresponding measurements.

---

## Version index

The [development history](docs/DEVELOPMENT_HISTORY.md) lists all 505 commits and 55 merged pull requests from the start of the fork through v0.0.15. Counts include testing, documentation, packaging, experiments and reversions. The first three preview boundaries use merged work because those tags are unavailable. Each later boundary uses its Git tag.

For later betas, see the release-by-release changes: [v0.0.16](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.15...v0.0.16), [v0.0.17](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.16...v0.0.17) and [v0.0.18](https://github.com/legion2000SR/Open-Shell-Menu/compare/v0.0.17...v0.0.18) (including [PR #75](https://github.com/legion2000SR/Open-Shell-Menu/pull/75)). The detailed historical commit index below covers through v0.0.15.

| Version | Commits | Merged pull requests |
| --- | ---: | --- |
| [v0.0.15](docs/DEVELOPMENT_HISTORY.md#v0015) | 7 | [#68](https://github.com/legion2000SR/Open-Shell-Menu/pull/68), [#69](https://github.com/legion2000SR/Open-Shell-Menu/pull/69), [#70](https://github.com/legion2000SR/Open-Shell-Menu/pull/70) |
| [v0.0.14](docs/DEVELOPMENT_HISTORY.md#v0014) | 15 | [#66](https://github.com/legion2000SR/Open-Shell-Menu/pull/66), [#67](https://github.com/legion2000SR/Open-Shell-Menu/pull/67) |
| [v0.0.13](docs/DEVELOPMENT_HISTORY.md#v0013) | 26 | [#63](https://github.com/legion2000SR/Open-Shell-Menu/pull/63), [#64](https://github.com/legion2000SR/Open-Shell-Menu/pull/64), [#65](https://github.com/legion2000SR/Open-Shell-Menu/pull/65) |
| [v0.0.12](docs/DEVELOPMENT_HISTORY.md#v0012) | 67 | [#46](https://github.com/legion2000SR/Open-Shell-Menu/pull/46), [#49](https://github.com/legion2000SR/Open-Shell-Menu/pull/49), [#50](https://github.com/legion2000SR/Open-Shell-Menu/pull/50), [#51](https://github.com/legion2000SR/Open-Shell-Menu/pull/51), [#52](https://github.com/legion2000SR/Open-Shell-Menu/pull/52), [#53](https://github.com/legion2000SR/Open-Shell-Menu/pull/53), [#54](https://github.com/legion2000SR/Open-Shell-Menu/pull/54), [#55](https://github.com/legion2000SR/Open-Shell-Menu/pull/55), [#56](https://github.com/legion2000SR/Open-Shell-Menu/pull/56), [#57](https://github.com/legion2000SR/Open-Shell-Menu/pull/57), [#58](https://github.com/legion2000SR/Open-Shell-Menu/pull/58), [#59](https://github.com/legion2000SR/Open-Shell-Menu/pull/59), [#60](https://github.com/legion2000SR/Open-Shell-Menu/pull/60), [#61](https://github.com/legion2000SR/Open-Shell-Menu/pull/61), [#62](https://github.com/legion2000SR/Open-Shell-Menu/pull/62) |
| [v0.0.11](docs/DEVELOPMENT_HISTORY.md#v0011) | 8 | [#48](https://github.com/legion2000SR/Open-Shell-Menu/pull/48) |
| [v0.0.10](docs/DEVELOPMENT_HISTORY.md#v0010) | 26 | [#47](https://github.com/legion2000SR/Open-Shell-Menu/pull/47) |
| [v0.0.9](docs/DEVELOPMENT_HISTORY.md#v009) | 14 | [#44](https://github.com/legion2000SR/Open-Shell-Menu/pull/44) |
| [v0.0.8](docs/DEVELOPMENT_HISTORY.md#v008) | 3 | [#42](https://github.com/legion2000SR/Open-Shell-Menu/pull/42) |
| [v0.0.7](docs/DEVELOPMENT_HISTORY.md#v007) | 4 | [#41](https://github.com/legion2000SR/Open-Shell-Menu/pull/41) |
| [v0.0.6](docs/DEVELOPMENT_HISTORY.md#v006) | 49 | [#39](https://github.com/legion2000SR/Open-Shell-Menu/pull/39), [#40](https://github.com/legion2000SR/Open-Shell-Menu/pull/40) |
| [v0.0.5](docs/DEVELOPMENT_HISTORY.md#v005) | 34 | [#28](https://github.com/legion2000SR/Open-Shell-Menu/pull/28), [#29](https://github.com/legion2000SR/Open-Shell-Menu/pull/29), [#30](https://github.com/legion2000SR/Open-Shell-Menu/pull/30), [#31](https://github.com/legion2000SR/Open-Shell-Menu/pull/31), [#33](https://github.com/legion2000SR/Open-Shell-Menu/pull/33), [#36](https://github.com/legion2000SR/Open-Shell-Menu/pull/36), [#37](https://github.com/legion2000SR/Open-Shell-Menu/pull/37), [#38](https://github.com/legion2000SR/Open-Shell-Menu/pull/38) |
| [v0.0.4](docs/DEVELOPMENT_HISTORY.md#v004) | 8 | [#27](https://github.com/legion2000SR/Open-Shell-Menu/pull/27) |
| [v0.0.3](docs/DEVELOPMENT_HISTORY.md#v003) | 3 | [#26](https://github.com/legion2000SR/Open-Shell-Menu/pull/26) |
| [v0.0.2](docs/DEVELOPMENT_HISTORY.md#v002) | 27 | [#21](https://github.com/legion2000SR/Open-Shell-Menu/pull/21), [#22](https://github.com/legion2000SR/Open-Shell-Menu/pull/22), [#23](https://github.com/legion2000SR/Open-Shell-Menu/pull/23), [#24](https://github.com/legion2000SR/Open-Shell-Menu/pull/24), [#25](https://github.com/legion2000SR/Open-Shell-Menu/pull/25) |
| [v0.0.1](docs/DEVELOPMENT_HISTORY.md#v001) | 214 | [#5](https://github.com/legion2000SR/Open-Shell-Menu/pull/5), [#10](https://github.com/legion2000SR/Open-Shell-Menu/pull/10), [#11](https://github.com/legion2000SR/Open-Shell-Menu/pull/11), [#12](https://github.com/legion2000SR/Open-Shell-Menu/pull/12), [#13](https://github.com/legion2000SR/Open-Shell-Menu/pull/13), [#14](https://github.com/legion2000SR/Open-Shell-Menu/pull/14), [#15](https://github.com/legion2000SR/Open-Shell-Menu/pull/15), [#18](https://github.com/legion2000SR/Open-Shell-Menu/pull/18), [#19](https://github.com/legion2000SR/Open-Shell-Menu/pull/19), [#20](https://github.com/legion2000SR/Open-Shell-Menu/pull/20) |

Beta installers are available on [GitHub Releases](https://github.com/legion2000SR/Open-Shell-Menu/releases). Historical source tags remain available. Closed, unmerged proposals are excluded from the shipped changes.
