# LegionShell CPU/GPU temperature monitor (Windows 11 experimental)

## Optional installation and service

On x64, leave **Temperature Monitor** selected for the tray icons and Temperature History. Removing this feature also removes the bundled PawnIO installer and the LegionShell sensor service. An independently installed PawnIO driver is left alone. System Information uses the shared helper and remains available.

For unattended sensor access, select **Install on-demand sensor service** during setup or choose **Install Sensor Service...** on either icon and approve elevation. The service requires the default Program Files directory. For silent setup use `SENSOR_SERVICE=1`. To omit the monitor use `REMOVE=TemperatureMonitor`. The service is off by default on new installations.

The manual-start **LegionShellSensors** service runs as Local System. Local interactive users can start it and request CPU and GPU readings. The tray keeps the existing refresh policy and history. Disabling monitoring or hiding both sensors releases that session. The service stops about one second after the last connection closes. A failed connection falls back to local readings and retries. An explicitly elevated temperature helper uses direct hardware access first, even if this service is installed; if the local backend throws an exception, the existing service fallback is available. A missing reading can still require the separate PawnIO driver. The tray logs the selected provider and missing readings at most once per minute during steady-state use of a provider, so a successful pipe response with no temperature is distinguishable from a local sensor failure.

The Start menu watches the ordinary tray process for abnormal exits and retries up to three times in quick succession. Installer shutdown and elevation handoff do not trigger recovery. The older elevated logon task skips tray startup while the service is installed. Removing the service restores the old behaviour at the next sign-in. To remove it manually, right-click either icon and choose **Uninstall Sensor Service...**.

### CPU Temp and GPU Temp names in Windows 11 Taskbar settings

LegionShell registers **two separate notification-area entries**, named **CPU Temp** and **GPU Temp**, under **Settings → Personalization → Taskbar → Other system tray icons**. Each uses its short, stable name on its **first** Windows notification registration, before the changing Celsius and sensor-name tooltip is applied. When hovering over the live icons, the tooltips begin `CPU Temp:` and `GPU Temp:` respectively. The sensor helper EXE also identifies itself as **LegionShell** in Windows file properties.

A label such as `150606f.rbf` is not a LegionShell feature name. `.rbf` is a **Windows Installer rollback file** extension; Windows may remember such a temporary filename if the previous sensor helper remained running during an MSI upgrade. The installer now requests a graceful exit from the running helper (including administrator-elevated instances that support the new event) **before replacing the executable**.

**Older entries are cached by Windows, not renamed retroactively.** After upgrading, restart the temperature monitor or sign out and sign back in, then inspect the *current* two entries. Stale `.rbf` records can remain in the Windows history even if no such process is running. LegionShell deliberately does **not** clear the entire `HKCU\\Control Panel\\NotifyIconSettings` history, which would disturb the display/pinning preferences for unrelated applications. If a stale entry persists, inspect its `ExecutablePath` and `InitialTooltip` before considering targeted cleanup.

CI exercises the first-registration icon names (`--verify-tray-icons`), real no-hardware shutdown signalling (`--verify-tray-shutdown`), and sensor-helper Windows file metadata. The exact Windows 11 Taskbar settings display still needs real desktop verification.

### Automatic cleanup of old MSI rollback icon names

On the next normal start, the LegionShell tray helper checks `HKCU\Control Panel\NotifyIconSettings` for **only** known LegionShell CPU/GPU icons whose executable has become an old MSI `.rbf` rollback file. It backs up the full matching entry values as JSON under `%LOCALAPPDATA%\OpenShell\TrayHistoryBackups` before deleting the obsolete key. It does not clear notification history globally, touch other applications' preferences or delete any live `NativeSensorHost.exe` entries. If an old entry is still visible because Windows Settings cached it, sign out and back in after a successful upgrade. No registry cleanup runs in the CI verification mode; `--verify-tray-history` tests the matching rule only.

### CPU monitor icon missing after an upgrade

If the green GPU temperature is visible but the blue CPU number is missing, right-click the **LegionShell GPU temperature** tray icon. Ensure **Show CPU temperature** is checked. The options are saved per Windows user under `HKCU\\Software\\OpenShell\\StartMenu\\Settings`; upgrades preserve them.

If **Show CPU temperature** is not checked or the CPU icon is entirely absent, select **Restore missing CPU icon** from the green GPU icon's right-click menu. This explicitly enables the CPU icon and re-registers both tray icons. 

