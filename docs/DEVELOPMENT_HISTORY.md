# LegionShell development history through v0.0.15

[Changelog](../CHANGELOG.md) · [Upstream starting commit](https://github.com/legion2000SR/Open-Shell-Menu/commit/729c3686d093da88ac70095aff18d09f4f1352cf)

This record covers the first fork work on 3 December 2026 through the beta published on 23 December. Each commit appears once, under the first version boundary that includes it. The first three previews use the corresponding merged work because their tags are unavailable. Later entries use the tagged source. Dates are UTC. Commit subjects include experiments, subsequent fixes and reversions. See the changelog for the features retained in each version.

## v0.0.15

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/246652df1e9fa3f4446cb71f5f66d43dc86c8ff5) · 7 commits

- [#68](https://github.com/legion2000SR/Open-Shell-Menu/pull/68) Choose taskbar colour and opacity per Windows display
- [#69](https://github.com/legion2000SR/Open-Shell-Menu/pull/69) Add 12 individually optional live Start menu hardware widgets
- [#70](https://github.com/legion2000SR/Open-Shell-Menu/pull/70) Add Legion Midnight skin for all three Start menu layouts

- 2026-12-23 · [246652df1](https://github.com/legion2000SR/Open-Shell-Menu/commit/246652df1e9fa3f4446cb71f5f66d43dc86c8ff5) Publish LegionShell v0.0.15 beta and retire verified older betas \[publish:legionshell-v0.0.15\]
- 2026-12-23 · [6aa1cf218](https://github.com/legion2000SR/Open-Shell-Menu/commit/6aa1cf218553e9e6e2ee882e3b1cb66f32575fab) Merge pull request #68 from legion2000SR/feature/display-taskbar-effects
- 2026-12-23 · [ba3aa4c99](https://github.com/legion2000SR/Open-Shell-Menu/commit/ba3aa4c99810acf8644f4d9b08c5e1115d86a633) Merge pull request #70 from legion2000SR/feature/legion-midnight-skin
- 2026-12-23 · [fdfe43c55](https://github.com/legion2000SR/Open-Shell-Menu/commit/fdfe43c55849a8c12b0e95a655ddb95532fd8807) Merge pull request #69 from legion2000SR/feature/start-menu-hardware-widgets
- 2026-12-23 · [43975bb1e](https://github.com/legion2000SR/Open-Shell-Menu/commit/43975bb1ef2a8d4fc4f00e8de504a12bca5a6740) Bundle Legion Midnight for Classic, two-column and Windows 7 menus with native accent selection
- 2026-12-23 · [0892abec3](https://github.com/legion2000SR/Open-Shell-Menu/commit/0892abec3a766c8240ace2bf6d7aa8c6690a8dd8) Add individually selectable live Start menu hardware widgets and miniature trend graphs
- 2026-12-23 · [49a8aa2f4](https://github.com/legion2000SR/Open-Shell-Menu/commit/49a8aa2f4f2edf054e08e5d5e41bc25395d79e50) Allow independent taskbar opacity and tint on connected Windows displays

## v0.0.14

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/ebc0c9ec3d4cd1d3ffecaefcdea989ddcfa66812) · 15 commits

- [#66](https://github.com/legion2000SR/Open-Shell-Menu/pull/66) Recover sensor service connections and profile Start menu startup
- [#67](https://github.com/legion2000SR/Open-Shell-Menu/pull/67) Add optional hardware indicators, taskbar folders and jump list controls, and optimise startup

- 2026-12-23 · [ebc0c9ec3](https://github.com/legion2000SR/Open-Shell-Menu/commit/ebc0c9ec3d4cd1d3ffecaefcdea989ddcfa66812) Publish LegionShell v0.0.14 beta with Hardware Monitor and Taskbar Folders \[publish:legionshell-v0.0.14\]
- 2026-12-23 · [1ea43c90d](https://github.com/legion2000SR/Open-Shell-Menu/commit/1ea43c90d1c147c99747b5da3332627e8865cf7a) Merge #67: Hardware Monitor, taskbar folders, jump lists, Settings Apply and startup optimisations
- 2026-12-23 · [d395f1bd3](https://github.com/legion2000SR/Open-Shell-Menu/commit/d395f1bd3afa936a40e5e213d547b8540999df17) Match percentage and watt icon heights to temperature digits and test rendered pixels
- 2026-12-23 · [1ab2350f1](https://github.com/legion2000SR/Open-Shell-Menu/commit/1ab2350f1c88872c5b2e094628038e3ac8a19396) Anchor hardware submenus through WinForms owner placement and verify native bounds after late moves
- 2026-12-23 · [e6f428cf8](https://github.com/legion2000SR/Open-Shell-Menu/commit/e6f428cf80a4ee60bbbaf57a59f87e075d893845) Fix nullable tray menu check and use Node 24 for the .NET setup action
- 2026-12-23 · [cb4c47756](https://github.com/legion2000SR/Open-Shell-Menu/commit/cb4c47756ec38288f52a5b65a9b6d480a4f35353) Pass explicit null message pointers from the Windows Apply test
- 2026-12-23 · [b501c83dc](https://github.com/legion2000SR/Open-Shell-Menu/commit/b501c83dcff5ddeecdcc110fb62fbf904aa97977) Exercise the standalone editor in installed builds through the explicit -testsettings switch
- 2026-12-23 · [e315d6017](https://github.com/legion2000SR/Open-Shell-Menu/commit/e315d6017f49f7bdf606952f6c73d5d9391bf414) Keep both hardware tray submenus on the parent menu display and test screen edges
- 2026-12-23 · [fb9819bc1](https://github.com/legion2000SR/Open-Shell-Menu/commit/fb9819bc122863207b333712f8a06c94fc5b4ba5) Keep Settings open on Apply and show % for usage and W for power in tray icons
- 2026-12-22 · [68b17feec](https://github.com/legion2000SR/Open-Shell-Menu/commit/68b17feecbd139d8dbbae70f51d2c5cab4622df6) Expand optional Hardware Monitor with independent indicators, alerts and paired performance history
- 2026-12-22 · [7430b1656](https://github.com/legion2000SR/Open-Shell-Menu/commit/7430b1656aed9431981aa48ca718b4d8c3ce161d) Move both layout controls into native Taskbar settings, remove module integration and fix clipboard build
- 2026-12-22 · [88bb4bc18](https://github.com/legion2000SR/Open-Shell-Menu/commit/88bb4bc1855f28abdc51bc66fe657824d26ebf08) Add pinnable folder menus, enhanced jump list actions and independent taskbar layout controls
- 2026-12-22 · [60072dfe5](https://github.com/legion2000SR/Open-Shell-Menu/commit/60072dfe522993f064c0915b537473b9dd5790f8) Avoid duplicate controller settings initialisation and compare sign-in timings
- 2026-12-22 · [279d53c6b](https://github.com/legion2000SR/Open-Shell-Menu/commit/279d53c6b25504d355fd63dd341fe804018bf447) Merge pull request #66 from legion2000SR/perf/sensor-recovery-startup-profile
- 2026-12-21 · [1775462a8](https://github.com/legion2000SR/Open-Shell-Menu/commit/1775462a83bcc2e1219264a7a590db2d2ac6b92f) Recover sensor connections and missing readings, profile startup and launch tray off controller thread

## v0.0.13

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/ec9e9259861f3546dba8d94f327555b4f27df82b) · 26 commits

- [#63](https://github.com/legion2000SR/Open-Shell-Menu/pull/63) Reduce idle CPU, history allocation and Start menu open overhead
- [#64](https://github.com/legion2000SR/Open-Shell-Menu/pull/64) Native performance: lazy icons, on-demand DLLs and adaptive taskbar rendering
- [#65](https://github.com/legion2000SR/Open-Shell-Menu/pull/65) Optimise startup and icon caching, clean up legacy files and add optional temperature monitoring service

- 2026-12-21 · [ec9e92598](https://github.com/legion2000SR/Open-Shell-Menu/commit/ec9e9259861f3546dba8d94f327555b4f27df82b) Publish LegionShell v0.0.13 beta with optional monitoring and startup fixes \[publish:legionshell-v0.0.13\]
- 2026-12-21 · [a0be68ff2](https://github.com/legion2000SR/Open-Shell-Menu/commit/a0be68ff276bc9551df9a5003f6ea03f8ad34be5) Document unreleased LegionShell changes since v0.0.12 and build 461 startup verification
- 2026-12-21 · [cea69769a](https://github.com/legion2000SR/Open-Shell-Menu/commit/cea69769a50dac4eb75b36ec7d9d896d7c76cd36) Merge pull request #65 from legion2000SR/perf/adaptive-icon-eviction-and-cleanup
- 2026-12-21 · [3f32fa66f](https://github.com/legion2000SR/Open-Shell-Menu/commit/3f32fa66feec5320cbd0c6c3629fef3d7529a398) Fix startup null dereference for Temperature Monitor group and exercise installed StartMenu.exe in both configurations
- 2026-12-21 · [22e954c1b](https://github.com/legion2000SR/Open-Shell-Menu/commit/22e954c1b1a7655be1024fbdaddb017edceda618) Exercise optional monitor removal through registered MSI and capture action failures
- 2026-12-21 · [d82bb20df](https://github.com/legion2000SR/Open-Shell-Menu/commit/d82bb20df233b9f2a0d494e74b15023175ab4b7a) Grant named pipe read attributes required by CreateFile and diagnose service connection failures
- 2026-12-21 · [423c157d9](https://github.com/legion2000SR/Open-Shell-Menu/commit/423c157d91b159e5a4a993fcebd51063cdd1cfef) Make Temperature Monitor optional by defaulting its setup feature on, preserve standalone System Information and test removal
- 2026-12-21 · [09e2cc8ff](https://github.com/legion2000SR/Open-Shell-Menu/commit/09e2cc8ff0da758ef91313c0061abe9cfbc12df6) Add optional on-demand LegionShell sensor service, tray management and crash recovery
- 2026-12-21 · [d9bde006e](https://github.com/legion2000SR/Open-Shell-Menu/commit/d9bde006ea47f3bda206290d9fef444632edc57d) Defer System Information and search ranks until first use
- 2026-12-20 · [3291d2638](https://github.com/legion2000SR/Open-Shell-Menu/commit/3291d26380c595d4749866185b347cdac7b0cd9f) Delete clean.cmd
- 2026-12-20 · [788669d79](https://github.com/legion2000SR/Open-Shell-Menu/commit/788669d79925bbcc16b952911e77824a049c5357) Avoid Windows SDK small macro in the icon reload regression
- 2026-12-20 · [d61692e52](https://github.com/legion2000SR/Open-Shell-Menu/commit/d61692e52b5c646d34e557c3d965619a9c540fe3) Trim cold menu icon bitmaps under memory and handle pressure after the final menu closes
- 2026-12-20 · [3d796528b](https://github.com/legion2000SR/Open-Shell-Menu/commit/3d796528bf825865b9650430f1f391b6dbb4ed0f) Remove retired Classic IE projects, obsolete policy inputs and unused Windows 7 copy handlers
- 2026-12-20 · [d4d22d317](https://github.com/legion2000SR/Open-Shell-Menu/commit/d4d22d31795215e6bf2f1c5834e317802b5cebac) Remove unused clean.cmd wrapper for git clean -xdf
- 2026-12-20 · [d6d3cab1f](https://github.com/legion2000SR/Open-Shell-Menu/commit/d6d3cab1fc556b8041100a8642d3e58852dd724a) Merge pull request #64 from legion2000SR/perf/lazy-icons-event-driven-workers
- 2026-12-20 · [06cfa789d](https://github.com/legion2000SR/Open-Shell-Menu/commit/06cfa789d066ae0117c3669e0dab49bc1e6a1bae) Pace Start menu animations and limit scrolling and repaint work to visible content
- 2026-12-20 · [83da126b6](https://github.com/legion2000SR/Open-Shell-Menu/commit/83da126b6038784a111e760b1e555eeefb1449cc) Start search workers on demand, release native resources and optimise menu linking
- 2026-12-20 · [05409ce94](https://github.com/legion2000SR/Open-Shell-Menu/commit/05409ce945c7f9da33e556b22c9e878137fb59b6) Open Temperature History on a left double-click of either temperature tray icon
- 2026-12-20 · [339139f40](https://github.com/legion2000SR/Open-Shell-Menu/commit/339139f40eafa38e7add0dddfcc4adab6fd74a58) Adapt Windows 11 tint cadence and skip identical taskbar pixel uploads
- 2026-12-20 · [70d667cca](https://github.com/legion2000SR/Open-Shell-Menu/commit/70d667ccaeb95f52303060fe56b2d18a5f0296a7) Resolve optional native Windows APIs only when used
- 2026-12-20 · [b4117fb2b](https://github.com/legion2000SR/Open-Shell-Menu/commit/b4117fb2bed177f833914e63fb07fb4c5f481175) Load menu icons on demand and coalesce background work
- 2026-12-20 · [f81dcfbdf](https://github.com/legion2000SR/Open-Shell-Menu/commit/f81dcfbdf01c4a910d050073dba6b7a092dc71c5) Merge LegionShell performance, Explorer recovery and adaptive polling improvements
- 2026-12-20 · [a35c13fbf](https://github.com/legion2000SR/Open-Shell-Menu/commit/a35c13fbfdf3fb9c90f134c2e04e47d24624584b) Adapt temperature polling and optimise native search matching
- 2026-12-20 · [3298465d3](https://github.com/legion2000SR/Open-Shell-Menu/commit/3298465d3a6e178242b4ae49f9184b50241f9e07) Harden Explorer recovery and taskbar recreation on Windows 11
- 2026-12-19 · [eb5ae1415](https://github.com/legion2000SR/Open-Shell-Menu/commit/eb5ae1415e3b5a5f658703c82e53ac0392b9d445) Use dedicated slider and power glyphs in temperature tray menu
- 2026-12-18 · [a13eb3a69](https://github.com/legion2000SR/Open-Shell-Menu/commit/a13eb3a698f2824930529beb7cd45373f5d3e6e0) Reduce idle monitor work and repeated Start menu opening overhead

## v0.0.12

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/1710c4061f2133ba8db3a2d6ad0467d08850d8b1) · 67 commits

- [#46](https://github.com/legion2000SR/Open-Shell-Menu/pull/46) Improve reproducible upstream Open-Shell performance comparison
- [#49](https://github.com/legion2000SR/Open-Shell-Menu/pull/49) Dark System Information interface with vertical navigation
- [#50](https://github.com/legion2000SR/Open-Shell-Menu/pull/50) Windows 11 taskbar and idle performance optimisations
- [#51](https://github.com/legion2000SR/Open-Shell-Menu/pull/51) Reduce warm Start menu opening overhead and guard stale taskbars
- [#52](https://github.com/legion2000SR/Open-Shell-Menu/pull/52) Non-blocking startup and modern Explorer hook optimisation
- [#53](https://github.com/legion2000SR/Open-Shell-Menu/pull/53) Configurable Start menu and submenu transparency
- [#54](https://github.com/legion2000SR/Open-Shell-Menu/pull/54) Remove obsolete Windows 7/8 settings and app search paths
- [#55](https://github.com/legion2000SR/Open-Shell-Menu/pull/55) Reduce idle memory retained by Start menu search and animation buffers
- [#56](https://github.com/legion2000SR/Open-Shell-Menu/pull/56) Windows 11 taskbar effects and LegionShell Start button artwork
- [#57](https://github.com/legion2000SR/Open-Shell-Menu/pull/57) Modernise Start Menu settings with sidebar navigation
- [#58](https://github.com/legion2000SR/Open-Shell-Menu/pull/58) Match dark Settings outlines to the red selection accent
- [#59](https://github.com/legion2000SR/Open-Shell-Menu/pull/59) Compact Start and temperature menus, shared accent colour and updated LegionShell Help
- [#60](https://github.com/legion2000SR/Open-Shell-Menu/pull/60) Reduce Start menu work on open, speed up sign-in retries and cut idle sensor polling
- [#61](https://github.com/legion2000SR/Open-Shell-Menu/pull/61) Add live temperature graphs, optional Everything search and dynamic taskbar transparency
- [#62](https://github.com/legion2000SR/Open-Shell-Menu/pull/62) Show the LegionShell icon on Temperature History and System Information

- 2026-12-18 · [1710c4061](https://github.com/legion2000SR/Open-Shell-Menu/commit/1710c4061f2133ba8db3a2d6ad0467d08850d8b1) Merge PR #62: branded helper window icons and v0.0.12 replacement
- 2026-12-18 · [6f1db3506](https://github.com/legion2000SR/Open-Shell-Menu/commit/6f1db3506375099a19547b63cbac03665db1da45) Prepare explicitly approved v0.0.12 replacement with both taskbar icon fixes
- 2026-12-18 · [8307467cc](https://github.com/legion2000SR/Open-Shell-Menu/commit/8307467cc878d1d84152b990ec734425997ffa89) Use the branded LegionShell icon in System Information as well
- 2026-12-18 · [98b0071ee](https://github.com/legion2000SR/Open-Shell-Menu/commit/98b0071ee6ebcff233a0cb71170ab222f7dfdfad) Show the LegionShell icon on the Temperature History taskbar window
- 2026-12-18 · [d4dc23a68](https://github.com/legion2000SR/Open-Shell-Menu/commit/d4dc23a6893e2e407ccc0623e15b580e67de4367) Publish LegionShell v0.0.12 beta \[publish:legionshell-v0.0.12\]
- 2026-12-18 · [395d16af1](https://github.com/legion2000SR/Open-Shell-Menu/commit/395d16af164c890974bd410493a693499d206cff) Merge pull request #61 from legion2000SR/feature/optional-everything-search
- 2026-12-18 · [0efa2c55c](https://github.com/legion2000SR/Open-Shell-Menu/commit/0efa2c55cfecc37ff82da9b577684f3c7f3c7ba7) Restore native graph visibility when WinForms reports a hidden HWND as visible
- 2026-12-18 · [f98a0e4f6](https://github.com/legion2000SR/Open-Shell-Menu/commit/f98a0e4f6c7362ac82355598792481d3741d04ab) Wait for window transitions in tray regression and report native visibility checks
- 2026-12-18 · [2e3abfbd1](https://github.com/legion2000SR/Open-Shell-Menu/commit/2e3abfbd1369b0af5f364c67076661e1a08c7839) Check native graph visibility and complete foreground activation after tray dismissal
- 2026-12-18 · [d42666f25](https://github.com/legion2000SR/Open-Shell-Menu/commit/d42666f25643b642f63e0f0d8e6c62186a5fc179) Bring Temperature History back to the primary display on every tray request
- 2026-12-18 · [33d408579](https://github.com/legion2000SR/Open-Shell-Menu/commit/33d408579ad6920b0e8b5e66c3442e9fc542b1be) Show the graph directly, reuse it on close and test both displayed tray menus with mouse input
- 2026-12-18 · [a841b8d31](https://github.com/legion2000SR/Open-Shell-Menu/commit/a841b8d311a39eed0221614770a4a54fcf833cf4) Defer history activation until tray dismissal and exercise three close/reopen cycles
- 2026-12-18 · [626b62e50](https://github.com/legion2000SR/Open-Shell-Menu/commit/626b62e507ea85b4bc5faa2c0a03ef2862f41f9a) Open Temperature History from either tray icon and keep System Information hardware-only
- 2026-12-18 · [2fd8cdfad](https://github.com/legion2000SR/Open-Shell-Menu/commit/2fd8cdfad06a2d2b210a0d8cce1e280a3e2190f7) Chart five minutes of CPU and GPU readings in System Information
- 2026-12-17 · [7aa857501](https://github.com/legion2000SR/Open-Shell-Menu/commit/7aa857501bd3c3b62feb8128bac10fabfd380121) Apply dynamic opacity and tint profiles independently on each Windows 11 taskbar
- 2026-12-17 · [c803b0d1b](https://github.com/legion2000SR/Open-Shell-Menu/commit/c803b0d1bbfcfaa9cdb1443588064b443e6e9664) Add optional local Everything search with Windows Search fallback
- 2026-12-17 · [962eb1821](https://github.com/legion2000SR/Open-Shell-Menu/commit/962eb18216e6a17bd90f51ce7cf1f207f3350cf3) Merge pull request #60 from legion2000SR/perf/legionshell-open-startup-idle
- 2026-12-17 · [007ecf2e7](https://github.com/legion2000SR/Open-Shell-Menu/commit/007ecf2e77371684e11dfd218de04650ba334d1f) Declare Windows 10 and 11 compatibility in NativeSensorHost and verify published manifest
- 2026-12-17 · [f4b639d10](https://github.com/legion2000SR/Open-Shell-Menu/commit/f4b639d10e5b6c0e8ede119d6912d035dd331e93) Skip clean shortcut scans, shorten sign-in retries and reduce idle sensor work
- 2026-12-17 · [62e5106fa](https://github.com/legion2000SR/Open-Shell-Menu/commit/62e5106faed98f35038e4fca6a518301bcad4993) Merge pull request #46 from legion2000SR/perf/upstream-comparison
- 2026-12-17 · [9bc84d3f1](https://github.com/legion2000SR/Open-Shell-Menu/commit/9bc84d3f1297e8d3bb096bea627face965006830) Merge pull request #59 from legion2000SR/feature/modern-start-context-menu
- 2026-12-17 · [06ec533bb](https://github.com/legion2000SR/Open-Shell-Menu/commit/06ec533bbb741fbb9b9175e884db9276bacff552) Qualify the SettingsPalette drawing helper in the settings image list
- 2026-12-17 · [24ec2c441](https://github.com/legion2000SR/Open-Shell-Menu/commit/24ec2c44109c79521688b2f14aa10a465a2be4a7) Use LegionShell red or the chosen accent for checkboxes and radio buttons across settings and updater
- 2026-12-17 · [3cef2a48a](https://github.com/legion2000SR/Open-Shell-Menu/commit/3cef2a48a21f9691eaca7b6f67285740d75440cb) Rebuild English LegionShell Help with current workflows, classic references and dark styling
- 2026-12-17 · [94e919cee](https://github.com/legion2000SR/Open-Shell-Menu/commit/94e919cee66d269d8694f5d72c02ccd0e8f6dae5) Compact Start menu commands and share a configurable accent across Settings, tray menus and System Information
- 2026-12-17 · [fcc50a0b7](https://github.com/legion2000SR/Open-Shell-Menu/commit/fcc50a0b7c5b885f0781564812175f6a390e586c) Follow the Windows taskbar light or dark colour mode on every right-click
- 2026-12-17 · [709f12255](https://github.com/legion2000SR/Open-Shell-Menu/commit/709f122556adc50d7ddb405ba088184beed4ddd7) Style the Start button context menu with a DPI-aware dark layout and LegionShell accents
- 2026-12-17 · [7a8b93dfc](https://github.com/legion2000SR/Open-Shell-Menu/commit/7a8b93dfc8bf08907585153e2558dbdfeff443b0) Merge pull request #58 from legion2000SR/feature/settings-red-outlines
- 2026-12-17 · [18fd15aab](https://github.com/legion2000SR/Open-Shell-Menu/commit/18fd15aab169a96d8b906ccab895a6ea647f96d7) Use the LegionShell red accent for Settings borders and sidebar scroll indicator
- 2026-12-17 · [ff7245213](https://github.com/legion2000SR/Open-Shell-Menu/commit/ff724521328da47b13281af00c6ff9e713c202ad) Merge pull request #57 from legion2000SR/feature/legionshell-settings-sidebar
- 2026-12-17 · [acf5a80f9](https://github.com/legion2000SR/Open-Shell-Menu/commit/acf5a80f9270184e640348c31353acf6145a9855) Paint the search glyph and resize grip on the dark Settings canvas
- 2026-12-17 · [ce97b8328](https://github.com/legion2000SR/Open-Shell-Menu/commit/ce97b8328c19ed58c8714d974749fa52a9d62435) Match Settings to System Information and sort translated section names A–Z
- 2026-12-17 · [5174a7447](https://github.com/legion2000SR/Open-Shell-Menu/commit/5174a7447112bf2c4fc4636026bac75a64344328) Modernise LegionShell settings with a section sidebar and page headings
- 2026-12-17 · [cd9d0e992](https://github.com/legion2000SR/Open-Shell-Menu/commit/cd9d0e99223ed490572bd89d616cfb5787d02191) Merge pull request #56 from legion2000SR/feature/windows11-taskbar-effects
- 2026-12-17 · [fe930bd38](https://github.com/legion2000SR/Open-Shell-Menu/commit/fe930bd38d780e19e3047585000ac09e6e167196) Keep the Classic Start label visible within the Windows 11 taskbar slot
- 2026-12-17 · [3563f035f](https://github.com/legion2000SR/Open-Shell-Menu/commit/3563f035f643ecf04e069fbf1f35e8ce28516b09) Bound built-in buttons to the Windows 11 Start slot and resize Aero settings preview
- 2026-12-17 · [a2881ed9e](https://github.com/legion2000SR/Open-Shell-Menu/commit/a2881ed9ea7a442a07d2c7f5c3ce818d837abd99) Inherit parent menu opacity in Programs and nested fly-outs and verify after animation
- 2026-12-17 · [09272a463](https://github.com/legion2000SR/Open-Shell-Menu/commit/09272a4636a9032a88d9141690961f2dd2932129) Fit Classic icon and border per taskbar and preserve explicit custom images
- 2026-12-17 · [50077d4b3](https://github.com/legion2000SR/Open-Shell-Menu/commit/50077d4b344b8ab08274bdd841bd55aafbb299f1) Fit built-in Aero Start button to Windows Small and Default taskbar heights
- 2026-12-16 · [014059cdb](https://github.com/legion2000SR/Open-Shell-Menu/commit/014059cdbb4fad8abcefcc4d9af09d802d0aeef7) Use LegionShell artwork for Aero and Classic previews and built-in Start buttons
- 2026-12-16 · [928e004e7](https://github.com/legion2000SR/Open-Shell-Menu/commit/928e004e77e1d6b37e6cbc8eac96110f6f638b2e) Add reversible Windows 11 taskbar tint, image and whole-window opacity controls
- 2026-12-16 · [64171e3ca](https://github.com/legion2000SR/Open-Shell-Menu/commit/64171e3ca79370397b616e56e7a001dc33044306) Release oversized temporary search and animation buffers on menu close
- 2026-12-16 · [42bc9555e](https://github.com/legion2000SR/Open-Shell-Menu/commit/42bc9555ec4011ca76ebd0a77087b15d1473be6d) Merge pull request #54 from legion2000SR/cleanup/modern-windows-only-settings-search
- 2026-12-16 · [fa3da5c97](https://github.com/legion2000SR/Open-Shell-Menu/commit/fa3da5c9726ce7e0e2798c62601725fa3d6de22c) Merge pull request #52 from legion2000SR/perf/smooth-explorer-startup
- 2026-12-16 · [32c10866d](https://github.com/legion2000SR/Open-Shell-Menu/commit/32c10866d630c4931ba1a72812ecc4a9095cc6cf) Recover after Explorer restarts without resetting retries or losing open requests
- 2026-12-16 · [04ad14e0a](https://github.com/legion2000SR/Open-Shell-Menu/commit/04ad14e0aa1377f399b9450fa2703eb62325740c) Remove obsolete Windows 7 and 8 settings and app-search paths
- 2026-12-16 · [6b9dec960](https://github.com/legion2000SR/Open-Shell-Menu/commit/6b9dec960776fde9fb8cb802e8b96415f6541fc8) Merge current master into startup optimization for combined Windows validation
- 2026-12-16 · [6422bebf6](https://github.com/legion2000SR/Open-Shell-Menu/commit/6422bebf6ef4baccb50736797b02c7d440dfd92c) Document tested Start menu transparency in changelog
- 2026-12-16 · [71c3c353b](https://github.com/legion2000SR/Open-Shell-Menu/commit/71c3c353bce484c37f6ff3fe10707b3e7d0295b1) Merge pull request #53 from legion2000SR/feature/menu-transparency
- 2026-12-16 · [f16ca33cd](https://github.com/legion2000SR/Open-Shell-Menu/commit/f16ca33cd37a18d80133d1ee58a5721a686b70fe) Apply menu opacity at creation and avoid conflicting DWM glass composition
- 2026-12-16 · [81ab846ad](https://github.com/legion2000SR/Open-Shell-Menu/commit/81ab846ad6555650c9ae7a3a6ec4592f58c57222) Add configurable menu opacity with high-contrast fallback and animation support
- 2026-12-16 · [01d6039c7](https://github.com/legion2000SR/Open-Shell-Menu/commit/01d6039c7065ac28097109bbdcdbc58fc391f1cf) Remove obsolete Windows 7 hook branches and avoid COM activation on native Start close
- 2026-12-16 · [c75978e34](https://github.com/legion2000SR/Open-Shell-Menu/commit/c75978e34184ed40c0a9ec963defdbb308303ce1) Make Explorer startup attachment non-blocking and reject invalid hook targets
- 2026-12-16 · [d8622c58d](https://github.com/legion2000SR/Open-Shell-Menu/commit/d8622c58de43baab13641348fee86e29fbf29180) Merge Start menu latency and memory optimisations
- 2026-12-16 · [5c90126f1](https://github.com/legion2000SR/Open-Shell-Menu/commit/5c90126f1fe69485a9ef3c36a70881079c77a286) Reduce cache serialization allocations and skip diagnostic time conversions on menu opening
- 2026-12-16 · [c4a124d4c](https://github.com/legion2000SR/Open-Shell-Menu/commit/c4a124d4c5b6740d8424871fa36b0f4f3b98e781) Bound search allocation and pre-size app enumeration; guard missing recent-folder path
- 2026-12-16 · [85e46ec40](https://github.com/legion2000SR/Open-Shell-Menu/commit/85e46ec40058ea36c195865fe847f3cef9a86912) Skip resolved icon-cache lookups and no-op refresh repaints
- 2026-12-16 · [55b6cb845](https://github.com/legion2000SR/Open-Shell-Menu/commit/55b6cb845b39e47b6edfaf2ea846180b45c4125e) Avoid repeated first-run registry checks and redundant tree invalidation; guard stale taskbars
- 2026-12-15 · [53a8a43dd](https://github.com/legion2000SR/Open-Shell-Menu/commit/53a8a43dd9f187a6d4616a35ee48182b78106bd2) Merge Windows 11 taskbar and idle performance optimisations
- 2026-12-15 · [3cadf2335](https://github.com/legion2000SR/Open-Shell-Menu/commit/3cadf233590d9b7eda408bfd4b5d8d740e9fa02a) Scope taskbar discovery to Explorer UI thread and avoid redundant monitor geometry queries
- 2026-12-15 · [e68d41d5e](https://github.com/legion2000SR/Open-Shell-Menu/commit/e68d41d5e40c8a237ae98953f6f53ec13b8c9b10) Reduce redundant tray DPI queries and unchanged notification updates
- 2026-12-15 · [5afd6c032](https://github.com/legion2000SR/Open-Shell-Menu/commit/5afd6c032b786ca4e71f5193f272fe12266de5c1) Merge dark System Information redesign
- 2026-12-15 · [aabcc8b60](https://github.com/legion2000SR/Open-Shell-Menu/commit/aabcc8b60d5e00f8db160ede704c4016def89a00) Fix dark header white filler and widen Motherboard tab with uniform alignment
- 2026-12-15 · [c144cb7cc](https://github.com/legion2000SR/Open-Shell-Menu/commit/c144cb7cc742642d07d8ace096572e51babd706c) Restore horizontal top tabs using borderless managed navigation and dark content panels
- 2026-12-15 · [a1ca33244](https://github.com/legion2000SR/Open-Shell-Menu/commit/a1ca33244c6f53806eb128434169cde3b48b0f35) Introduce compact dark System Information window with red sidebar navigation and dark native controls
- 2026-12-15 · [9ad6d5106](https://github.com/legion2000SR/Open-Shell-Menu/commit/9ad6d5106f9c7ad7a1a885290ebd6dde88d7015d) Document controlled upstream versus LegionShell benchmark protocol
- 2026-12-15 · [e01e34780](https://github.com/legion2000SR/Open-Shell-Menu/commit/e01e3478068e895092120c96747dc048bc74526c) Add matched upstream benchmark labels, binary hashes, warmup, footprint and idle CPU metrics

## v0.0.11

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/d14a62fa3af7e0044bc93827e17e66d7b4186a9c) · 8 commits

- [#48](https://github.com/legion2000SR/Open-Shell-Menu/pull/48) Fix updater detection of branded LegionShell beta releases

- 2026-12-15 · [d14a62fa3](https://github.com/legion2000SR/Open-Shell-Menu/commit/d14a62fa3af7e0044bc93827e17e66d7b4186a9c) Publish LegionShell beta hotfix \[publish:legionshell-v0.0.11\]
- 2026-12-15 · [9277c90c0](https://github.com/legion2000SR/Open-Shell-Menu/commit/9277c90c0c9fe8184bdf3ff61d0cfa7c10b188ea) Document v0.0.11 updater and System Information hotfix
- 2026-12-15 · [6836066fc](https://github.com/legion2000SR/Open-Shell-Menu/commit/6836066fc8b5a452285e7f15aae4019f74c95476) Document v0.0.11 updater and System Information hotfix
- 2026-12-15 · [aa6f1f414](https://github.com/legion2000SR/Open-Shell-Menu/commit/aa6f1f414d20ed20f7ca6930c2fc4b56391dbf4e) Document v0.0.11 updater and System Information hotfix
- 2026-12-15 · [db9d10372](https://github.com/legion2000SR/Open-Shell-Menu/commit/db9d10372feff226cf2d3cb4d84896802d54da21) Prepare v0.0.11 beta hotfix publishing and selected-tab CI regression
- 2026-12-15 · [5717ac5b9](https://github.com/legion2000SR/Open-Shell-Menu/commit/5717ac5b9f79f14bd09e8c465505bef4a94fc5ce) Add deterministic selected-tab copy regression entry point
- 2026-12-15 · [2bc199edd](https://github.com/legion2000SR/Open-Shell-Menu/commit/2bc199edd2855970a453b42491f3496c64a8ed60) Fix System Information tab copy, redundant GPU rows and bounded first-open activation
- 2026-12-15 · [9dff1aa5c](https://github.com/legion2000SR/Open-Shell-Menu/commit/9dff1aa5c418358935a42e8703607b4b6fdcc150) Recognize branded LegionShell release installer assets in update feed

## v0.0.10

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/bf5dd90bdf228aa6a5a3b347cfe8b297186cb778) · 26 commits

- [#47](https://github.com/legion2000SR/Open-Shell-Menu/pull/47) Adopt Windows 11-first platform support policy

- 2026-12-15 · [bf5dd90bd](https://github.com/legion2000SR/Open-Shell-Menu/commit/bf5dd90bdf228aa6a5a3b347cfe8b297186cb778) Publish Windows 11-first beta \[publish:legionshell-v0.0.10\]
- 2026-12-15 · [83145f2cb](https://github.com/legion2000SR/Open-Shell-Menu/commit/83145f2cb5eaae064c7d17d04d5d799bbcd6f18d) Windows 11-first LegionShell cleanup and installation migration
- 2026-12-15 · [1dfedf8f0](https://github.com/legion2000SR/Open-Shell-Menu/commit/1dfedf8f04d402c3bb5e5006d1bf5ff09ac08175) Document Windows 11-first cleanup and installation migration
- 2026-12-15 · [ce2861242](https://github.com/legion2000SR/Open-Shell-Menu/commit/ce2861242a8f9404bb878266a98a91ea60688195) Document Windows 11-first cleanup and installation migration
- 2026-12-15 · [81add2b59](https://github.com/legion2000SR/Open-Shell-Menu/commit/81add2b590e7d6c97079573f38ec56be58d95a8d) Document Windows 11-first cleanup and installation migration
- 2026-12-15 · [ab8e59290](https://github.com/legion2000SR/Open-Shell-Menu/commit/ab8e59290e9b9cbac540fa8389d38a69bbab27bf) Document Windows 11-first cleanup and installation migration
- 2026-12-15 · [f8d64886f](https://github.com/legion2000SR/Open-Shell-Menu/commit/f8d64886f9251183ea0a83184eb5decc1f9bebde) Execute legacy directory retirement after migrating sensor logon tasks
- 2026-12-15 · [46e2309ee](https://github.com/legion2000SR/Open-Shell-Menu/commit/46e2309eefecdcf3e0229cb3acc01eb05d2e1286) Retire empty Open-Shell folder and preserve unowned remnants in isolated backup after MSI commit
- 2026-12-15 · [a52e7ba22](https://github.com/legion2000SR/Open-Shell-Menu/commit/a52e7ba22f150a3a886e407c2d70f08457d0ba89) Integrate migration helper and require removal of old installation directory in upgrade smoke test
- 2026-12-15 · [0aa7a5e69](https://github.com/legion2000SR/Open-Shell-Menu/commit/0aa7a5e690914a5f279d6fced5310ab7464d555b) Integrate migration helper and require removal of old installation directory in upgrade smoke test
- 2026-12-15 · [6af3eb5fa](https://github.com/legion2000SR/Open-Shell-Menu/commit/6af3eb5fabaa5970ea2b1838b044bf73e5ef1835) Integrate migration helper and require removal of old installation directory in upgrade smoke test
- 2026-12-15 · [1b020b806](https://github.com/legion2000SR/Open-Shell-Menu/commit/1b020b8069ded32904ad7bc8409c4567adaf2aa5) Combine tested installation migration with Windows 11 legacy cleanup and restrict elevated migration to protected default path
- 2026-12-15 · [c6de08866](https://github.com/legion2000SR/Open-Shell-Menu/commit/c6de08866fbd3efbb93395dbc03df30ce2a3d2a8) Fix MSI launch condition using discovered Windows build property
- 2026-12-15 · [f02c10a0e](https://github.com/legion2000SR/Open-Shell-Menu/commit/f02c10a0ed2b7e4dcd5ecc0328e5c8ef1445626b) Simplify taskbar composition to supported Windows 10 and 11 rendering paths
- 2026-12-15 · [b6f02983f](https://github.com/legion2000SR/Open-Shell-Menu/commit/b6f02983f4947e622cc58459e34712cd8cc1fe63) Remove Windows 8 hot-corner suppression and boot-to-desktop timer paths
- 2026-12-15 · [4bf6622f6](https://github.com/legion2000SR/Open-Shell-Menu/commit/4bf6622f6a703bafa0427923c69d4cdf96043657) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [c2562f2ea](https://github.com/legion2000SR/Open-Shell-Menu/commit/c2562f2ea823f4d09621ba7eb14fef76255cf00b) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [072567390](https://github.com/legion2000SR/Open-Shell-Menu/commit/072567390615c518c6179004e309f6593a261515) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [6d70177b4](https://github.com/legion2000SR/Open-Shell-Menu/commit/6d70177b44b99832af2a5cb849783c0293cd31c7) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [52bba62c1](https://github.com/legion2000SR/Open-Shell-Menu/commit/52bba62c1f691ab321651e0ab7f86cd6c1ad36a3) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [1c6fac9e6](https://github.com/legion2000SR/Open-Shell-Menu/commit/1c6fac9e62bbac454711b390924d6aa9bed1c7e5) Remove obsolete Windows 7 file-copy hook from active Explorer build
- 2026-12-15 · [835bbaf29](https://github.com/legion2000SR/Open-Shell-Menu/commit/835bbaf2968fbcdd54f3b1c4b56f79b21751f0d6) Retire pre-Windows 10 installer compatibility and legacy skin defaults
- 2026-12-15 · [cbaf4cd62](https://github.com/legion2000SR/Open-Shell-Menu/commit/cbaf4cd62aa59721562fd5a3af869ad9311f69f8) Retire pre-Windows 10 installer compatibility and legacy skin defaults
- 2026-12-15 · [5104805c7](https://github.com/legion2000SR/Open-Shell-Menu/commit/5104805c78ca358f825400aef291582b12c0f446) Retire pre-Windows 10 installer compatibility and legacy skin defaults
- 2026-12-15 · [2e97f865d](https://github.com/legion2000SR/Open-Shell-Menu/commit/2e97f865deae87cd7c5f07c2eae669f58646d959) Retire pre-Windows 10 installer compatibility and legacy skin defaults
- 2026-12-15 · [752f1e36e](https://github.com/legion2000SR/Open-Shell-Menu/commit/752f1e36e045c9a4e0dc640cd25b42227dc6dc92) Document Windows 11-first platform support and release priorities

## v0.0.9

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/8741aa31e1475fcce81416f7f82d47e50fdaf4e2) · 14 commits

- [#44](https://github.com/legion2000SR/Open-Shell-Menu/pull/44) Remove Classic IE while retaining tested System Information first-click fix

- 2026-12-14 · [8741aa31e](https://github.com/legion2000SR/Open-Shell-Menu/commit/8741aa31e1475fcce81416f7f82d47e50fdaf4e2) LegionShell v0.0.9 Classic IE removal and System Information hotfix \[publish:legionshell-v0.0.9\]
- 2026-12-14 · [dc60bb589](https://github.com/legion2000SR/Open-Shell-Menu/commit/dc60bb5890757b68d56f4fc47223463785296c0d) Prepare gated LegionShell v0.0.9 release for Classic IE removal and System Information fix
- 2026-12-14 · [942b1ec7e](https://github.com/legion2000SR/Open-Shell-Menu/commit/942b1ec7e32106316b60497815dce4b7409431ba) Add CI regression guard for proven System Information direct launch
- 2026-12-14 · [849336dbe](https://github.com/legion2000SR/Open-Shell-Menu/commit/849336dbebdfbfa528633644a7085490e3ccdc4b) Carry forward Windows 11 System Information first-click fix verified in build #343
- 2026-12-14 · [353130744](https://github.com/legion2000SR/Open-Shell-Menu/commit/353130744e2d7c17d009a3f99b08d812fc48c39d) Carry forward Windows 11 System Information first-click fix verified in build #343
- 2026-12-14 · [9e39c1af3](https://github.com/legion2000SR/Open-Shell-Menu/commit/9e39c1af34e0f3c774f0939ef8e7e1f2c3f0fcfe) Fix localization utility arguments after dropping Classic IE DLL
- 2026-12-14 · [3c2a7fde6](https://github.com/legion2000SR/Open-Shell-Menu/commit/3c2a7fde63ada71e6ddd36fa683a2d550c2203ca) Document removal of Classic IE in CHANGELOG.md
- 2026-12-14 · [6fff413f0](https://github.com/legion2000SR/Open-Shell-Menu/commit/6fff413f0a443348ad32ea9e803a70e0a580b707) Document removal of Classic IE in README.md
- 2026-12-14 · [5b00ca50a](https://github.com/legion2000SR/Open-Shell-Menu/commit/5b00ca50a1b82c77a6737c03bf17aead92175367) Correct dynamic MSI table quoting in Classic IE removal verification
- 2026-12-14 · [932ad6c7c](https://github.com/legion2000SR/Open-Shell-Menu/commit/932ad6c7c4160cd85d4854deaa5664daa1d7889f) Add CI assertion that Classic IE components and shortcuts are absent from all MSIs
- 2026-12-14 · [3057df71d](https://github.com/legion2000SR/Open-Shell-Menu/commit/3057df71d7b1d381414c84f1b59ef538602908e9) Remove Classic IE from solution build
- 2026-12-14 · [49601081f](https://github.com/legion2000SR/Open-Shell-Menu/commit/49601081f420c5e1bb35d2bfbbd49aaacb5c3a58) Remove Classic IE from debug symbol archive
- 2026-12-14 · [412c14678](https://github.com/legion2000SR/Open-Shell-Menu/commit/412c146783ead9436c1111bb10466dc87166f1fe) Remove Classic IE from binary packaging and policy generation
- 2026-12-14 · [90be7eb00](https://github.com/legion2000SR/Open-Shell-Menu/commit/90be7eb00b784b268742c9ecaec3a8f5e460b97b) Remove Classic IE from MSI features/components

## v0.0.8

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/60b4eefd893c8ed8181521734d46f1f25a53f6f0) · 3 commits

- [#42](https://github.com/legion2000SR/Open-Shell-Menu/pull/42) Release v0.0.8: highlight DLL safety and improved Loaris compatibility

- 2026-12-14 · [60b4eefd8](https://github.com/legion2000SR/Open-Shell-Menu/commit/60b4eefd893c8ed8181521734d46f1f25a53f6f0) LegionShell v0.0.8 DLL safety and Loaris compatibility hotfix \[publish:legionshell-v0.0.8\]
- 2026-12-14 · [8815cad6b](https://github.com/legion2000SR/Open-Shell-Menu/commit/8815cad6b23055fcf61cafc3b5132ed861d9729d) Add explicitly triggered v0.0.8 hotfix publication with reported Loaris results
- 2026-12-14 · [e67f6ddc9](https://github.com/legion2000SR/Open-Shell-Menu/commit/e67f6ddc9f33e44e9da5c5466a575f8ff71b0451) Document v0.0.8 security improvements and reported clean Loaris retest

## v0.0.7

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/e40f9d979d69930e930864849273343bb26b66d7) · 4 commits

- [#41](https://github.com/legion2000SR/Open-Shell-Menu/pull/41) Harden Explorer DLL initialization and module lifetime handling

- 2026-12-14 · [e40f9d979](https://github.com/legion2000SR/Open-Shell-Menu/commit/e40f9d979d69930e930864849273343bb26b66d7) LegionShell v0.0.7 DLL safety hotfix \[publish:legionshell-v0.0.7\]
- 2026-12-14 · [2bb2af9ad](https://github.com/legion2000SR/Open-Shell-Menu/commit/2bb2af9adef138ec13ac235d91bfdcae384676fc) Add opt-in v0.0.7 release pipeline and updater baseline for DLL safety hotfix
- 2026-12-14 · [d1d485154](https://github.com/legion2000SR/Open-Shell-Menu/commit/d1d485154e7a368c0d9ed07ae750d7a45840c994) Retain active StartMenu DLL by address instead of searching by filename
- 2026-12-14 · [b633dfe75](https://github.com/legion2000SR/Open-Shell-Menu/commit/b633dfe75a8f936fba4cd3b495c0d604ac70510b) Move StartMenuDLL worker thread creation out of DllMain loader lock

## v0.0.6

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/63075e4c96289c8144b615c90207436ee390b4e8) · 49 commits

- [#39](https://github.com/legion2000SR/Open-Shell-Menu/pull/39) Fix Windows 11 CPU Temp and GPU Temp tray Settings names and MSI .rbf identity
- [#40](https://github.com/legion2000SR/Open-Shell-Menu/pull/40) Restart LegionShell Start menu after Explorer is restored during upgrades

- 2026-12-13 · [63075e4c9](https://github.com/legion2000SR/Open-Shell-Menu/commit/63075e4c96289c8144b615c90207436ee390b4e8) LegionShell v0.0.6 Explorer upgrade hotfix \[publish:legionshell-v0.0.6\]
- 2026-12-13 · [3e340f53f](https://github.com/legion2000SR/Open-Shell-Menu/commit/3e340f53f7822ad62a10de1d5b1a8490949c8104) Add explicitly requested v0.0.6 hotfix publishing after verified master build
- 2026-12-13 · [aab004b36](https://github.com/legion2000SR/Open-Shell-Menu/commit/aab004b36cf775a23a6fcce3e2302b8d63e41ae1) Correct PowerShell MSI SQL query quoting in Explorer safety check
- 2026-12-13 · [78181ed56](https://github.com/legion2000SR/Open-Shell-Menu/commit/78181ed56d660c416852c54d78c5a46f6b072c66) Verify Explorer-safe Restart Manager policy in all MSI builds
- 2026-12-13 · [a0996c77f](https://github.com/legion2000SR/Open-Shell-Menu/commit/a0996c77fe796a9cfb6a22a7756e88b0f2586fe3) Prevent Windows Installer Restart Manager from shutting down Explorer
- 2026-12-13 · [597bad781](https://github.com/legion2000SR/Open-Shell-Menu/commit/597bad781aa339565742447625e12e789e6a217d) Restore Explorer after MSI success, failure, or launch error
- 2026-12-13 · [b9460bf22](https://github.com/legion2000SR/Open-Shell-Menu/commit/b9460bf225d3f7263a76f83321a0e80135faa302) Avoid proactively shutting down Windows Explorer during LegionShell upgrades
- 2026-12-13 · [99075bbe5](https://github.com/legion2000SR/Open-Shell-Menu/commit/99075bbe590e55b3586b3597a0eec54ead398006) Offer safe Windows Installer fallback when Explorer Restart Manager returns error 351
- 2026-12-13 · [4038a6821](https://github.com/legion2000SR/Open-Shell-Menu/commit/4038a6821333c676e105f1cb539aee2a32159177) Build and publish LegionShellSetup installer under correct fork name
- 2026-12-13 · [413e3e277](https://github.com/legion2000SR/Open-Shell-Menu/commit/413e3e277fc9995b52088e14703a65a1d8e761ca) Build and publish LegionShellSetup installer under correct fork name
- 2026-12-13 · [f9c382dee](https://github.com/legion2000SR/Open-Shell-Menu/commit/f9c382dee884783303f1f7f02827ccb2ef0231bb) Restore LegionShell Start menu after Explorer upgrade preflight completes
- 2026-12-13 · [65495c03a](https://github.com/legion2000SR/Open-Shell-Menu/commit/65495c03a3097023b3a901ac23e2a9ca030d82b4) Restore Explorer if Restart Manager preflight partially shuts down then fails
- 2026-12-13 · [e9e4951c9](https://github.com/legion2000SR/Open-Shell-Menu/commit/e9e4951c95fba7b1106760a85610b5ca392b46e8) Avoid removing ambiguous generic CPU Temp or GPU Temp MSI history from other apps
- 2026-12-13 · [8b71ed67d](https://github.com/legion2000SR/Open-Shell-Menu/commit/8b71ed67daa43d0fcb29c22bf94606c054f8f787) Clarify isolated registry fixture validation for stale LegionShell tray icons
- 2026-12-13 · [44b3b6ee1](https://github.com/legion2000SR/Open-Shell-Menu/commit/44b3b6ee1484b03041138336f4c2e04dc57ceea1) Run isolated registry backup/deletion fixture during tray-history smoke test
- 2026-12-13 · [331e21850](https://github.com/legion2000SR/Open-Shell-Menu/commit/331e218505cc9e771a65c7d4343dec628083f4f7) Test actual stale taskbar registry cleanup and backup in isolated HKCU fixture
- 2026-12-13 · [1f227a576](https://github.com/legion2000SR/Open-Shell-Menu/commit/1f227a5765c47dccc147daf08d96475a3169f47b) Document user-approved Explorer upgrade restart and backed-up LegionShell-only stale tray cleanup
- 2026-12-13 · [a41a01051](https://github.com/legion2000SR/Open-Shell-Menu/commit/a41a01051043f63125b93419071d1d44ce8b8355) Document user-approved Explorer upgrade restart and backed-up LegionShell-only stale tray cleanup
- 2026-12-13 · [df42c95de](https://github.com/legion2000SR/Open-Shell-Menu/commit/df42c95de4dfa4275e9a5502fd8d730f2ed79e74) Document user-approved Explorer upgrade restart and backed-up LegionShell-only stale tray cleanup
- 2026-12-13 · [83448ce7f](https://github.com/legion2000SR/Open-Shell-Menu/commit/83448ce7f4d05abe38ee6eb7cc4fc33d175e0896) Verify installer Restart Manager preflight without shutting down Explorer in CI
- 2026-12-13 · [1ef24dfaa](https://github.com/legion2000SR/Open-Shell-Menu/commit/1ef24dfaa7272a8224b9b9221b9700f755e3faed) Fix Restart Manager preflight C++ declarations, dialog line breaks and shell restoration
- 2026-12-13 · [32a261146](https://github.com/legion2000SR/Open-Shell-Menu/commit/32a2611469cbb6bfa7854be858e9eebedf8987f4) Offer user-approved Restart Manager Explorer preflight for upgrades and always restore shell
- 2026-12-13 · [41be23478](https://github.com/legion2000SR/Open-Shell-Menu/commit/41be23478ded93050a670d0694f5e6b352f04707) Test precise stale LegionShell notification history detection in Windows CI
- 2026-12-13 · [b42ad6e46](https://github.com/legion2000SR/Open-Shell-Menu/commit/b42ad6e466ea70e22190bf666c1ed6cfffd66fa9) Add pure Windows 11 legacy tray-history cleanup regression command
- 2026-12-13 · [a9b99ef21](https://github.com/legion2000SR/Open-Shell-Menu/commit/a9b99ef21029030b71cee8e983b625a1704d3b95) Clean stale LegionShell rollback-icon history before registering current tray icons
- 2026-12-13 · [f66c79a6a](https://github.com/legion2000SR/Open-Shell-Menu/commit/f66c79a6aa5cea13f14293a984c49f9fd3a4212c) Remove only stale LegionShell MSI rollback tray entries with per-user JSON backup
- 2026-12-13 · [3f291bc20](https://github.com/legion2000SR/Open-Shell-Menu/commit/3f291bc203180a05ec662e3de2650e04318012f9) Document safer Explorer shutdown sequencing for LegionShell MSI upgrade
- 2026-12-13 · [67f39e5b1](https://github.com/legion2000SR/Open-Shell-Menu/commit/67f39e5b11e8b9d1959e2f1e4d2925fd48067f0f) Document safe Explorer Files in Use handling during LegionShell MSI upgrades
- 2026-12-13 · [3a965ee92](https://github.com/legion2000SR/Open-Shell-Menu/commit/3a965ee9213f163138e7ad979e2ed82dd7cc5abc) Fix MSI schema query PowerShell quoting in Explorer shutdown sequencing regression
- 2026-12-13 · [4b045529e](https://github.com/legion2000SR/Open-Shell-Menu/commit/4b045529e0e534a04e0cb343f9f95ef0eb53d076) Verify installer shuts down LegionShell before MSI checks Explorer file locks
- 2026-12-13 · [6a799e826](https://github.com/legion2000SR/Open-Shell-Menu/commit/6a799e826fcad6247b4afd9e6708981a23fec44d) Guard installer registry path bounds before quoting and launching StartMenu -exit
- 2026-12-13 · [0e7656044](https://github.com/legion2000SR/Open-Shell-Menu/commit/0e7656044737c87e59ccccc4e84c59475da52dcd) Correct quoted argv\[0\] for safe Windows SetupHelper start-menu shutdown
- 2026-12-13 · [ace1a0449](https://github.com/legion2000SR/Open-Shell-Menu/commit/ace1a04492e13bb2b27ebd38bea9aefe140686af) Wait for real Start-menu process to exit before MSI validates Explorer file locks
- 2026-12-13 · [7783b7da6](https://github.com/legion2000SR/Open-Shell-Menu/commit/7783b7da6c60764457be89e20e4c8f9571d74821) Fix CS1513: move installer shutdown regression method out of tray constructor
- 2026-12-13 · [f4bfda1e0](https://github.com/legion2000SR/Open-Shell-Menu/commit/f4bfda1e025d067dd83cc421c4a5f2d155a7d98f) Document LegionShell CPU Temp and GPU Temp taskbar Settings labels in main README
- 2026-12-13 · [232fc1475](https://github.com/legion2000SR/Open-Shell-Menu/commit/232fc1475f34d1453cf64ffae6589bbd5388f01d) Document upcoming CPU Temp/GPU Temp Windows 11 tray Settings identity fix
- 2026-12-13 · [98a7a400c](https://github.com/legion2000SR/Open-Shell-Menu/commit/98a7a400c9a59d422946655c4477a74a33eb1d9b) Document CPU Temp/GPU Temp identities, stale .rbf registry cache and safe tray refresh
- 2026-12-13 · [74c5eab05](https://github.com/legion2000SR/Open-Shell-Menu/commit/74c5eab05408882a9f1ca5440f05bc23b63e5a4c) Test stable CPU/GPU tray labels, LegionShell metadata and graceful upgrade shutdown on Windows
- 2026-12-13 · [449ec11ab](https://github.com/legion2000SR/Open-Shell-Menu/commit/449ec11abbb0964b97c43eaf7f7c8f14006d5a28) Add STA WinForms regression for graceful sensor tray shutdown during MSI upgrade
- 2026-12-13 · [6f58c3fb3](https://github.com/legion2000SR/Open-Shell-Menu/commit/6f58c3fb34c08e01e646b2158a8d3895e8a98fd0) Expose one-shot installer stop-signal regression without reading hardware
- 2026-12-13 · [bff9a7d37](https://github.com/legion2000SR/Open-Shell-Menu/commit/bff9a7d37040925bb07a69e23ac9cec0015a906d) Stop LegionShell temperature helper gracefully before MSI upgrade replaces live EXE
- 2026-12-13 · [d91cc6cd8](https://github.com/legion2000SR/Open-Shell-Menu/commit/d91cc6cd8343c05b30e7a50f7d4be0c257ecd042) Enable graceful installer shutdown of elevated tray helper to avoid .rbf rollback app names
- 2026-12-13 · [bfe3e153e](https://github.com/legion2000SR/Open-Shell-Menu/commit/bfe3e153e99ddb7826b8bbe24facbad3743ffb47) Give LegionShell sensor helper stable Windows version-resource identity
- 2026-12-13 · [dcb9a33fc](https://github.com/legion2000SR/Open-Shell-Menu/commit/dcb9a33fcc32ca9b1703d167d1658b77bcf38ce7) Register LegionShell tray icons as CPU Temp and GPU Temp before sensor tooltips
- 2026-12-13 · [e0cc9e109](https://github.com/legion2000SR/Open-Shell-Menu/commit/e0cc9e1099b56031e0020f195a4227a78b2b76b9) Sync published LegionShell v0.0.5 release notes to GitHub with PawnIO details \[sync-release:v0.0.5\]
- 2026-12-13 · [b5572e7bc](https://github.com/legion2000SR/Open-Shell-Menu/commit/b5572e7bcefd4a93ca432384c014530b739634cf) Update LegionShell v0.0.5 release notes including CPU GPU tray monitoring and optional PawnIO \[skip ci\]
- 2026-12-13 · [ff610ad22](https://github.com/legion2000SR/Open-Shell-Menu/commit/ff610ad22de66be046205cd64d5550952ae05481) Add one-time verified sync for published LegionShell v0.0.5 release notes \[skip ci\]
- 2026-12-13 · [143a34137](https://github.com/legion2000SR/Open-Shell-Menu/commit/143a34137e5e99153a8117375a99199cc476a590) Mark LegionShell v0.0.5 published and document included CPU/GPU and optional PawnIO features \[skip ci\]
- 2026-12-13 · [42c8baf0a](https://github.com/legion2000SR/Open-Shell-Menu/commit/42c8baf0ad7a8953099517fb213d5d92ff2095d2) Document published v0.0.4 and staged LegionShell v0.0.5 release in changelog \[skip ci\]

## v0.0.5

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/e1348477a1ee063fab733f93aa8c1ba5b99ec482) · 34 commits

- [#28](https://github.com/legion2000SR/Open-Shell-Menu/pull/28) Fix missing System Information: TrayTemps-style Show Window, STA and searchable launcher
- [#29](https://github.com/legion2000SR/Open-Shell-Menu/pull/29) Fix System Information stuck collecting hardware details with bounded WMI workers
- [#30](https://github.com/legion2000SR/Open-Shell-Menu/pull/30) Fix stale System Information helper from repeated 0.0.5 MSI builds
- [#31](https://github.com/legion2000SR/Open-Shell-Menu/pull/31) Fix stale sensor helper: unique numeric MSI builds and installed-binary verification
- [#33](https://github.com/legion2000SR/Open-Shell-Menu/pull/33) Use L2K GitHub Releases for the in-app update checker
- [#36](https://github.com/legion2000SR/Open-Shell-Menu/pull/36) Combine L2K updater, multi-GPU Overview and tray icon recovery in one installer
- [#37](https://github.com/legion2000SR/Open-Shell-Menu/pull/37) Integrate Windows 11 Explorer restart recovery after L2K master merge
- [#38](https://github.com/legion2000SR/Open-Shell-Menu/pull/38) Rebrand Open-Shell L2K fork to LegionShell with new shield icon and heritage credits

- 2026-12-13 · [e1348477a](https://github.com/legion2000SR/Open-Shell-Menu/commit/e1348477a1ee063fab733f93aa8c1ba5b99ec482) Release LegionShell v0.0.5 after Windows CI \[publish:legionshell-v0.0.5\]
- 2026-12-13 · [df7ba953a](https://github.com/legion2000SR/Open-Shell-Menu/commit/df7ba953acaaecd680bfc55e588f1baa0b534dd6) LegionShell: rebrand UI, installer and icons while preserving Open-Shell heritage (#38)
- 2026-12-13 · [8df502ab9](https://github.com/legion2000SR/Open-Shell-Menu/commit/8df502ab9dd7613799a924c170be48125bcee310) Update L2K README for merged update checker, System Information first-click and Explorer recovery
- 2026-12-13 · [7748ae156](https://github.com/legion2000SR/Open-Shell-Menu/commit/7748ae15618be2a5fa54f896707765f7a5a8f6a4) Integrate Windows 11 Explorer restart and hook recovery (#37)
- 2026-12-13 · [fffb2d47c](https://github.com/legion2000SR/Open-Shell-Menu/commit/fffb2d47c3e623baf10b5eca38ba293789037c0d) Merge L2K Windows 11 System Information, tray recovery and updater integration (#36)
- 2026-12-12 · [20544f790](https://github.com/legion2000SR/Open-Shell-Menu/commit/20544f790294d0897bb3b8e4608d8dfa86b959f0) Use L2K GitHub Releases for the in-app update checker (#33)
- 2026-12-12 · [6ac638a02](https://github.com/legion2000SR/Open-Shell-Menu/commit/6ac638a024075df54005975ef48cc5b7532f01ee) Fix System Information close and first-show activation
- 2026-12-12 · [319083ced](https://github.com/legion2000SR/Open-Shell-Menu/commit/319083ced25c10b082587ffd4f9b85ce84c7e912) Fix stale system info helper via unique numeric installer versions (#31)
- 2026-12-12 · [c7c07547e](https://github.com/legion2000SR/Open-Shell-Menu/commit/c7c07547e9fbcc8ba005bb03ab75599e99ebd9aa) docs: explain stale System Information helper and unique CI MSI version upgrades
- 2026-12-12 · [78291fb54](https://github.com/legion2000SR/Open-Shell-Menu/commit/78291fb5466185a42b8051c06b8b3ac41c5cbcae) docs: explain stale System Information helper and unique CI MSI version upgrades
- 2026-12-12 · [449c84904](https://github.com/legion2000SR/Open-Shell-Menu/commit/449c849046e98cf8185bb13c573e0ef207ea1c91) build: embed unique CI build identity into bundled temperature helper
- 2026-12-12 · [889d5cf27](https://github.com/legion2000SR/Open-Shell-Menu/commit/889d5cf27344be964e221932b95ac188d2eb5ee7) diag: show actual bundled helper build and running path in System Information
- 2026-12-12 · [36f63196b](https://github.com/legion2000SR/Open-Shell-Menu/commit/36f63196b9756b869c06e6817c1d4912ba7caf2a) ci: verify unique numeric MSI version and installed sensor-host binary hash
- 2026-12-12 · [a76d3b178](https://github.com/legion2000SR/Open-Shell-Menu/commit/a76d3b178165d7b1e38cb673f8c7df36186b58b8) fix: give each development MSI a unique monotonically increasing numeric ProductVersion
- 2026-12-12 · [f52383f89](https://github.com/legion2000SR/Open-Shell-Menu/commit/f52383f89e00d62a25c932b4d71e1f3b6dd5b15d) Prevent System Information hangs with bounded isolated WMI probes (#29)
- 2026-12-12 · [ba74c5e9a](https://github.com/legion2000SR/Open-Shell-Menu/commit/ba74c5e9ab6610fd6651fa6b32cc01c0727df4e4) test: verify worker JSON round trip and treat empty WMI results as unavailable
- 2026-12-12 · [0345f48f2](https://github.com/legion2000SR/Open-Shell-Menu/commit/0345f48f21a004b6e2f32c79cb382efbb172e519) docs: describe bounded WMI system info queries and regression tests
- 2026-12-12 · [a6414723d](https://github.com/legion2000SR/Open-Shell-Menu/commit/a6414723d362480ce090f2e3e250dc80b7249579) docs: describe bounded WMI system info queries and regression tests
- 2026-12-12 · [e87e8bb61](https://github.com/legion2000SR/Open-Shell-Menu/commit/e87e8bb61954b6ddd8384ee59d4b8718ca1af7c8) fix: keep WMI concurrency limiter valid while cancelled child tasks unwind
- 2026-12-12 · [b7752a6ac](https://github.com/legion2000SR/Open-Shell-Menu/commit/b7752a6aca0444e26b2579f8350b1e1f6315109e) ci: simulate hung WMI provider and assert bounded completion for staged and installed helpers
- 2026-12-12 · [4493779f6](https://github.com/legion2000SR/Open-Shell-Menu/commit/4493779f6c28b7573da9cf37b08eb3c6b142f224) test: add isolated WMI probe entry point and simulated-hang timeout verification
- 2026-12-12 · [91c7aee59](https://github.com/legion2000SR/Open-Shell-Menu/commit/91c7aee591c1e07b43e89798e482d2919d24c9c2) fix: show baseline immediately and isolate each WMI hardware query in bounded worker process
- 2026-12-12 · [53d54518d](https://github.com/legion2000SR/Open-Shell-Menu/commit/53d54518ddc8cc850777583b4b4e0c9ca921dcee) Fix System Information visibility and add TrayTemps-style Show Window (#28)
- 2026-12-12 · [1707ed863](https://github.com/legion2000SR/Open-Shell-Menu/commit/1707ed863f91c45d95d39b09578eaaea9dad2083) ci: test real installed sensor window and searchable shortcut on PRs and master
- 2026-12-12 · [c51bea42f](https://github.com/legion2000SR/Open-Shell-Menu/commit/c51bea42fa901742b718cc2f690303f9eccfccee) docs: record TrayTemps-style Show Window and tray double-click workflow
- 2026-12-12 · [daaaf6634](https://github.com/legion2000SR/Open-Shell-Menu/commit/daaaf663410c361864aac3602b1aabd3603c80fc) docs: explain Show Window and double-click behavior based on TrayTemps reference
- 2026-12-12 · [8ecf5e55a](https://github.com/legion2000SR/Open-Shell-Menu/commit/8ecf5e55a9f33c10a5d8bc4529c335980270e8d0) fix: restore and activate real hardware-information window like a desktop app
- 2026-12-12 · [fcca4d8bf](https://github.com/legion2000SR/Open-Shell-Menu/commit/fcca4d8bfb1bf105a40f4d98e3f0b546ad58c252) fix: TrayTemps-style Show Window and double-click hardware viewer, test both menu commands
- 2026-12-12 · [45fb8c00e](https://github.com/legion2000SR/Open-Shell-Menu/commit/45fb8c00ebcdd095c0b47c3258963b6298403a9a) docs: record UI-thread fix, reliable System Information shortcut and stronger CI test
- 2026-12-12 · [4f423de99](https://github.com/legion2000SR/Open-Shell-Menu/commit/4f423de9906cacb413e666227844744b713a36e4) docs: distinguish actual Open-Shell tray icons and show searchable hardware-information shortcut
- 2026-12-12 · [42b80c085](https://github.com/legion2000SR/Open-Shell-Menu/commit/42b80c085a8d17159b483d13dd9b1d7080da020b) ci: verify UI click opens System Information and x64 MSI ships searchable shortcut
- 2026-12-12 · [304e8e362](https://github.com/legion2000SR/Open-Shell-Menu/commit/304e8e362184612226d2d86f8fb1235f9b2f9e45) installer: add Windows Start-menu System Information shortcut for x64
- 2026-12-12 · [b0d0b6220](https://github.com/legion2000SR/Open-Shell-Menu/commit/b0d0b6220421277bc28a14a993e4fe1e767ab072) fix: run temperature tray on STA and test real System Information click
- 2026-12-12 · [16ad49b7e](https://github.com/legion2000SR/Open-Shell-Menu/commit/16ad49b7ef38bf937ae58afaa9fd94f30ee469b8) test: click System Information in actual tray menu and require window to open

## v0.0.4

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/d5c82ea9dc877c1ca3e161b453f0cf56fb62541d) · 8 commits

- [#27](https://github.com/legion2000SR/Open-Shell-Menu/pull/27) Make L2K System Information reachable and verify the actual tray menus

- 2026-12-12 · [d5c82ea9d](https://github.com/legion2000SR/Open-Shell-Menu/commit/d5c82ea9dc877c1ca3e161b453f0cf56fb62541d) Make System Information reliably accessible and test the packaged tray menus (#27)
- 2026-12-12 · [d55ec61bd](https://github.com/legion2000SR/Open-Shell-Menu/commit/d55ec61bd8a7e816bef8e0babc8fa2ca613f06ef) docs: record System Information reachability fix and new CI check
- 2026-12-12 · [7128bdd7c](https://github.com/legion2000SR/Open-Shell-Menu/commit/7128bdd7c6380c7f8d3eb56a4d163d1acbcdcac6) docs: provide alternate System Information launcher and stale tray-helper diagnosis
- 2026-12-12 · [3dd7178d6](https://github.com/legion2000SR/Open-Shell-Menu/commit/3dd7178d690c4c5f2c1f72cd31d4de485410b606) ci: fail build unless packaged tray helper exposes System Information on both icons
- 2026-12-12 · [004379717](https://github.com/legion2000SR/Open-Shell-Menu/commit/0043797174e4173ffa5a03e2497587b56c972ce8) feat: add Start-button System Information fallback to reach L2K viewer
- 2026-12-12 · [532415261](https://github.com/legion2000SR/Open-Shell-Menu/commit/532415261b4d30e6a0aaece7125b904fe58d8a7e) feat: allow standalone system-information window without sensor tray
- 2026-12-12 · [37a12d38b](https://github.com/legion2000SR/Open-Shell-Menu/commit/37a12d38bcf0256a08911fadb7c79f932ae16c16) feat: launch System Information directly and verify tray context entries
- 2026-12-12 · [816a0f4c7](https://github.com/legion2000SR/Open-Shell-Menu/commit/816a0f4c797683a6f8b0c0da4adbb18199a07d48) test: verify System Information is attached to both actual tray-icon menus

## v0.0.3

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/1d97cf6ca69e8b3f5ef0941964a40e65667217e4) · 3 commits

- [#26](https://github.com/legion2000SR/Open-Shell-Menu/pull/26) Prepare L2K v0.0.3 maintenance installer release

- 2026-12-12 · [1d97cf6ca](https://github.com/legion2000SR/Open-Shell-Menu/commit/1d97cf6ca69e8b3f5ef0941964a40e65667217e4) Prepare v0.0.3 maintenance release notes (#26)
- 2026-12-12 · [e9945c879](https://github.com/legion2000SR/Open-Shell-Menu/commit/e9945c879505eee48f10dc0fb79721f1482535e8) docs: add transparent v0.0.3 maintenance-release changelog entry
- 2026-12-12 · [b5ea8db17](https://github.com/legion2000SR/Open-Shell-Menu/commit/b5ea8db1733e2951022b35039c9d1871ccb148db) docs: prepare v0.0.3 maintenance-release notes without duplicating feature claims

## v0.0.2

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/bd3d63b11eaf57d259c01b74ee083fde2cd83917) · 27 commits

- [#21](https://github.com/legion2000SR/Open-Shell-Menu/pull/21) Add native System Information window to temperature tray menu
- [#22](https://github.com/legion2000SR/Open-Shell-Menu/pull/22) Run Windows build automatically on master merges
- [#23](https://github.com/legion2000SR/Open-Shell-Menu/pull/23) Add Run, Task Manager, Command Prompt and PowerShell to Start context menu
- [#24](https://github.com/legion2000SR/Open-Shell-Menu/pull/24) Fix setup 'Failed to extract setup file' by using writable user TEMP
- [#25](https://github.com/legion2000SR/Open-Shell-Menu/pull/25) Credit L2K Fork GitHub and features on installer licence screen

- 2026-12-11 · [bd3d63b11](https://github.com/legion2000SR/Open-Shell-Menu/commit/bd3d63b11eaf57d259c01b74ee083fde2cd83917) Merge L2K fork attribution into installer licence (#25)
- 2026-12-11 · [693170567](https://github.com/legion2000SR/Open-Shell-Menu/commit/693170567643b111c86b3edddfce6d8b6fa6dde3) docs: record installer L2K licence-screen attribution
- 2026-12-11 · [8227e3a4c](https://github.com/legion2000SR/Open-Shell-Menu/commit/8227e3a4cb75df8dca5a3fc9dfefc75245059b8f) ci: preserve MSI SQL identifier quoting for license content check
- 2026-12-11 · [9140cc314](https://github.com/legion2000SR/Open-Shell-Menu/commit/9140cc3149159cdcf737055f62ed2a2d6913523e) ci: verify compiled MSI EULA includes L2K GitHub and existing terms
- 2026-12-11 · [eaa7c9e96](https://github.com/legion2000SR/Open-Shell-Menu/commit/eaa7c9e96a205bd1fbfe19663337bf82d2783e30) docs: mirror L2K fork attribution in English licence HTML
- 2026-12-11 · [62f39543c](https://github.com/legion2000SR/Open-Shell-Menu/commit/62f39543cd3b3a8dd4730a4881b6e0d49a465ddf) installer: credit L2K fork GitHub and improvements on EULA screen
- 2026-12-11 · [636f84694](https://github.com/legion2000SR/Open-Shell-Menu/commit/636f84694bfdf2220f1ac488b773fd2b586360e0) Fix setup MSI extraction for standard Windows users (#24)
- 2026-12-11 · [98cc8d739](https://github.com/legion2000SR/Open-Shell-Menu/commit/98cc8d7393dd8a014078caa99d227df9d3c82ecd) docs: record fix for non-admin MSI extraction in ProgramData
- 2026-12-11 · [521927dda](https://github.com/legion2000SR/Open-Shell-Menu/commit/521927ddae0f9ae3186dd4553f2fe75a5eb74a03) ci: test real installer extraction into user temp without running MSI
- 2026-12-11 · [ec18cddeb](https://github.com/legion2000SR/Open-Shell-Menu/commit/ec18cddebf9a7c5598a5220fccdf805802c8a26f) fix: validate CloseHandle and clean up truncated MSI
- 2026-12-11 · [62619f4d3](https://github.com/legion2000SR/Open-Shell-Menu/commit/62619f4d39c526290c4eea0b12ae1d3ffec24d68) fix: detect partial MSI writes and remove incomplete extraction
- 2026-12-11 · [4566c51c0](https://github.com/legion2000SR/Open-Shell-Menu/commit/4566c51c02bde7eb70044f40915d3e5585322c5b) fix: extract installer MSI into unique per-user temporary path
- 2026-12-11 · [87be6b802](https://github.com/legion2000SR/Open-Shell-Menu/commit/87be6b8029e12ff7865e112e79ac48fff85468b0) Merge Start-button right-click Run, CMD and PowerShell actions (#23)
- 2026-12-11 · [39825f2e1](https://github.com/legion2000SR/Open-Shell-Menu/commit/39825f2e1206e8ed4f9d2f4646e473db333415b8) docs: describe Start-button quick tools and administrator prompts
- 2026-12-11 · [0e58a7a62](https://github.com/legion2000SR/Open-Shell-Menu/commit/0e58a7a623e52f3399aedb6a1f38da97a4e3b20f) docs: describe Start-button quick tools and administrator prompts
- 2026-12-11 · [edc625fd3](https://github.com/legion2000SR/Open-Shell-Menu/commit/edc625fd3de41fda3ddf7ae786de7fb87ba8bc8e) feat: add Run Task Manager Command Prompt and PowerShell to Start context menu
- 2026-12-11 · [3284f290a](https://github.com/legion2000SR/Open-Shell-Menu/commit/3284f290a6dff5a9e8f616d12a72f01d4ba5c7dc) CI: validate every merged master commit (#22)
- 2026-12-11 · [708a435ca](https://github.com/legion2000SR/Open-Shell-Menu/commit/708a435caa2f988d88c0a9c7cd56e089b5b6f811) ci: build merged commits on master automatically
- 2026-12-11 · [8f356cfa2](https://github.com/legion2000SR/Open-Shell-Menu/commit/8f356cfa2868868c1979556e46aa0e11c58b4c48) Merge tray System Information hardware view (#21)
- 2026-12-11 · [516b021d6](https://github.com/legion2000SR/Open-Shell-Menu/commit/516b021d6d4dd42cd46fc5869bed8df2c2774f93) fix: align WMI package with LibreHardwareMonitor transitive dependency
- 2026-12-11 · [337a68a6a](https://github.com/legion2000SR/Open-Shell-Menu/commit/337a68a6a5dde399f1fc5825bffe7a8ee708e416) ci: build temperature monitor and performance tool PR changes
- 2026-12-11 · [91ee0684e](https://github.com/legion2000SR/Open-Shell-Menu/commit/91ee0684e7d480d3760bd44cec393847a948f932) docs: document tray System Information window, privacy and limits
- 2026-12-11 · [bacfdd0d8](https://github.com/legion2000SR/Open-Shell-Menu/commit/bacfdd0d86db35890256924745efb2dac27ca255) build: add Windows Management Instrumentation dependency to native sensor host
- 2026-12-11 · [28c0011e0](https://github.com/legion2000SR/Open-Shell-Menu/commit/28c0011e0faeefa1295ebedda0cc002f96a0858f) feat: open hardware information window from CPU and GPU tray context menus
- 2026-12-11 · [86d89349b](https://github.com/legion2000SR/Open-Shell-Menu/commit/86d89349b3638540d4a8498f5f121ec4d07fe92e) fix: normalize WMI property descriptor tuple arities
- 2026-12-11 · [2ba066d57](https://github.com/legion2000SR/Open-Shell-Menu/commit/2ba066d5781796ba15e6ed94c2f9bccc29f57900) feat: add on-demand native L2K hardware inventory window
- 2026-12-11 · [65c22ccfa](https://github.com/legion2000SR/Open-Shell-Menu/commit/65c22ccfa9dba637bceba8e11277d5ba23824cfa) docs: spotlight measured search optimisation and performance limits in v0.0.1 notes

## v0.0.1

[Source at this point](https://github.com/legion2000SR/Open-Shell-Menu/tree/b4de41f465851f47b23bec98b6cc5355611472df) · 214 commits

- [#5](https://github.com/legion2000SR/Open-Shell-Menu/pull/5) Avoid duplicate secondary taskbar hooks on Windows 11 multi-monitor setups
- [#10](https://github.com/legion2000SR/Open-Shell-Menu/pull/10) CI validation: Windows 11 taskbar, monitor recovery and mixed-DPI changes
- [#11](https://github.com/legion2000SR/Open-Shell-Menu/pull/11) Merge validated Windows 11 build and CI fixes
- [#12](https://github.com/legion2000SR/Open-Shell-Menu/pull/12) Add Windows 11 validation documentation
- [#13](https://github.com/legion2000SR/Open-Shell-Menu/pull/13) Harden Start Menu process inspection
- [#14](https://github.com/legion2000SR/Open-Shell-Menu/pull/14) Harden Start button bitmap resource handling
- [#15](https://github.com/legion2000SR/Open-Shell-Menu/pull/15) Harden taskbar process validation
- [#18](https://github.com/legion2000SR/Open-Shell-Menu/pull/18) Integrate CPU/GPU temperature monitoring, Windows 11 fixes and changelog
- [#19](https://github.com/legion2000SR/Open-Shell-Menu/pull/19) Windows 11 search optimisation and repeatable latency/memory benchmark
- [#20](https://github.com/legion2000SR/Open-Shell-Menu/pull/20) Brand first v0.0.1 L2K Fork installer and Windows application

- 2026-12-11 · [b4de41f46](https://github.com/legion2000SR/Open-Shell-Menu/commit/b4de41f465851f47b23bec98b6cc5355611472df) Merge L2K Fork branding into first v0.0.1 release (#20)
- 2026-12-11 · [3dcd7dea2](https://github.com/legion2000SR/Open-Shell-Menu/commit/3dcd7dea2cd25e2c0928c4c4cb070fdce494f5af) docs: include branded installer and fork identity in v0.0.1 notes
- 2026-12-11 · [3c8933056](https://github.com/legion2000SR/Open-Shell-Menu/commit/3c893305612c10d12d3f7e3eddb0689b304d0f16) brand: point Settings homepage to L2K fork GitHub
- 2026-12-11 · [d3aaae720](https://github.com/legion2000SR/Open-Shell-Menu/commit/d3aaae720c69334e4b9074abe9fdcac7d28e4394) brand: use L2K identity in Src/Setup/en-US/en-US.txt
- 2026-12-11 · [961c976db](https://github.com/legion2000SR/Open-Shell-Menu/commit/961c976db8e9cf7cce2d764c2760542b94deb1a8) brand: use L2K identity in Src/Setup/en-US/en-US.rc
- 2026-12-11 · [b077048cc](https://github.com/legion2000SR/Open-Shell-Menu/commit/b077048cc282c0c290b2932e8618e217b770a0a8) brand: use L2K identity in Src/StartMenu/StartMenuHelper/StartMenuHelper.rc
- 2026-12-11 · [890f74d8b](https://github.com/legion2000SR/Open-Shell-Menu/commit/890f74d8b9b58d8f1d4fe589e3311b94a333fb48) brand: use L2K identity in Src/Setup/Utility/Utility.rc
- 2026-12-11 · [d41bfd85e](https://github.com/legion2000SR/Open-Shell-Menu/commit/d41bfd85ebbe211ece22b0c5934a4476c08cd248) brand: identify L2K fork in Src/Setup/SetupHelper/SetupHelper.rc
- 2026-12-11 · [4a033bb1e](https://github.com/legion2000SR/Open-Shell-Menu/commit/4a033bb1e6bdd71588dcb2bac890d926cebca82d) brand: identify L2K fork in Src/ClassicIE/ClassicIEDLL/ClassicIEDLL.rc
- 2026-12-11 · [3aef78f74](https://github.com/legion2000SR/Open-Shell-Menu/commit/3aef78f7409e63c0ad111a385f9b548c1b61d540) brand: identify L2K fork in Src/ClassicIE/ClassicIE.rc
- 2026-12-11 · [8de44e4c7](https://github.com/legion2000SR/Open-Shell-Menu/commit/8de44e4c7f58e57b0e27f7a721328f3f89850099) brand: identify L2K fork in Src/ClassicExplorer/ClassicExplorerSettings/ClassicExplorerSettings.rc
- 2026-12-11 · [0bddfcc96](https://github.com/legion2000SR/Open-Shell-Menu/commit/0bddfcc961fddbe85b5ee04125218a09939d5d9d) brand: identify L2K fork in Src/ClassicExplorer/ClassicExplorer.rc
- 2026-12-11 · [dc21b01a8](https://github.com/legion2000SR/Open-Shell-Menu/commit/dc21b01a882ab42ee01b8a4f1826c29f80ecf010) brand: identify L2K fork in Src/Lib/Lib.rc
- 2026-12-11 · [c1dfb4157](https://github.com/legion2000SR/Open-Shell-Menu/commit/c1dfb4157e6bd5b5eb87e7c5d7ef719063fdf06f) brand: identify L2K fork in Src/StartMenu/StartMenu.rc
- 2026-12-11 · [9c8ab4b41](https://github.com/legion2000SR/Open-Shell-Menu/commit/9c8ab4b41588789b85da162a5537d2ca2ddc069b) brand: identify L2K fork in Src/StartMenu/StartMenuDLL/StartMenuDLL.rc
- 2026-12-11 · [aa647bcdb](https://github.com/legion2000SR/Open-Shell-Menu/commit/aa647bcdb492b55a862edb7485cecd9fbbbf93a7) brand: identify L2K fork in Src/Setup/Setup.wxs
- 2026-12-11 · [d0590e4f2](https://github.com/legion2000SR/Open-Shell-Menu/commit/d0590e4f259316b32ed8c61747bdc96371ee2d4b) brand: identify L2K fork in Src/Setup/Setup.rc
- 2026-12-11 · [28f5acc8a](https://github.com/legion2000SR/Open-Shell-Menu/commit/28f5acc8adf8590e5629529979fbd691e44744be) docs: expand detailed L2K versus upstream feature and implementation comparison
- 2026-12-11 · [05e74b7ce](https://github.com/legion2000SR/Open-Shell-Menu/commit/05e74b7ce7aafb1b0f5972e6a3f825615ef34fa5) docs: add first L2K preview to changelog
- 2026-12-11 · [8a824e3b0](https://github.com/legion2000SR/Open-Shell-Menu/commit/8a824e3b03af4906c89bea8f6a499b7c6bb2df82) docs: point README to first L2K preview release
- 2026-12-11 · [b1639a8d4](https://github.com/legion2000SR/Open-Shell-Menu/commit/b1639a8d4356d87b5abcbfa2c15b072b6acc1bb0) docs: prepare first L2K preview release notes and upstream comparison
- 2026-12-11 · [e35174f85](https://github.com/legion2000SR/Open-Shell-Menu/commit/e35174f85b4b42de89e1794eaa74249fddec77bc) Merge Windows 11 search optimisation and benchmarking (#19)
- 2026-12-11 · [8d6fc3fa9](https://github.com/legion2000SR/Open-Shell-Menu/commit/8d6fc3fa953b089f419966a9d851f05c1cbc68dc) fix: escape interpolated trial counter in PowerShell benchmark errors
- 2026-12-11 · [3fb783253](https://github.com/legion2000SR/Open-Shell-Menu/commit/3fb7832533741ea0d234da5ba481d6fc57dc2625) ci: validate performance benchmark script syntax on Windows builds
- 2026-12-11 · [5633e47da](https://github.com/legion2000SR/Open-Shell-Menu/commit/5633e47da34b625eed2ec718a12de618fcd4df7c) docs: document repeatable Windows 11 latency and memory A/B testing
- 2026-12-11 · [09d6759e3](https://github.com/legion2000SR/Open-Shell-Menu/commit/09d6759e31af31feab1ac43cc1bd7263c93e0da2) test: add interactive Windows menu latency and memory benchmark
- 2026-12-11 · [49342d84e](https://github.com/legion2000SR/Open-Shell-Menu/commit/49342d84e77dfb6f9fbbb376f8ed0523cbf27919) perf: skip unnecessary sorts of already ordered Start menu search lists
- 2026-12-11 · [9573e49d5](https://github.com/legion2000SR/Open-Shell-Menu/commit/9573e49d5a58ddf77d01bfdffb74ccd09cdf80f3) ui: rename Windows 10 Settings tab to Windows 11 Settings
- 2026-12-11 · [1588a7b41](https://github.com/legion2000SR/Open-Shell-Menu/commit/1588a7b41d60af40bc865d59bbb7744d1fc3c98b) docs: keep L2K Fork README focused on current features
- 2026-12-11 · [38eba4084](https://github.com/legion2000SR/Open-Shell-Menu/commit/38eba4084506f1ee8d87f4391b0b9fa62342b2c3) docs: brand README as Open-Shell L2K Fork
- 2026-12-11 · [429947791](https://github.com/legion2000SR/Open-Shell-Menu/commit/4299477910afb6f54500bbb2e8fae272a5c2bdb3) docs: refresh fork README for merged Windows 11 and temperature monitor features
- 2026-12-11 · [b0617871b](https://github.com/legion2000SR/Open-Shell-Menu/commit/b0617871bfaebee5fc10f953b1c84f8f6c737218) docs: update temperature monitor guide after merge into master
- 2026-12-11 · [f18215f7c](https://github.com/legion2000SR/Open-Shell-Menu/commit/f18215f7c734df2b067e42eb5b5945f2a38e73d7) docs: reflect merged PR #18 status accurately in changelog
- 2026-12-11 · [466152452](https://github.com/legion2000SR/Open-Shell-Menu/commit/4661524524a8f143573bfcefa89aed7ba7312fbb) Merge PR #18: integrate temperature monitoring and Windows 11 updates
- 2026-12-11 · [6719c27b6](https://github.com/legion2000SR/Open-Shell-Menu/commit/6719c27b6ba657df18d1248bb4f9c623022f8dcd) docs: add comprehensive fork changelog for Windows 11 hardening and experimental temperature monitor
- 2026-12-11 · [23ced910a](https://github.com/legion2000SR/Open-Shell-Menu/commit/23ced910a1e1502ebcd73c617c4d8c426ebe035f) fix: open native Settings via existing unelevated StartMenu IPC instead of admin popup
- 2026-12-11 · [54822cfda](https://github.com/legion2000SR/Open-Shell-Menu/commit/54822cfda83fdd24b9195640a2b44225cca8db6e) fix: give CPU, GPU and warning colour previews independent settings-tree palette slots
- 2026-12-11 · [528574ba7](https://github.com/legion2000SR/Open-Shell-Menu/commit/528574ba798e788d58e9a918af25bc6da97e9f42) security: do not spawn elevated StartMenu settings from administrator sensor tray
- 2026-12-11 · [28c8cb593](https://github.com/legion2000SR/Open-Shell-Menu/commit/28c8cb593a14ceebb97eb605c0c21c8c95859938) fix: register elevated per-user logon task with passwordless Windows Task Scheduler COM API
- 2026-12-11 · [4be994733](https://github.com/legion2000SR/Open-Shell-Menu/commit/4be994733de7295f59555e601b25c372aa8e0ea8) docs: explain opt-in elevated sensor sign-in task, security boundaries and disable step
- 2026-12-11 · [6bf062c71](https://github.com/legion2000SR/Open-Shell-Menu/commit/6bf062c71b9ace5eabc173672f7697e7e0a11c18) resources: explain one-time UAC elevation for automatic CPU sensor startup
- 2026-12-11 · [926e3ea51](https://github.com/legion2000SR/Open-Shell-Menu/commit/926e3ea517b8d4107a6b2499d4f921ee2b987adc) resources: add unattended elevated sensor startup label and description
- 2026-12-11 · [afce80e9d](https://github.com/legion2000SR/Open-Shell-Menu/commit/afce80e9df2720c78304ddb419531b23af13949b) settings: add opt-in elevated sensor startup toggle under Temperature Monitor
- 2026-12-11 · [d5d192e0b](https://github.com/legion2000SR/Open-Shell-Menu/commit/d5d192e0be07b3db3560a5c1abc7eb0c151eece7) feat: automatically register elevated logon task after one-time consent in Temperature Monitor settings
- 2026-12-11 · [26da039b9](https://github.com/legion2000SR/Open-Shell-Menu/commit/26da039b979f001fb5aa8895ae93247cc0afdfdf) feat: provide UAC-only scheduled task management and elevated tray takeover startup
- 2026-12-11 · [4ab19633d](https://github.com/legion2000SR/Open-Shell-Menu/commit/4ab19633d4e7f0a8b306318e3752af3c2311d439) settings: track desired and configured elevated sensor start at Windows sign-in
- 2026-12-11 · [2e9aae845](https://github.com/legion2000SR/Open-Shell-Menu/commit/2e9aae845dbd46404f6a10b201af709be706bc9c) feat: add opt-in elevated Windows logon task using installed sensor executable and no extra app
- 2026-12-11 · [abf08ea57](https://github.com/legion2000SR/Open-Shell-Menu/commit/abf08ea570a8f43071bca0e1df32e21d190690ea) docs: document blue CPU and neon green GPU icon defaults
- 2026-12-11 · [f29c8efc4](https://github.com/legion2000SR/Open-Shell-Menu/commit/f29c8efc49b17d38d617268661babfdf38aa8552) sensors: match new blue and neon green per-device icon defaults
- 2026-12-11 · [4cf948452](https://github.com/legion2000SR/Open-Shell-Menu/commit/4cf94845207e3fd91f9939f9667460b1ebf5e9ad) ui: change CPU default to blue and GPU default to neon green in Open-Shell settings
- 2026-12-11 · [6c475f01f](https://github.com/legion2000SR/Open-Shell-Menu/commit/6c475f01fea74789de202ac6d699f04007f4aa99) docs: configure separate CPU/GPU numeral colours in the native Temperature Monitor settings tab
- 2026-12-11 · [31eef7d30](https://github.com/legion2000SR/Open-Shell-Menu/commit/31eef7d3053d751c438a63231be20a8631c28bb6) cleanup: load CPU/GPU numeral colours from native Settings with matching defaults
- 2026-12-11 · [7b092bdc4](https://github.com/legion2000SR/Open-Shell-Menu/commit/7b092bdc483e01a0eff468eceb8f02ae32ea2be5) settings: show per-device numeral colours even in basic Temperature Monitor options
- 2026-12-11 · [28ae73443](https://github.com/legion2000SR/Open-Shell-Menu/commit/28ae73443f03b22933e0ce7b6975b5612541f105) resources: label separate CPU and GPU numeral colours in Temperature Monitor settings
- 2026-12-11 · [ce89c5b54](https://github.com/legion2000SR/Open-Shell-Menu/commit/ce89c5b540f93612920626247eeedb89a5e1eadb) resources: assign CPU and GPU numeral-colour setting labels and tooltips
- 2026-12-11 · [db6885c0a](https://github.com/legion2000SR/Open-Shell-Menu/commit/db6885c0a50ec5ded05e122d55386ab0e84f9b69) settings: add separate CPU and GPU number colour pickers to Temperature Monitor tab
- 2026-12-11 · [46d645160](https://github.com/legion2000SR/Open-Shell-Menu/commit/46d645160dc93c604761234f7521a7dc25b8b51c) ui: remove tray number-colour commands; configure them in native Open-Shell Settings instead
- 2026-12-11 · [402676e7e](https://github.com/legion2000SR/Open-Shell-Menu/commit/402676e7e98740c13ae9c4b3e985936c4b1dba9b) feat: add CPU/GPU numeral colour picker and reset action to tray context menu
- 2026-12-11 · [a3935d407](https://github.com/legion2000SR/Open-Shell-Menu/commit/a3935d407bcf9e802dc9aee4681b3261b188f320) feat: persist independent CPU and GPU tray numeral colours with legacy and default fallbacks
- 2026-12-10 · [a4ef57fd2](https://github.com/legion2000SR/Open-Shell-Menu/commit/a4ef57fd27dfa07a33c030b3b9ed959d9bf02fc5) fix: keep temperature tray startup safe if Windows token elevation lookup fails
- 2026-12-10 · [ac78e213e](https://github.com/legion2000SR/Open-Shell-Menu/commit/ac78e213e951c175f4c0c48d2d4cf8aaca41e2b0) fix: preserve tray icons even if numeric icon rendering fails on unusual Windows DPI or font setup
- 2026-12-10 · [b42924016](https://github.com/legion2000SR/Open-Shell-Menu/commit/b42924016a7b5e6d68a2f971de053eea9336089f) docs: explain transparent numeric tray icons and isolated administrator sensor helper
- 2026-12-10 · [693f0a64e](https://github.com/legion2000SR/Open-Shell-Menu/commit/693f0a64e250c383149259e540662fe4bc888845) ui: render Tray-Temps-style transparent aqua/gold temperature numerals without boxed backgrounds
- 2026-12-10 · [ab6aa3d6b](https://github.com/legion2000SR/Open-Shell-Menu/commit/ab6aa3d6ba6e9ad0c7d8cd5c77dfa573cb59d3fa) settings: persist declined elevated CPU-only monitor offer to avoid repeated UAC prompts
- 2026-12-10 · [f0827204b](https://github.com/legion2000SR/Open-Shell-Menu/commit/f0827204b85d592c4eb58f8944c5d63db2828a9d) feat: offer UAC for isolated temperature helper when PawnIO CPU access requires admin
- 2026-12-10 · [7be94260c](https://github.com/legion2000SR/Open-Shell-Menu/commit/7be94260c05995fdb45e5a0f4a026eb9199974b0) docs: describe deferred one-time PawnIO consent after three missing CPU sensor readings
- 2026-12-10 · [9840c9aae](https://github.com/legion2000SR/Open-Shell-Menu/commit/9840c9aae05b836a3dbc01599273d99221c6c685) fix: format consent dialog and setup result with real newline escapes
- 2026-12-10 · [9a1a106ac](https://github.com/legion2000SR/Open-Shell-Menu/commit/9a1a106ac1cf6deaeb7ad9ecd973ebe9fe8f4b25) fix: offer bundled PawnIO once after confirmed missing CPU sensors without interfering with GPU tray
- 2026-12-10 · [df8c2a743](https://github.com/legion2000SR/Open-Shell-Menu/commit/df8c2a74373369f0a55cc5f91fa4c88a45fa2e04) feat: persist one-time optional PawnIO CPU sensor consent prompt
- 2026-12-10 · [941305076](https://github.com/legion2000SR/Open-Shell-Menu/commit/9413050762cbb380513a46378cf3e18f2f4a5e47) docs: document non-intrusive manual PawnIO consent and tray startup recovery
- 2026-12-10 · [8aa400656](https://github.com/legion2000SR/Open-Shell-Menu/commit/8aa4006569c8a913702b52f90f0506731af356b0) cleanup: remove unused automatic PawnIO prompt preference
- 2026-12-10 · [5894f6040](https://github.com/legion2000SR/Open-Shell-Menu/commit/5894f6040cd3a7fe7eb8ce44bc3ddfc24cea04b5) fix: keep optional driver setup manual and handle its UI errors without terminating tray
- 2026-12-10 · [4428f85a9](https://github.com/legion2000SR/Open-Shell-Menu/commit/4428f85a93fcb007201e24d4aa26684119b1dc46) fix: keep proven GPU tray lifecycle and make optional driver setup user-initiated
- 2026-12-10 · [19a21820d](https://github.com/legion2000SR/Open-Shell-Menu/commit/19a21820de0bb80ead9b5cf14e84b545f35d0750) fix: preserve tray icons across installer upgrades and log tray startup failures
- 2026-12-10 · [513c97e67](https://github.com/legion2000SR/Open-Shell-Menu/commit/513c97e67f8dc43a75cbde843d300e79d81c50c9) fix: normalize PawnIO MSI component source path to standard WiX separators
- 2026-12-10 · [e1f0cccde](https://github.com/legion2000SR/Open-Shell-Menu/commit/e1f0cccdea7aee086e20c587fa2a4e6d2ea39106) docs: explain single-installer optional PawnIO driver consent, licensing, and remaining limits
- 2026-12-10 · [5aa00adcf](https://github.com/legion2000SR/Open-Shell-Menu/commit/5aa00adcfc32e7d60b73dc8e25249eb8da8b4de4) ci: test official driver integrity and staged PawnIO package with sensor host
- 2026-12-10 · [e5b80618c](https://github.com/legion2000SR/Open-Shell-Menu/commit/e5b80618cc49104af35fe2f1f0c7284aa0fce7c6) ci: stage verified official PawnIO installer inside Open-Shell and test packaged payload
- 2026-12-10 · [e0167ffe9](https://github.com/legion2000SR/Open-Shell-Menu/commit/e0167ffe9249ba1a7353ef0bd912fb31416893cd) installer: bundle official PawnIO 2.2.0 driver setup without automatic execution
- 2026-12-10 · [bce274a73](https://github.com/legion2000SR/Open-Shell-Menu/commit/bce274a73cd288d9db88961be7a53abac5afa0d1) feat: run official PawnIO installer only after explicit consent and Windows UAC
- 2026-12-10 · [8ee3f303d](https://github.com/legion2000SR/Open-Shell-Menu/commit/8ee3f303d27dd0ca10550bbb157d0e7c0ad28c9e) feat: offer optional bundled CPU driver after confirmed N/A readings without interrupting GPU
- 2026-12-10 · [fbd0a28ea](https://github.com/legion2000SR/Open-Shell-Menu/commit/fbd0a28ea1968d5a21d71efcbf2383ffe4dba43d) settings: remember declined optional CPU hardware driver consent
- 2026-12-10 · [53f68ebb6](https://github.com/legion2000SR/Open-Shell-Menu/commit/53f68ebb65d9d44d2394b0b654a2168f60f6873c) test: add headless bundled-driver integrity smoke check to sensor host
- 2026-12-10 · [3bed726a4](https://github.com/legion2000SR/Open-Shell-Menu/commit/3bed726a49cb62a93183af3fab8fe1e7a99ef4d9) build: stage pinned official PawnIO release and verify SHA-256 plus Authenticode
- 2026-12-10 · [dc0ba95c7](https://github.com/legion2000SR/Open-Shell-Menu/commit/dc0ba95c743e24a29de8e3502dce07ae01c58e55) feat: verify and optionally install bundled official PawnIO driver with user and UAC consent
- 2026-12-10 · [3ba9d5ead](https://github.com/legion2000SR/Open-Shell-Menu/commit/3ba9d5ead47852f2adfd69df9a1bdd020fd7bcc9) docs: remove unused WMI fallback and document GPU isolation
- 2026-12-10 · [9ea09879d](https://github.com/legion2000SR/Open-Shell-Menu/commit/9ea09879dbedc1561ec618d1738c93adfb42602b) diag: report GPU sensor discovery when temperature is unavailable
- 2026-12-10 · [f6b866a01](https://github.com/legion2000SR/Open-Shell-Menu/commit/f6b866a01b023340cf5c1c4e241abcb2cf72ef25) fix: isolate CPU sensor failures from GPU and remove external-monitor polling
- 2026-12-10 · [6cbe5c515](https://github.com/legion2000SR/Open-Shell-Menu/commit/6cbe5c51522dff942707ae8796eae82ffe4437db) refactor: remove external LibreHardwareMonitor WMI source from integrated monitor
- 2026-12-10 · [3421ee54f](https://github.com/legion2000SR/Open-Shell-Menu/commit/3421ee54fa3bf22be4969a9046dc5b8b0c8b5d34) refactor: remove optional external-monitor WMI dependency
- 2026-12-10 · [30d9cdb86](https://github.com/legion2000SR/Open-Shell-Menu/commit/30d9cdb869dda55aa05ef3ef33a35b78ceb82b36) docs: acknowledge HAWK regression rollback and remaining CPU hardware access limitation
- 2026-12-10 · [0f8b380af](https://github.com/legion2000SR/Open-Shell-Menu/commit/0f8b380af28cee2d07547e4b903f3bc5e6f8fb89) fix: remove forced HAWK driver initialization that caused CPU/GPU N/A
- 2026-12-10 · [4f9846a2b](https://github.com/legion2000SR/Open-Shell-Menu/commit/4f9846a2b8886cc25026bca44c39b866c7caa6cc) fix: restore known-working LibreHardwareMonitor GPU backend after HAWK regression
- 2026-12-10 · [34956fef3](https://github.com/legion2000SR/Open-Shell-Menu/commit/34956fef35cda3b06aee088e8af45ebc80e5714c) docs: document integrated portable sensor backend with no separate desktop install
- 2026-12-10 · [0bf3ecb1d](https://github.com/legion2000SR/Open-Shell-Menu/commit/0bf3ecb1d6f864df612d352ada570090e177c64f) feat: select bundled portable HAWK backend for CPU temperature monitoring
- 2026-12-10 · [228b52206](https://github.com/legion2000SR/Open-Shell-Menu/commit/228b52206b13b86ced56ad603264cdfd48d10138) feat: use bundled HAWK-capable LibreHardwareMonitor preview for self-contained sensor access
- 2026-12-10 · [d51ebc7e2](https://github.com/legion2000SR/Open-Shell-Menu/commit/d51ebc7e2d17dc74f57e776caf5ecac99c8362d4) docs: explain PawnIO CPU prerequisite and optional LibreHardwareMonitor WMI fallback
- 2026-12-10 · [2d549eb00](https://github.com/legion2000SR/Open-Shell-Menu/commit/2d549eb00f606ea3a998bef341eb985638305038) perf: log WMI CPU fallback source only once per activation
- 2026-12-10 · [31ddef430](https://github.com/legion2000SR/Open-Shell-Menu/commit/31ddef4303f9237568f77a86b3b81907bb4c975e) fix: use published LibreHardwareMonitor WMI CPU data before reporting N/A
- 2026-12-10 · [76801d204](https://github.com/legion2000SR/Open-Shell-Menu/commit/76801d2041372b3e6d096565a4bff2740902bbea) fix: read actual CPU temperatures from LibreHardwareMonitor WMI when direct sensors unavailable
- 2026-12-10 · [c0942f5ff](https://github.com/legion2000SR/Open-Shell-Menu/commit/c0942f5ff92a20b50e952a669a2593a6c2e63a22) build: include Windows WMI support for optional LibreHardwareMonitor CPU fallback
- 2026-12-10 · [c42132e01](https://github.com/legion2000SR/Open-Shell-Menu/commit/c42132e0155cf183d99d5e82910d059224ed830f) docs: clarify full tray hiding and re-enable paths
- 2026-12-10 · [79b6c5557](https://github.com/legion2000SR/Open-Shell-Menu/commit/79b6c5557d81ae3f23ca2777ce6456041e1f084f) fix: make Start-button temperature toggle re-enable from current registry state
- 2026-12-10 · [a50f8297d](https://github.com/legion2000SR/Open-Shell-Menu/commit/a50f8297d43ee28563978e015e29729a65ab44e9) fix: hide all temperature tray icons when disabled; re-enable via Open-Shell settings
- 2026-12-10 · [083f4538f](https://github.com/legion2000SR/Open-Shell-Menu/commit/083f4538f9025158abe951329b081360146df35f) fix: retain OFF tray control to re-enable disabled temperature monitor
- 2026-12-10 · [0e30a3cb1](https://github.com/legion2000SR/Open-Shell-Menu/commit/0e30a3cb1cd49f887b992fab6fcc324e6cdcd126) fix: recover CPU temperature after repeated missing sensor readings
- 2026-12-10 · [6df2e17f4](https://github.com/legion2000SR/Open-Shell-Menu/commit/6df2e17f474b912615a702955e3fdb56b5df1564) fix: inspect nested CPU sensors and log missing temperature hardware in tray monitor
- 2026-12-10 · [5b0839b48](https://github.com/legion2000SR/Open-Shell-Menu/commit/5b0839b48b0307c5cf5f45065427d5526cf5fb7c) fix: replace taskbar overlay with CPU/GPU notification icons and restore CPU sensor fallback
- 2026-12-10 · [b7b9573f7](https://github.com/legion2000SR/Open-Shell-Menu/commit/b7b9573f7b22bf6fdd6c69c877575ee19b7e61ee) fix: compact taskbar CPU/GPU readout and restore topmost z-order after taskbar clicks
- 2026-12-10 · [23e48234e](https://github.com/legion2000SR/Open-Shell-Menu/commit/23e48234e8759fe6e5bc9117befe60bfe8a0ecde) fix: close hardware polling when temperature display is disabled
- 2026-12-10 · [2b64cd450](https://github.com/legion2000SR/Open-Shell-Menu/commit/2b64cd4503e18c29a85da21f5f01fc57645a1bd9) fix: keep taskbar positioning responsive during slow sensor initialisation
- 2026-12-10 · [32b818f39](https://github.com/legion2000SR/Open-Shell-Menu/commit/32b818f392e8622cb0a224305d63aac71096c57c) fix: initialise LibreHardwareMonitor asynchronously and diagnose hidden taskbar readout
- 2026-12-10 · [76bcec308](https://github.com/legion2000SR/Open-Shell-Menu/commit/76bcec308d0837def01e5790226f70381450d41b) fix: create taskbar display before opening potentially blocking hardware drivers
- 2026-12-10 · [280419bd6](https://github.com/legion2000SR/Open-Shell-Menu/commit/280419bd6930f93cbb44000fb0a53d3aac36eef5) fix: show CPU/GPU temperatures on Windows 11 taskbar surface, not system tray
- 2026-12-10 · [ea892b5e5](https://github.com/legion2000SR/Open-Shell-Menu/commit/ea892b5e55ce5b2578896784e852762a2de09664) feat: start real Windows notification-area sensor icons
- 2026-12-10 · [134329f43](https://github.com/legion2000SR/Open-Shell-Menu/commit/134329f43df7392ee828b1d1cc92b1e6c9983ebc) fix: disable hidden native temperature child on modern Windows 11 taskbar
- 2026-12-10 · [b4d977eee](https://github.com/legion2000SR/Open-Shell-Menu/commit/b4d977eee4f397898cd6b24f2e0311bb97bfbd17) fix: launch tray-based CPU/GPU temperature publisher
- 2026-12-10 · [2f56df882](https://github.com/legion2000SR/Open-Shell-Menu/commit/2f56df882eeccd8c8bbcc5c8d4f3ab6345c4cba6) perf: avoid redundant taskbar window moves during temperature updates
- 2026-12-10 · [1011a0d67](https://github.com/legion2000SR/Open-Shell-Menu/commit/1011a0d67a43932cc33e607cafb4eca2cbb3b50d) fix: make native temperature polling opt-in and honor slow refresh intervals
- 2026-12-10 · [34261e6ad](https://github.com/legion2000SR/Open-Shell-Menu/commit/34261e6ad1701ee36b0893258a4da3b0d800f24b) fix: apply temperature monitor settings to Explorer after dialog saves
- 2026-12-10 · [c1662d4f1](https://github.com/legion2000SR/Open-Shell-Menu/commit/c1662d4f1b8f4c65367ad3ee184edc1c7ffaf773) feat: toggle taskbar CPU/GPU temperatures from Open-Shell Start context menu
- 2026-12-10 · [45092fb9a](https://github.com/legion2000SR/Open-Shell-Menu/commit/45092fb9ad75cca564a53bff148f93ea25b299ae) ci: give native taskbar builds unique upgradeable Windows Installer versions
- 2026-12-10 · [f1102f6bf](https://github.com/legion2000SR/Open-Shell-Menu/commit/f1102f6bfbe8cb73ef6dc894ff72f59e3170194d) fix: show native temperature child on Win11 taskbars without a legacy TrayNotifyWnd
- 2026-12-10 · [ee0f94bf3](https://github.com/legion2000SR/Open-Shell-Menu/commit/ee0f94bf3f0c2c7f4dcc8f91c2918944acb4c545) ci: wait for GUI bootstrapper extraction and validate its real exit code
- 2026-12-10 · [22a13f9f9](https://github.com/legion2000SR/Open-Shell-Menu/commit/22a13f9f9cabc6ec55a9bf3aa1ab8d4a9768e73d) ci: replace fragile MSI admin extraction with payload checks and upload test EXE before install smoke test
- 2026-12-10 · [2e451c241](https://github.com/legion2000SR/Open-Shell-Menu/commit/2e451c2415e5c98ac36dca4be1a51f867c31bac3) ci: recheck native-temperature-monitor installer build after Actions reenabled
- 2026-12-10 · [4f8ad1ab6](https://github.com/legion2000SR/Open-Shell-Menu/commit/4f8ad1ab6ab92d2070b7f5f02660d4b35834024d) ci: always build native-temperature-monitor branch, including Tools and docs changes
- 2026-12-10 · [b1c3fe97d](https://github.com/legion2000SR/Open-Shell-Menu/commit/b1c3fe97d70dbf4887355b7e3fb8ce21b497f694) docs: describe native Open-Shell taskbar integration, settings, security and unverified Windows 11 gates
- 2026-12-10 · [168981527](https://github.com/legion2000SR/Open-Shell-Menu/commit/1689815279e0a4499aa56209803a76cc37c7c8b8) safety: unregister native taskbar window class when Open-Shell unloads
- 2026-12-10 · [374090fc9](https://github.com/legion2000SR/Open-Shell-Menu/commit/374090fc99aeacdb67b11b2278901256e169de87) security: send native sensor packets only to Explorer-owned taskbar windows
- 2026-12-10 · [855d44516](https://github.com/legion2000SR/Open-Shell-Menu/commit/855d445160a9cd2e4bd7ad26ccf0325979167b2d) fix: only start native taskbar temperature publisher on supported Windows 11 taskbar
- 2026-12-10 · [5f9cdea6d](https://github.com/legion2000SR/Open-Shell-Menu/commit/5f9cdea6d0ac08e818462bc801fb2bbbe657c0c9) fix: give native publisher a separate mutex from legacy floating widget
- 2026-12-10 · [d1abe5381](https://github.com/legion2000SR/Open-Shell-Menu/commit/d1abe5381a43f5f52981b8149b11a7c33c1f8786) fix: clamp sensor packet to native protocol supported temperature range
- 2026-12-10 · [c724f47ee](https://github.com/legion2000SR/Open-Shell-Menu/commit/c724f47ee2c4d9390f002972a0c188171098f129) fix: render Unicode degree sign and include native shell/CRT declarations
- 2026-12-10 · [63f7038dc](https://github.com/legion2000SR/Open-Shell-Menu/commit/63f7038dcdb61c8237da8b32c97bebed3bfb02ad) feat: launch headless sensor publisher instead of floating taskbar-adjacent window
- 2026-12-10 · [78660b8eb](https://github.com/legion2000SR/Open-Shell-Menu/commit/78660b8eb2266a7b6ca17480194ddc03b02f8359) feat: add native taskbar sensor publishing mode; preserve manual widget fallback
- 2026-12-10 · [d82db4e59](https://github.com/legion2000SR/Open-Shell-Menu/commit/d82db4e59e87893dc11cb210d7f8f55078b6dd6c) feat: publish sensor readings to native taskbar via nonblocking validated WM\_COPYDATA
- 2026-12-10 · [dda995dd2](https://github.com/legion2000SR/Open-Shell-Menu/commit/dda995dd22f2f5605ef1030436867edff0242c84) feat: attach native temperature readout to Open-Shell's Explorer taskbar hooks
- 2026-12-10 · [e719bcb34](https://github.com/legion2000SR/Open-Shell-Menu/commit/e719bcb34b9e2532e3d20787235d211d957b507f) build: compile native temperature readout into Open-Shell StartMenuDLL
- 2026-12-10 · [e4a7dc5c3](https://github.com/legion2000SR/Open-Shell-Menu/commit/e4a7dc5c3da893dcd5306cd4f1ad6339e46a5635) build: compile native temperature readout into Open-Shell StartMenuDLL
- 2026-12-10 · [ea9b9824e](https://github.com/legion2000SR/Open-Shell-Menu/commit/ea9b9824ed0fb22f76b14fb37270a5e8907df38b) feat: native Explorer-owned Win32 CPU/GPU taskbar child with validated IPC
- 2026-12-10 · [c2758e0a9](https://github.com/legion2000SR/Open-Shell-Menu/commit/c2758e0a9eaff6f815be9d067eae8729bb6d1580) feat: declare native taskbar temperature readout
- 2026-12-10 · [ededaabcf](https://github.com/legion2000SR/Open-Shell-Menu/commit/ededaabcfa0e74fcb95a7c9f6a560209af79f2c5) ci: run full installer smoke test on temperature-monitor draft PR
- 2026-12-10 · [6b2889104](https://github.com/legion2000SR/Open-Shell-Menu/commit/6b28891041a9b47c96d1fe44140ee10f44a397f9) ci: smoke-test real silent setup and verify StartMenu.exe is installed
- 2026-12-10 · [dc793f077](https://github.com/legion2000SR/Open-Shell-Menu/commit/dc793f07727bbe936a11ae979f474af6c4ff7ee7) ci: audit StartMenu.exe in final bootstrapper MSI extraction, not only source payload
- 2026-12-10 · [4940a6dc7](https://github.com/legion2000SR/Open-Shell-Menu/commit/4940a6dc7ea613f9971f50922d39260a98e44593) fix(setup): require Start Menu feature and avoid migrating absent feature state
- 2026-12-10 · [91c3feb78](https://github.com/legion2000SR/Open-Shell-Menu/commit/91c3feb784073ab716c993c892886ee7c1520d98) ci: verify actual MSI extraction includes StartMenu.exe, DLL and sensor host
- 2026-12-09 · [40b4cfdf5](https://github.com/legion2000SR/Open-Shell-Menu/commit/40b4cfdf5554ff4bc2561ee04be50b9962a2c736) feat: launch bundled temperature widget with StartMenu process, without Explorer injection
- 2026-12-09 · [182bfeaa2](https://github.com/legion2000SR/Open-Shell-Menu/commit/182bfeaa26a4093902a5a7d8771e52240362d108) ci: include self-contained temperature monitor in full Open-Shell setup build
- 2026-12-09 · [058250046](https://github.com/legion2000SR/Open-Shell-Menu/commit/058250046f536329ad31f0aed9b585b682e4c97e) setup: bundle native sensor host with x64 Open-Shell Start Menu installer
- 2026-12-09 · [8bfdf6fa1](https://github.com/legion2000SR/Open-Shell-Menu/commit/8bfdf6fa1583c82f575a61a282a7dd1640d20911) build: publish silent GUI sensor host without a console window
- 2026-12-09 · [30a2d71d9](https://github.com/legion2000SR/Open-Shell-Menu/commit/30a2d71d9e9779e6a55de8e0df9d8fc4bd809725) fix: restore separate temperature widget class after sensor-host refactor
- 2026-12-09 · [25970220e](https://github.com/legion2000SR/Open-Shell-Menu/commit/25970220e2fe0859d12421c312ada2913c81f172) feat: read Open-Shell temperature options from its existing settings registry
- 2026-12-09 · [17d0a5827](https://github.com/legion2000SR/Open-Shell-Menu/commit/17d0a58279bb55dd76fb657cacd49206d37be018) refactor: isolate hardware sensor reader and one-instance monitoring host
- 2026-12-09 · [479763e06](https://github.com/legion2000SR/Open-Shell-Menu/commit/479763e06f9b259002c1296125c110c1b9b25c43) feat: add CPU/GPU temperature monitor settings page to Open-Shell
- 2026-12-09 · [aeee3901b](https://github.com/legion2000SR/Open-Shell-Menu/commit/aeee3901ba59a50cbf67328c4125485c362bb17b) feat: add temperature monitor labels to Open-Shell settings resources
- 2026-12-09 · [61ab052be](https://github.com/legion2000SR/Open-Shell-Menu/commit/61ab052be58a474ba57cb64852eb3573b01a2108) feat: define temperature monitor settings resource identifiers
- 2026-12-09 · [c783903ce](https://github.com/legion2000SR/Open-Shell-Menu/commit/c783903ce4d459718c743cc5e0591c730be17cfa) fix: LibreHardwareMonitor Computer is not IDisposable; close explicitly
- 2026-12-09 · [adfb6ad4d](https://github.com/legion2000SR/Open-Shell-Menu/commit/adfb6ad4d3733b0acbe10c3baa273229dc51a01e) ci: validate Open-Shell native build on temperature monitor branch
- 2026-12-09 · [ee6cc2579](https://github.com/legion2000SR/Open-Shell-Menu/commit/ee6cc25797539c201707a3e76328e5f90b3d61a2) fix: include StartMenu precompiled header in temperature sensors C++ source
- 2026-12-09 · [f2dc7ef06](https://github.com/legion2000SR/Open-Shell-Menu/commit/f2dc7ef066996561ac4c55ce1fece869e3d787fa) ci: build and publish experimental Windows temperature monitor independently
- 2026-12-09 · [b33698517](https://github.com/legion2000SR/Open-Shell-Menu/commit/b336985175f2e3449096b0f5b975e4c319d83ff2) fix: use released LibreHardwareMonitorLib 0.9.6 package
- 2026-12-09 · [ba458eb7e](https://github.com/legion2000SR/Open-Shell-Menu/commit/ba458eb7e8263a924043a3ca52747dadbfb2251e) fix: expose sensor reader to widget class
- 2026-12-09 · [6d6b4514c](https://github.com/legion2000SR/Open-Shell-Menu/commit/6d6b4514cf6fc3fcdfd65f028d4e355ebce3948b) feat: add dark taskbar-adjacent CPU/GPU temperature widget with context settings
- 2026-12-09 · [0bf527335](https://github.com/legion2000SR/Open-Shell-Menu/commit/0bf5273355d7d55b6696e128c21b43aa333c54c6) build: enable Windows Forms for temperature taskbar-adjacent widget
- 2026-12-09 · [cab0a668a](https://github.com/legion2000SR/Open-Shell-Menu/commit/cab0a668a7d57e20e388f611db9fdc11627a01ff) feat: prototype bundled LibreHardwareMonitor sensor host
- 2026-12-09 · [7dcfa89a2](https://github.com/legion2000SR/Open-Shell-Menu/commit/7dcfa89a2713be47a6e13b9407312629c0a9480b) feat: prototype bundled LibreHardwareMonitor sensor host
- 2026-12-08 · [a16e6950a](https://github.com/legion2000SR/Open-Shell-Menu/commit/a16e6950a781f3df78a969385c747f8595b5eac5) build: compile native temperature sensor backend in Open-Shell StartMenu
- 2026-12-08 · [ade25b178](https://github.com/legion2000SR/Open-Shell-Menu/commit/ade25b1785f5e6b00d0b313fc15cf1d5c64e2abf) feat: add AMD ADL GPU temperature fallback to native sensor backend
- 2026-12-08 · [2827afa7e](https://github.com/legion2000SR/Open-Shell-Menu/commit/2827afa7ecc24f68b002b8daf825b1d60aea5a73) docs: clarify native temperature backend status and integration requirements
- 2026-12-08 · [2f2ffb573](https://github.com/legion2000SR/Open-Shell-Menu/commit/2f2ffb5734151ff15da7895f2777e420d8f1c35c) feat: add native NVIDIA GPU temperature sensor backend
- 2026-12-08 · [546dc166b](https://github.com/legion2000SR/Open-Shell-Menu/commit/546dc166baae8f97fc375bda0361e9621b65542c) feat: add native NVIDIA GPU temperature sensor backend
- 2026-12-04 · [fdeeda8f3](https://github.com/legion2000SR/Open-Shell-Menu/commit/fdeeda8f331e9c7dcce10d36e35a74a11f645a57) docs: describe temperature overlay setup, sensor requirements and limitations
- 2026-12-04 · [2d5f109b5](https://github.com/legion2000SR/Open-Shell-Menu/commit/2d5f109b594d7909b134b7534000a882e5e2f3a4) feat(win11): add standalone text-only CPU/GPU temperature overlay prototype
- 2026-12-04 · [1909ec26d](https://github.com/legion2000SR/Open-Shell-Menu/commit/1909ec26d3194dbb40b4e46ef31f5190da3b467e) fix(explorer): guard initialization wait against failed thread creation
- 2026-12-04 · [08b0c2099](https://github.com/legion2000SR/Open-Shell-Menu/commit/08b0c2099acaf70405e97f778441b6d5c4479389) fix(explorer): avoid accidental global desktop hook when Progman is unavailable
- 2026-12-04 · [8944dd051](https://github.com/legion2000SR/Open-Shell-Menu/commit/8944dd05142a43e693d719e887cfae74b82d5e7d) fix(win11): resync Start button DPI after display and settings changes
- 2026-12-04 · [adf9984b1](https://github.com/legion2000SR/Open-Shell-Menu/commit/adf9984b1b2915084553083b3519da0d090f2f88) fix(win11): refresh Start button on display and theme changes
- 2026-12-04 · [3f17b3669](https://github.com/legion2000SR/Open-Shell-Menu/commit/3f17b366950843f63a214337d5769d5b3390ee41) build: fail fast on missing MSBuild, restore failures and installer payloads
- 2026-12-04 · [5abc79038](https://github.com/legion2000SR/Open-Shell-Menu/commit/5abc79038d085457b1c144808f2dca9ef1ede52c) remove: delete LegionSkin project, assets, installer entries and CI artifact
- 2026-12-04 · [858d6efbb](https://github.com/legion2000SR/Open-Shell-Menu/commit/858d6efbb0d34bd2236f44b7eadf8e98f1579f1c) fix(skin): map classic single-column background to menu slices instead of caption
- 2026-12-03 · [57643cfc4](https://github.com/legion2000SR/Open-Shell-Menu/commit/57643cfc4467646140b92763d0e8d8609a334792) fix(installer): allow replacing any installed Open-Shell version in development builds
- 2026-12-03 · [6121a5684](https://github.com/legion2000SR/Open-Shell-Menu/commit/6121a568401ed8f3c7cc062b7477f1c108508c17) fix: add nine-slice charcoal frame and red highlight bitmaps for Classic menu
- 2026-12-03 · [7ea122d23](https://github.com/legion2000SR/Open-Shell-Menu/commit/7ea122d2330a0913794f3c70b70be290bc72f093) fix: render LegionSkin Classic single-column with embedded charcoal bitmap
- 2026-12-03 · [81fed935a](https://github.com/legion2000SR/Open-Shell-Menu/commit/81fed935a06aa08d39a836fec6e148378c592804) build: version LegionSkin installer 5.0.0 to upgrade installed 4.x versions
- 2026-12-03 · [f76f91a16](https://github.com/legion2000SR/Open-Shell-Menu/commit/f76f91a1668c1d73f5d73fa6a20a817c1aa14d81) ci: publish standalone LegionSkin for existing Open-Shell installations
- 2026-12-03 · [89a30a1c0](https://github.com/legion2000SR/Open-Shell-Menu/commit/89a30a1c08372da1547cd8d985822803dac5647d) build: normalize LegionSkin WiX component GUID
- 2026-12-03 · [5d7133050](https://github.com/legion2000SR/Open-Shell-Menu/commit/5d7133050f83faca5828bcc819f9e0d3bd777b54) build: package and install LegionSkin alongside existing skins
- 2026-12-03 · [9ba38159d](https://github.com/legion2000SR/Open-Shell-Menu/commit/9ba38159d0a831ea005360f7f1d0eaeb0ec699f6) build: package and install LegionSkin alongside existing skins
- 2026-12-03 · [de0d72ee0](https://github.com/legion2000SR/Open-Shell-Menu/commit/de0d72ee0d8b8beaed246166b83d68247af0488e) build: include LegionSkin in Visual Studio solution
- 2026-12-03 · [86ff28727](https://github.com/legion2000SR/Open-Shell-Menu/commit/86ff28727a25c95080ae84edab6cb9a2c76d9ad7) feat: add LegionSkin native dark-red menu skin resources
- 2026-12-03 · [92c9705ae](https://github.com/legion2000SR/Open-Shell-Menu/commit/92c9705ae7a1095dff199e9899609cb354dd757f) feat: add LegionSkin native dark-red menu skin resources
- 2026-12-03 · [c93be2db3](https://github.com/legion2000SR/Open-Shell-Menu/commit/c93be2db30b78647c29745a4db7d1cae04c96d07) feat: add LegionSkin native dark-red menu skin resources
- 2026-12-03 · [00c8135f0](https://github.com/legion2000SR/Open-Shell-Menu/commit/00c8135f094b697582dfe10667873981e462e6b4) Merge pull request #15 from legion2000SR/fix/windows11-taskbar-process-validation-20261203
- 2026-12-03 · [bb7191499](https://github.com/legion2000SR/Open-Shell-Menu/commit/bb71914993b95855044fdf438e77c9e001e9cd5f) Merge pull request #14 from legion2000SR/fix/windows11-startbutton-resource-safety-20261203
- 2026-12-03 · [e47d16487](https://github.com/legion2000SR/Open-Shell-Menu/commit/e47d16487f522e6ecfa69fdbaf8a124a16d6f24e) Merge pull request #13 from legion2000SR/fix/windows11-startmenu-startup-hardening-20261203
- 2026-12-03 · [fe83bc133](https://github.com/legion2000SR/Open-Shell-Menu/commit/fe83bc13342ef3ecbac03dddd91357f4c4e21944) Merge pull request #12 from legion2000SR/feature/windows11-compatibility-baseline-20261203
- 2026-12-03 · [9a145eb72](https://github.com/legion2000SR/Open-Shell-Menu/commit/9a145eb72a7aff046dfcac55ba3930f1dbff937d) Merge pull request #11 from legion2000SR/fix/windows11-mixed-dpi-positioning-20261203
- 2026-12-03 · [35acd3f33](https://github.com/legion2000SR/Open-Shell-Menu/commit/35acd3f33ef1640fd0bad1869032cd9a372e393c) fix: qualify Win32 taskbar window APIs in owner timer
- 2026-12-03 · [dc175cf1a](https://github.com/legion2000SR/Open-Shell-Menu/commit/dc175cf1add73e3e6bc6d5daf29a318749ac3d6d) ci: remove malformed duplicate YAML after release job
- 2026-12-03 · [7956edd82](https://github.com/legion2000SR/Open-Shell-Menu/commit/7956edd8274119883f2b044faafca273a0bdc0b1) ci: run Windows validation on feature-branch pushes
- 2026-12-03 · [6c1475712](https://github.com/legion2000SR/Open-Shell-Menu/commit/6c14757128c3fccf8e7c8d277b40792153722481) ci: repair PowerShell version block and regex escaping
- 2026-12-03 · [6276162a0](https://github.com/legion2000SR/Open-Shell-Menu/commit/6276162a0ed01371b19a511a387674669f0ce063) ci: allow Windows PR builds without release tags
- 2026-12-03 · [f8bce6a32](https://github.com/legion2000SR/Open-Shell-Menu/commit/f8bce6a32aeb774da0bedcb086ab443ab218e027) Merge pull request #10 from legion2000SR/fix/windows11-mixed-dpi-positioning-20261203
- 2026-12-03 · [187b847ac](https://github.com/legion2000SR/Open-Shell-Menu/commit/187b847acd2ffe22dfd9756cc85c6e522ca66dee) test: add Windows 11 multi-monitor regression checklist and trigger CI
- 2026-12-03 · [ca775218c](https://github.com/legion2000SR/Open-Shell-Menu/commit/ca775218c5e0ccfa082e7f2ed9da9bf9c4448a2c) fix: use per-taskbar monitor bounds and live button sizes for mixed-DPI placement
- 2026-12-03 · [6d0147935](https://github.com/legion2000SR/Open-Shell-Menu/commit/6d0147935e2260af0c37ae7fbbc362071f53fbeb) fix: refresh Start button bitmap and font on per-monitor DPI change
- 2026-12-03 · [4de389147](https://github.com/legion2000SR/Open-Shell-Menu/commit/4de3891474e1376e071a6f656816a461f4a02ba9) fix: prune destroyed secondary taskbar records on monitor rescan
- 2026-12-03 · [7c2a5c76a](https://github.com/legion2000SR/Open-Shell-Menu/commit/7c2a5c76a577d38f963c4d8c9c7ef1ec3502b7f0) fix: rescan secondary taskbars after monitor topology changes
- 2026-12-03 · [cb1b2b06f](https://github.com/legion2000SR/Open-Shell-Menu/commit/cb1b2b06f04d799b694be652c0089063c29d80e3) fix: avoid duplicate secondary taskbar hooks on multi-monitor changes
- 2026-12-03 · [7b3acb358](https://github.com/legion2000SR/Open-Shell-Menu/commit/7b3acb358ed6066c681874b55b4acbdd480c49de) fix: validate taskbar owner before Explorer integration fallback
- 2026-12-03 · [6a06590d5](https://github.com/legion2000SR/Open-Shell-Menu/commit/6a06590d557afd74e987b56af23e8f2326dc7dd2) fix: guard Start button bitmap loads and malformed animation metadata
- 2026-12-03 · [055890c72](https://github.com/legion2000SR/Open-Shell-Menu/commit/055890c726b780c233c33cf7fec0e52918ca0340) fix: verify Explorer identity and handle desktop lookup failures safely
- 2026-12-03 · [8a538d080](https://github.com/legion2000SR/Open-Shell-Menu/commit/8a538d08096c48842812abc4a2bdcd511dbd2718) docs: establish Windows 11 compatibility and performance validation baseline
