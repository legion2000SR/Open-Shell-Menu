<img src="/Src/Setup/OpenShell.ico" width="80" align="left" alt="Open-Shell icon"/>

# Open-Shell — L2K Fork

Classic Windows Start menu and Explorer enhancements, with additional Windows 11 compatibility work and integrated CPU/GPU temperature monitoring.

Originally [Classic Shell](http://www.classicshell.net) by [Ivo Beltchev](https://sourceforge.net/u/ibeltchev/profile/), continued by the [Open-Shell project](https://github.com/Open-Shell/Open-Shell-Menu). This repository is the **L2K Fork** of Open-Shell, maintained under `legion2000SR`; it is not an official upstream Open-Shell release.

[![Windows build](https://github.com/legion2000SR/Open-Shell-Menu/actions/workflows/build.yml/badge.svg?branch=master)](https://github.com/legion2000SR/Open-Shell-Menu/actions/workflows/build.yml)
[![License](https://img.shields.io/github/license/legion2000SR/Open-Shell-Menu)](LICENSE)

**First L2K preview release:** [v0.0.1](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.1) (Windows x64). The initial installer is an experimental preview; real-machine sensor support and interactive Windows 11 performance still require verification. See [release notes](RELEASE_NOTES.md) for a comparison with upstream Open-Shell and validated build details.

**Links:** [Fork source](https://github.com/legion2000SR/Open-Shell-Menu) · [CI builds](https://github.com/legion2000SR/Open-Shell-Menu/actions) · [Fork releases](https://github.com/legion2000SR/Open-Shell-Menu/releases) · [Changelog](CHANGELOG.md) · [Issues](https://github.com/legion2000SR/Open-Shell-Menu/issues)

## L2K release update checker

The bundled **Open-Shell Update** tool checks releases published at [this fork's GitHub Releases page](https://github.com/legion2000SR/Open-Shell-Menu/releases), **not** upstream Open-Shell. The existing **Automatically check for new versions** setting controls background checks (normally weekly); **Check now** performs a manual check.

By default the checker shows only stable, non-draft GitHub releases. Enable **Include pre-release versions** in Open-Shell Update if you also want to be notified of preview releases. As of 12 December 2026, the fork's v0.0.4 release is marked **pre-release** on GitHub, so stable-only checks do not offer it.

The checker selects the newest eligible release using GitHub's UTC **publication date** (`published_at`), not just a version-sort or the order of results in the API. It still compares the selected release's version against the installed release baseline before offering an upgrade, so an older version republished later isn't presented as an upgrade.

Only installer EXEs attached to explicitly published L2K GitHub releases are eligible. Pull-request builds, ordinary GitHub Actions artifacts, and draft releases are not advertised. The update dialog downloads an installer to your Downloads folder; it does **not** silently install or auto-publish releases. The fork's x64 installer is expected, not upstream builds.

The Windows CI-generated version number (e.g. `0.0.261`) is used for unique MSI upgrades; it is **not** a published release version. CI embeds the latest reachable `vX.Y.Z` Git tag separately for update comparisons, so a future `v0.0.5` can still be offered to a development-build user. For locally compiled binaries without that generated metadata, the executable's normal file version is used. To distribute a public release reliably, tag the intended release before compiling its installer, and publish that build deliberately.

## Features

### Classic Open-Shell functionality

- Classic-style Start menus (including the single-column Classic layout) on supported Windows versions.
- Customizable Start button, menu appearance, layouts and shortcuts.
- File Explorer toolbar and classic status-bar enhancements.
- Legacy features retained by upstream Open-Shell, subject to the Windows version (including the Windows 7 classic copy UI and historical Internet Explorer integrations).

### Windows 11 compatibility and resilience (December 2026)

- Safer Explorer process and taskbar ownership validation before attaching hooks.
- More defensive Start-button bitmap, animation and initialization handling to reduce crash risks.
- Per-monitor DPI-aware Start-button refresh and improved positioning on mixed-DPI, multi-monitor taskbars.
- Improved secondary-taskbar discovery and cleanup after display changes and monitor hot-plug.
- Refresh of Start-button state following changes in DPI, themes, display settings and scaling.
- Improved Windows build and installer validation, with a [Windows 11 regression checklist](docs/windows11-validation.md).

These improvements are merged, but individual Windows 11 Explorer builds, display configurations and performance characteristics still require real-device regression testing. No unmeasured speedup is claimed.

### Start-button right-click quick tools (new development feature)

Right-click the **Open-Shell Start button** to open its custom context menu. In addition to the existing Open-Shell commands, the menu provides **Run...** (the standard Windows Run/new-task dialog), **Task Manager**, **Command Prompt**, **Command Prompt (Administrator)**, **Windows PowerShell**, and **Windows PowerShell (Administrator)**. The administrator variants use Windows' normal UAC consent prompt; no privileges are bypassed and the Explorer process remains unelevated.

These entries appear in the **Open-Shell context menu**, not the Windows-owned Win+X menu. If Windows shows Win+X on ordinary right-click, check **Open-Shell Settings → Controls → Right-click opens** / Shift+right-click behaviour and use the Open-Shell menu. Builds containing this feature are available from GitHub Actions after the relevant code is merged and compiled; the earlier v0.0.1 release installer predates it.

### Integrated CPU/GPU temperatures (x64; experimental)

The L2K Fork adds **two actual Windows notification-area (system-tray) icons**, one for CPU temperature and one for GPU temperature. This is integrated with Open-Shell; it uses the bundled sensor helper and needs no additional desktop monitoring application.

- Compact, outlined temperature numerals with transparent icon backgrounds and DPI-aware rendering.
- Default **CPU blue `#3B82F6`** and **GPU neon green `#39FF14`**; set each number colour independently in **Open-Shell Settings → Temperature Monitor**.
- Separate CPU/GPU visibility controls, monitoring on/off, refresh interval of **1–30 seconds**, temperature warning threshold and configurable warning colour.
- Tooltips identify the sensor and temperature in Celsius; unavailable readings show `--`.
- Toggle both icons from the Open-Shell Start-button context menu using **Show CPU/GPU temperatures**.
- Right-click a tray icon for monitoring controls, sensor-access setup and **Open Open-Shell Settings**; double-click to open Settings.
- Hardware sensor sampling runs in a separate `NativeSensorHost.exe` process using bundled **LibreHardwareMonitorLib 0.9.6**. Polling is off the Explorer/Start menu UI thread.

**Hardware support varies.** A working GPU reading does not mean CPU temperature registers are accessible. In particular, CPU temperature reporting on Intel Core Ultra 9 285K hardware and unattended elevated start after reboot require device testing. This is an experimental feature, not a promise that all CPU/GPU combinations are supported.

## Install and download

The first L2K preview is available from the [fork's Releases page](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.1). This is distinct from [upstream Open-Shell releases](https://github.com/Open-Shell/Open-Shell-Menu/releases). The preview installer is for **Windows x64**. Back up your settings before replacing an existing Open-Shell installation. See the [release notes](RELEASE_NOTES.md) for its validation status and changes compared with upstream.

Windows 11 may initially hide the temperature icons under the notification-area overflow menu; use Windows taskbar settings to show them.

> **Windows on ARM:** Upstream Open-Shell added ARM compatibility in [4.4.196](https://github.com/Open-Shell/Open-Shell-Menu/releases/tag/v4.4.196), but the fork's new sensor helper and temperature-monitor packaging target **x64**. ARM support for these added features has not been validated. Do not install older incompatible upstream versions on Windows ARM.

## Temperature-monitor setup and permissions

1. Open **Open-Shell Settings → Temperature Monitor** and enable monitoring; choose CPU and/or GPU icons, colours and refresh interval.
2. If CPU shows `--` while GPU works, inspect the local diagnostic log at `%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log`.
3. If the application offers **Set up CPU sensor access (PawnIO)...**, review the prompt. The existing x64 Open-Shell installer includes a verified copy of the **official PawnIO 2.2.0 installer**, but the **system driver is never installed automatically**; it requires your consent and Windows UAC approval. A manual setup option is available in the tray context menu.
4. If CPU hardware access still requires elevation, **Run temperature monitor as administrator...** elevates **only the sensor helper for that session**—not Explorer or the main Start menu.
5. For optional elevation at future interactive sign-ins, select **Run temperature monitor as administrator at sign-in** in the Temperature Monitor settings. After confirmation and initial UAC approval, it creates a per-user, highest-privilege Windows Task Scheduler logon task, without storing a password. This is intended for administrator accounts with Open-Shell installed under protected Program Files; successful reboot behaviour has not yet been fully verified on hardware.

**Security and uninstall:** The PawnIO payload is checked during packaging against its pinned hash and Authenticode signature. Open-Shell does not disable Windows security features or grant unrestricted access to the PawnIO driver. **Disable the elevated-at-sign-in option before uninstalling** to remove its per-user scheduled task. Removing Open-Shell does not automatically uninstall the shared PawnIO system driver.

See the detailed [Temperature Monitor guide](Tools/TemperatureMonitor/README.md) for troubleshooting, architecture and driver information.

## Building and testing

The fork's Windows [Build workflow](.github/workflows/build.yml) compiles and packages the application and x64 sensor helper. Browse the [latest Actions runs](https://github.com/legion2000SR/Open-Shell-Menu/actions) for the exact commit, result and available installer artifacts; a successful run validates compilation/packaging, **not** your CPU/GPU readings, Explorer interaction or reboot behaviour.

For development, clone this repository and follow the Visual Studio/Windows SDK and installer-tooling requirements in the repository's build configuration. Consult [Windows 11 validation guidance](docs/windows11-validation.md) before proposing release readiness.

## Documentation and support

- [Fork changelog](CHANGELOG.md) — feature history, improvements and verification notes.
- [Temperature monitoring](Tools/TemperatureMonitor/README.md) — setup, colours, permissions, PawnIO and troubleshooting.
- [Windows 11 validation](docs/windows11-validation.md) — regression and stability checks.
- [Fork issues](https://github.com/legion2000SR/Open-Shell-Menu/issues) — report problems specifically with this fork.
- [Original Open-Shell homepage](https://open-shell.github.io/Open-Shell-Menu) and [upstream project](https://github.com/Open-Shell/Open-Shell-Menu).
- [Legacy translations](https://coddec.github.io/Classic-Shell/www.classicshell.net/translations/index.html): place the language DLL in the Open-Shell installation folder or `%ALLUSERSPROFILE%\OpenShell\Languages`.
- [Start menu skin tutorial](https://coddec.github.io/Classic-Shell/www.classicshell.net/tutorials/skintutorial.html) · [Custom Start buttons](https://coddec.github.io/Classic-Shell/www.classicshell.net/tutorials/buttontutorial.html) · [Classic Shell archive mirror](https://coddec.github.io/Classic-Shell/www.classicshell.net/).

Upstream's SignPath signing arrangements and upstream badges do not imply that this fork's development installers are signed or released under the same process.