If checked but missing, choose **Refresh temperature tray icons** in the same menu. This re-registers both icons without restarting Explorer, changing device settings, or resetting the sensor driver. On Windows 11, open the hidden-icons (up-arrow) overflow and, if necessary, **Settings → Personalization → Taskbar → Other system tray icons** to pin the CPU icon. Applications cannot reliably override Windows' per-icon visibility choice.

An icon showing `--` means it is present but no CPU temperature can be read. Open **Set up CPU sensor access (PawnIO)...** or **Run temperature monitor as administrator...** as needed. The local log at `%LOCALAPPDATA%\\OpenShell\\TemperatureMonitor.log` records startup `ShowCpu` and `ShowGpu` settings, and reports missing CPU sensor names. No hardware details are uploaded.

For regression testing, run `NativeSensorHost.exe --verify-tray-icons` on Windows. It simulates missing readings and checks that both icons and manual recovery work without accessing real sensors.

### Fixing the first-click activation issue

The CPU/GPU tray menu's **System Information...** action now waits for the menu to close before displaying the window. If Windows initially places the window behind Explorer, it is momentarily raised to the foreground, then returns to normal window stacking. No second click should be required.

When the CPU/GPU temperature helper runs with administrator privileges to access PawnIO but the Start menu is unelevated, the two processes can still communicate using a dedicated **same-user, medium-integrity event**. The event can only request the read-only System Information window; it provides no ability to read sensors or elevate the Start menu. If that event cannot be used, the Start menu safely launches the normal standalone viewer instead.

The Windows verification command `NativeSensorHost.exe --verify-tray-menu` now tests each menu action from **one** click, waits for its intentionally deferred display, and signals the per-session event through the same `OpenEvent` API used by the native Start menu.

### Instant and compact System Information

The tray registers the Start button command at sign-in. It builds the System Information window and basic Windows and CPU rows only when requested. Opening Temperature History skips this work. Hardware queries start when the viewer opens, and results appear as each query finishes.

The **Start-button → System Information...** command reuses this ready window in the running helper when accessible, avoiding another .NET process launch. If the helper is not running or Windows denies communication between process privilege levels, the standalone viewer remains available. Tray-icon clicks activate the window after the menu has closed so the first click is not lost to menu focus.

The viewer now starts much smaller than the old 850×570 size. **Property** and **Value** columns fit their contents (subject to maximum widths), and switching tabs can resize the window to fit its rows. Drag the window to your preferred dimensions to keep that size. Hover over truncated values to see long hardware names and executable paths.

## System Information (tray context menu)

**Diagnosing an outdated helper:** The earlier development EXEs reused MSI product version `0.0.5`, even when their filenames ended in different PR commit hashes. If System Information still reports **"Could not read hardware inventory"**, that specific wording belongs to the older sequential WMI implementation: the current isolated-worker viewer uses different status messages. In **Task Manager → Details**, locate `NativeSensorHost.exe`, right-click **Open file location**, and check it is the expected installed program. Close that process and restart the L2K helper (sign out/in if necessary) after installing a newer build. If Windows has retained the old executable, install a development EXE with a strictly newer numeric build version; the current CI workflow now generates these automatically.

The hardware viewer now displays **L2K helper build** and **Running executable** in the Overview tab and identifies the build in its window title. These are local diagnostic fields; they are only copied if you deliberately use Copy summary. GitHub CI validates that the installed executable exactly matches the built sensor-host binary. This is a **development** fix, not a new public Release.


**Hardware-loading reliability:** The window now displays basic Windows, architecture and logical-processor information immediately, without waiting for WMI. Each WMI hardware category runs in a short-lived, isolated helper process with a **4-second per-query deadline** and a maximum of **3 simultaneous queries**. Results appear as individual sections finish. A stalled GPU, motherboard, disk or network WMI provider is terminated without blocking the window or the CPU/GPU tray; missing categories are labelled *Timed out* or *Unavailable*. Refresh retries the categories, and closing the viewer cancels outstanding queries. No hardware information is transmitted.

**WMI regression test:** `NativeSensorHost.exe --verify-system-info-timeout` creates a deliberately unresponsive worker process and verifies that it is stopped at the deadline. GitHub Actions checks both the staged helper and the helper installed by the x64 MSI. This is a functional reliability test rather than a hardware-compatibility guarantee.


**Tray shortcuts** — Double-click or middle-click either temperature icon to open **Temperature History**. Right-click either icon and choose **System Information...** or **Monitor Options → Show Window** to open the hardware viewer.

