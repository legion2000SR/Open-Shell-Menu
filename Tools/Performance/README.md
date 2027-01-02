# Open-Shell L2K Fork performance validation

The interactive Windows benchmark in [Measure-OpenShell.ps1](Measure-OpenShell.ps1) collects repeatable measurements of **Start menu visibility latency** and the memory, CPU, handles and threads of `StartMenu.exe`.

## Run on Windows 11

Install and start a development build in your **logged-in desktop**. Configure **Ctrl+Esc** to open Open-Shell, rather than the native Windows Start menu. Close the Start menu before running the script.

From PowerShell:

```powershell
powershell.exe -NoProfile -File .\Tools\Performance\Measure-OpenShell.ps1 -Iterations 100 -IdleSamples 60 -OutputDirectory .\perf-results
```

Run the same script against both the unmodified `master` build and the candidate PR build with the same hardware, display scaling, Windows 11 version, menu skin, search settings and installed programs. Ideally run each build more than once after a warm-up, interleave A/B runs, and compare medians and p95. Record the commit SHA with each result.

The tool emits a JSON summary and CSV process samples. The JSON includes median/p95 keypress-to-visible-window time, idle and during-menu private memory and working set, cumulative CPU usage, and private-memory change during the test.

**Interpretation limits:** the timer measures when `OpenShell.CMenuContainer` becomes a visible Win32 window—not the first rendered pixel or end-to-end search latency. The sampling code aggregates all processes named `StartMenu.exe`. Working set is not equivalent to privately committed memory. Key injection, desktop scheduling, and background activity add noise. Do not compare results gathered on different hardware or claim global performance superiority based on these numbers.

## Release checks

1. Windows build and installer packaging must pass.
2. Run the interactive script on the same Windows 11 installation for both builds.
3. Check Explorer restarts, pinned Start button, opening/closing 100 times, mixed-DPI/multi-monitor placement, menu search results and autocomplete.
4. Compare private-memory growth across repeated opens and extended idle periods.
5. Reject or revise any change with regressions in correctness, memory or p95 latency; a single impressive microbenchmark is insufficient.

## Windows runner comparison

On the desktop performance PR, [Compare-DesktopBuilds.ps1](Compare-DesktopBuilds.ps1) verifies and extracts upstream Open-Shell 4.4.198, LegionShell beta 0.0.20 and the candidate on one disposable Windows runner. Each build gets a warm-up followed by 15 interleaved runs of the settings export command. The workflow records elapsed and process CPU times in the menu comparison CSV.

The packaged upstream executable omits the isolated settings editor command. Only the two LegionShell builds run this second test. Each gets a warm-up and three launches in alternating order. The editor comparison CSV contains time until a window appears, private memory, working set, threads and CPU time over five seconds after three seconds of settling. The workflow reports the median of each column.

Both CSVs are available in the **menu-comparison** artifact. Compare builds within the same run. Neither test measures the click-to-visible Start delay, desktop-wide idle resource use or a physical multi-monitor configuration. Use the interactive procedure above for those checks.


## Upstream comparison protocol

Baseline installers: [Open-Shell 4.4.198](https://github.com/Open-Shell/Open-Shell-Menu/releases/tag/v4.4.198) and [LegionShell 0.0.9](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.9). Use an isolated Windows 11 VM with a clean snapshot or the same dedicated physical test machine. Do not install both simultaneously (shared MSI identifiers and settings). Record the exact versions, keep the same menu style, Immersive skin, DPI, power plan and search configuration. Disable LegionShell temperature monitoring for the comparable core-menu measurement; report its additional costs separately.

For each version, restore the same snapshot, install, reboot, wait for background activity to settle, configure Ctrl+Esc and run:

```powershell
powershell.exe -NoProfile -File .\Tools\Performance\Measure-OpenShell.ps1 -BuildLabel "upstream-4.4.198" -Iterations 100 -WarmupIterations 10 -IdleSamples 120 -OutputDirectory .\perf-results
```

Repeat with label legionshell-0.0.9 and then the candidate build. Copy results out before restoring snapshots. Run each version at least three times, alternating order where practical. The added fields record the StartMenu executable SHA-256 and file version, CPU, Windows build, install directory footprint and idle CPU percentage normalized by logical processor count. CSV now includes individual measured latencies.

Compare median and p95 latency, idle private bytes, working set, idle CPU and installed footprint across runs. These are measurements of the core StartMenu process and directory, not total Explorer overhead, logon delay, cold launch, search latency or sensor usage. Those need separate instrumented tests; do not claim measurements of them from this script. No benchmark result is inferred from a successful build.

## Measuring startup

Exit the LegionShell Start menu first. From the repository root run this in PowerShell.

```powershell
.\Tools\Performance\Measure-Startup.ps1 -TrayWaitSeconds 15
```

The script launches the installed Start menu and leaves it running. Use `-Executable` for a custom installation. The optional `-CloseAfterTest` switch closes the test instance. Timings include launch through settings initialisation, settings and translation loading, controller setup, elapsed time to the message loop, and elapsed time to a successful window response. The response check polls every 10 ms. These figures do not measure the first painted menu frame.

On Windows 11 with the tray installed, the helper logs tray setup, first poll and first valid reading against the same stopwatch origin in `%LOCALAPPDATA%\OpenShell\TemperatureMonitor.log`. Disabled monitoring or missing sensors can leave later events absent. Compare repeated runs on the same machine, keeping the first cold run separate.

### Comparing startup settings costs

Run the profiler with `-SignIn -CloseAfterTest` to exercise the controller's `-startup` path. Repeat with `-FullSettings` for the previous full settings and translation load. The switches only affect the launched process. Use an account with AutoStart enabled and no configured delay for timing comparisons. SettingsAndTranslationsMs measures the controller's settings work. It excludes Explorer's separate initialisation and the configured delay. MessageLoopMs includes that delay. Alternate modes and compare medians on the same machine.

## Isolated comparison on Windows runners

Same-repository desktop feature PRs run Compare-DesktopBuilds.ps1. The script verifies pinned SHA-256 digests for upstream 4.4.198 and the v0.0.23 beta, then extracts the packages beside the candidate. It collects settings export results for all three builds and editor results for the two LegionShell builds.

MenuProbe.cpp loads each extracted upstream, beta and candidate menu DLL in a new process with an in-process taskbar window. It uses the no-hook menu path. Each of two runs per build records a first open and 50 subsequent opens. The timer starts before ToggleStartMenu and stops after confirming a visible menu window and calling UpdateWindow. Order is upstream, beta, candidate, candidate, beta, upstream. The runner reports median and nearest-rank p95 of 100 warm opens per build. After 10 warm opens and again after the remaining 40 opens, it measures private memory and process, GDI and USER handles. These paired snapshots help identify resource growth rather than treating expected warm-up caching as a leak. They report growth; they are not a leak detector or a hard performance gate.

After the last close, the probe waits five seconds, then measures ten seconds of process CPU time and samples private memory and working set. The repeated idle values in menu-opens.csv describe the whole run. Average once per run. Idle CPU is process time in milliseconds, so a zero can reflect timer resolution.

These measurements include the test host and DLL. They exclude keyboard dispatch, Explorer, the sensor service, a physical display and desktop composition timing. Keep the interactive Windows 11 check for user-visible latency, Explorer recovery and desktop resource usage.
