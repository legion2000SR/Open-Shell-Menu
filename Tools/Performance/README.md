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

CI only parses the PowerShell benchmark script and builds the Windows software. It does not simulate an interactive Explorer desktop or publish an invented latency score.