**Updated access (newer builds):** In Windows Start, search for **System Information (LegionShell)** or open **All apps → LegionShell → System Information (LegionShell)**. The installer creates this dedicated shortcut so hardware information is accessible even when a tray-menu entry is not visible. It launches the bundled helper with `--system-info` without starting temperature polling. The shortcut is installed when the **Start Menu folder** installer option is enabled.

The CPU and GPU temperature notification icons are the **LegionShell** tray icons, with tooltips "LegionShell CPU temperature" and "LegionShell GPU temperature". Right-click one of those icons to see **System Information...**; other monitoring icons or Windows' taskbar context menu do not use our code. These menus and their System Information click handler now run on a Windows Forms **STA thread**, as the Windows desktop expects.



Right-click **either** L2K CPU or GPU temperature tray icon and choose **System Information...** to open a read-only hardware summary within the bundled sensor helper. The tabbed view covers Windows/architecture, detailed processor and graphics specifications, per-module memory, motherboard/BIOS, physical and logical disks, and network adapters. Use **Refresh** to re-enumerate or **Copy tab** to copy the currently selected tab.

- **Processor:** CPUID vendor/signature/family/model/stepping, specification, OS-enabled instruction sets, Windows topology (physical cores, SMT, packages and core classes), cache counts/sizes/line sizes/associativity, reported socket, clocks, address/data width and virtualisation capabilities. Clocks are reported inventory snapshots, not continuous per-core telemetry.
- **Graphics:** DXGI hardware adapter details, 64-bit dedicated video memory, dedicated and shared system-memory limits, PCI IDs, plus Windows-reported driver/date/display information. Only uniquely matched adapter records are combined; identical GPUs remain distinct. The software renderer is not counted as a second physical GPU.
- **Memory and BIOS:** per-module location, DDR technology, form factor, capacity, reported transfer rate, width, configured voltage, BIOS date and SMBIOS version where exposed.

Some vendor-specific information (GPU memory technology, shader count, VBIOS, PCIe link status, silicon process, CPU voltage or live clocks) is not available through these generic inventory interfaces. Such values are not guessed.

This view uses Windows Management Instrumentation (WMI), CPUID, Windows processor-topology APIs and DXGI in deadline-bounded isolated workers **only when opened or refreshed**; it does not add persistent sampling, affect Explorer's UI thread, require internet access, or transmit system specifications. Some fields may be unavailable if Windows blocks WMI access or the hardware does not report them. Copying is a user-initiated local operation; review it before sharing.

**Additional ways to open it in builds containing the accessibility fix:** Right-click the **LegionShell Start button** and select **System Information...**; or run `"%ProgramFiles%\\LegionShell\\NativeSensorHost.exe" --system-info` from Command Prompt. Both use the bundled L2K helper without requiring a separate installer or temperature sensor monitoring.

**If the item is missing from the CPU/GPU tray menu:** Verify that the icons actually belong to LegionShell (their tooltip begins `LegionShell CPU temperature` or `LegionShell GPU temperature`). Close any stale `NativeSensorHost.exe` process after installing the newer build, then restart Open-Shell or sign out and back in. Previous test MSI builds can share the same product version as a later release and prevent the helper from being refreshed: install a genuinely newer version. The current helper records its executable path and whether both tray menus contain the command in `%LOCALAPPDATA%\\OpenShell\\TemperatureMonitor.log`.

For build maintainers, `NativeSensorHost.exe --verify-tray-menu` returns exit code `0` only when the command exists on both icons **and its click action actually opens a visible System Information window**. CI executes that check against the staged installer helper.



The Windows 11 integration now uses real **notification-area icons** rather
than a taskbar overlay or a custom Explorer child window. Two small icons
show live CPU and GPU temperatures (or "--" if the reading is unavailable).
Hover to see the full temperature in Celsius and the hardware sensor name.
The glyphs are rendered on fully transparent backgrounds, using legible,
outlined vivid blue CPU and neon-green GPU numerals similar to Tray-Temps rather than
coloured square tiles. The renderer uses the Windows DPI-aware small-icon
size, and the existing warning-colour threshold still applies.

## Usage

- Enable the temperature monitor in LegionShell Settings -> Temperature Monitor.
- Select CPU and/or GPU, 1-30-second refresh and warning threshold.
- Set **CPU number colour** and **GPU number colour** independently in
  LegionShell Settings -> Temperature Monitor. Both use the built-in colour
  picker, take effect on the next tray redraw without restarting sensor
  polling, and persist after Windows restarts. The defaults are ChatGPT-style
  blue (#3B82F6) for CPU and neon green (#39FF14) for GPU; the existing warning colour overrides either when
  the temperature exceeds its configured threshold.
- Right-click a temperature icon to toggle the CPU/GPU readings, enable or
  disable monitoring, or open LegionShell Settings.
- Double-click a temperature icon to open Temperature History. Open LegionShell Settings from its right-click menu.
- On Windows 11, new system-tray icons may first be in the hidden-icons
  overflow menu. Expand the up-arrow and move both temperature icons into
  the visible tray, or use the taskbar's system-tray icon settings.
- LegionShell launches NativeSensorHost.exe with --tray, not --taskbar.
  There is no floating window, taskbar overlay or Explorer UI injection.
- Turning monitoring off removes **both** tray icons completely and stops
  hardware polling. No placeholder or OFF icon remains.
- Re-enable monitoring through LegionShell Settings -> Temperature Monitor,
  or right-click the LegionShell Start button and check
  "Show CPU/GPU temperatures". Both controls read the same saved setting.
- After three successful hardware polls with CPU temperature still N/A,
  LegionShell offers to install the **official PawnIO 2.2.0 driver** once.
  The prompt appears only after tray icons and monitoring have started;
  it does not install anything unless you choose Yes and approve Windows UAC.
- If you decline, the prompt is not repeated on subsequent logins. You can
  still choose **Set up CPU sensor access (PawnIO)...** when right-clicking
  either temperature tray icon to retry. This is a system driver, not a
  second desktop monitoring program. The working GPU reader is unchanged.

- If PawnIO is already installed but CPU readings are N/A until you run
  the monitor as administrator, choose **Run temperature monitor as
  administrator...** from the icon menu for a one-session solution.
  StartMenu.exe and Explorer remain non-administrator.
- As an alternative to the service, enable **Run temperature
  monitor as administrator at sign-in** in LegionShell Settings ->
  Temperature Monitor. An explicit in-app warning and one-time Windows UAC
  approval will register a per-user Windows Task Scheduler logon task that
  launches only the bundled NativeSensorHost.exe with highest privileges
  in the current interactive sign-in session. Later sign-ins need no new UAC
  approval. The task requires an administrator Windows account and the
  helper must be installed under protected Program Files. No separate
  application, service, script or globally relaxed PawnIO driver ACLs.
- Unchecking the setting removes the scheduled task after Windows UAC
  approval; this applies at the next sign-in. **Disable automatic elevated
  startup before uninstalling Open-Shell**, so the per-user scheduled task
  is removed. An uninstallation from another Windows account cannot
  reliably remove every user's personal task.

## Architecture

The sensor helper runs out of process using bundled
LibreHardwareMonitorLib 0.9.7-pre722 (pinned prerelease for CPU sensor compatibility testing). No separate LibreHardwareMonitor desktop
program or HWiNFO installation is needed. The experimental HAWK backend
was rolled back because it caused CPU and GPU readings to become unavailable.
The sensor worker does not block Explorer and sensors close when disabled.

Hardware sampling follows the earliest due driver-backed indicator rather
than the fastest RAM or network indicator. Local CPU, GPU and storage groups
are refreshed independently; the paired adaptive temperature policy reads
both enabled temperature channels together when either is due. The optional
service retains the existing compatible pipe message and performs a remote
read only when hardware is due or recovery is required. It can share identical
concurrent requests within 200 ms. Cached values are not counted as new
thermal stability samples; warnings, graph demand and recovery remain active.
The sensor reader traverses the hardware hierarchy once per temperature
selection and reuses sensor arrays for load, power and memory reads. No new
thread, native driver, background process or elevated privilege is introduced.

CPU hardware readings may require the separate **system-level PawnIO
driver**, not another desktop monitor application. The LegionShell installer
includes a copy of the official signed PawnIO 2.2.0 setup as a dormant
file in the existing Open-Shell installation folder. No driver is installed until the
user explicitly chooses Yes in LegionShell and approves Windows UAC.
The bundled setup is verified against the upstream SHA-256 checksum
`1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032`.
This permits offline consent after LegionShell has been installed.
LegionShell does not disable Windows security features to gain access.

CPU readings prefer CPU package/die sensors. If those names are absent,
the reader tries documented CPU core names, then uses the highest actual
temperature reported by the CPU hardware object. It never substitutes
motherboard/ACPI thermal-zone temperatures or invents readings.

Missing CPU values are logged, but they no longer cause the entire sensor
backend to reopen repeatedly and interrupt working GPU readings. There is
no dependency on another monitoring program or WMI publisher.

For genuine missing CPU readings, local diagnostics include available CPU
temperature sensor names at:
%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log
This is a local log, not telemetry.

## Building and validation

GitHub Actions builds the x64 helper and packages it into the x64
Windows installer. CI cannot test a user's hardware readings or
confirm taskbar corner-overflow pinning, which needs desktop testing.

The old overlay and native taskbar child implementation are retained
for manual diagnostics only; neither is launched during normal operation.
The monitor and its installer integration were merged into `master` through
PR #18 on 11 December 2026. CI builds do not establish hardware compatibility:
verify temperatures, one-time driver consent, elevated logon startup and
uninstallation on a Windows 11 desktop before treating the feature as
production-ready.

## Troubleshooting CPU N/A

If GPU temperature works but CPU shows N/A, the CPU may be detected
without permission to read its hardware temperature registers. Choose the
optional **Set up CPU sensor access (PawnIO)...** command in the tray menu
to install the verified bundled driver after explicit consent and Windows UAC.
If enabled, the one-time offer occurs only after three successful CPU sensor
polls return no temperature. It is never triggered just because the backend
failed to start, and it never starts the driver installer without approval.
Declining silences the automatic offer on later logins; GPU monitoring continues.
The setup now verifies the registered kernel-driver service and configured driver
file, not just the installed-app registry entry. After setup it checks whether
the service is running. The manual tray command opens the official interactive
setup even if the package is registered, so an incomplete installation can be
repaired by the user. After verified success, LegionShell reopens sensors once.
If setup or driver status requires a reboot, restart Windows before trying again.
A running driver alone does not prove that CPU temperature registers are readable.

If neither tray icon is visible immediately after a LegionShell upgrade,
check that temperature monitoring is enabled in Settings or via the
LegionShell Start-button context menu, and look under Windows 11's hidden tray
icons. A previous Open-Shell sensor helper may briefly outlive the old Start
Menu process during installation; the current helper waits for it to exit
instead of silently giving up its only launch attempt. The log file below
records startup, mutex handoff, effective settings and UI errors.

If CPU still shows N/A after PawnIO is installed, low-level access may
require an elevated sensor process or CPU-specific support. The driver is
not configured for unrestricted non-administrator access. A successful
build or driver installation does **not** establish that CPU temperatures are
available, and we never invent temperatures. Use **Run temperature monitor as
administrator...** to try the direct backend without uninstalling the optional
service. If CPU temperatures remain missing, collect the fresh local log to
identify the provider and, for direct access, the detected CPU sensors.

PawnIO is a shared Windows system driver. Uninstalling LegionShell removes
its bundled copy of the driver setup but does not automatically uninstall
the system driver, since other programs may depend on it.

The driver is from the official
[PawnIO.Setup 2.2.0 release](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0).
PawnIO is GPL-2.0-licensed software; see its
[source code and license](https://github.com/namazso/PawnIO).
LegionShell does not copy or modify Tray-Temps source code.

The helper now searches nested CPU hardware sensors and logs detected CPU
hardware, sensor names, and values to
`%LOCALAPPDATA%\\OpenShell\\TemperatureMonitor.log` (no network telemetry).
Only actual CPU temperature values are accepted; we do not substitute
motherboard thermal-zone readings or distance-to-limit values.

## Installation directory migration

Current development installers default to `C:\Program Files\LegionShell`. On x64 upgrades from the old standard directory, the installer attempts to retarget existing eligible elevated sensor logon tasks without creating new tasks or changing their principal, arguments or security descriptor. Existing per-user registry preferences remain under OpenShell. Build #366 passed the automated upgrade and task-action checks; actual sign-in and sensor readings still require hardware testing. If a task fails to migrate, reconfigure elevated startup using the existing settings and UAC approval.

### System Information beta hotfix (v0.0.11)

The Graphics tab lists each adapter and its driver version without a redundant processor row. **Copy tab** copies only the current pane. Explicit opening requests receive short, bounded activation retries; real Windows desktop foreground behaviour still needs testing. The selected-tab formatting regression is included in Windows CI.

## Recovery

The active tray retries failed service connections with delays of 1, 2, 4, 8, 16 and then 30 seconds. It uses local sensing where available until reconnection. The local backend follows the same retry schedule after exceptions. Successful reads reset the corresponding retry delay. Disabled monitoring does not start a recovery timer.

After at least three missing samples spanning 15 seconds, the backend probes the affected CPU or GPU group again. Repeated probes back off from 30 seconds to five minutes. A valid reading resets this interval. Recovery does not install drivers, request additional permissions or synthesize readings. A blocked service request times out after 12 seconds on the client. A permanently hung driver can still require intervention.
