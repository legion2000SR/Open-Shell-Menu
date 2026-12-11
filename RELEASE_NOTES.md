# Open-Shell — L2K Fork v0.0.1

**First L2K preview release · Windows x64 · 11 December 2026**

This is an independently maintained fork of the [Open-Shell project](https://github.com/Open-Shell/Open-Shell-Menu), not an official upstream release. The comparison below describes **additional functionality and source-level fixes relative to upstream**, not a measured performance win.

## What's improved compared with upstream Open-Shell

| Area | L2K Fork addition or change | Evidence / qualification |
| --- | --- | --- |
| Windows 11 multi-monitor taskbars | Start-button positioning follows the taskbar's actual monitor and dimensions, with refresh on DPI and display changes | Merged Windows 11 hardening work (PRs #10–#15 and #18); mixed-DPI hardware regression tests are still recommended |
| Explorer integration safety | Additional Explorer-window ownership validation, safer hook initialisation and defensive handling of failed image and animation resource loading | Source-level hardening; no numerical crash-rate claim |
| CPU and GPU temperatures | Two independently configurable numeric temperature icons in the Windows notification area, with colours, thresholds and a 1–30 second update interval | Integrated x64 sensor host; sensor support varies by hardware |
| Sensor security | Separate sensor-helper process, optional official PawnIO setup with explicit consent, optional elevation of the helper instead of Explorer | Does not silently install the driver; automatic elevated startup needs real-device verification |
| Start menu search | Avoid full sorts when program and autocomplete lists are already ordered | PR #19; no validated claim about end-to-end Windows 11 menu-open latency |
| Performance visibility | New interactive Windows 11 benchmark for Ctrl+Esc-to-visible-menu latency, private memory, working set, CPU time, handles and threads | `Tools/Performance/Measure-OpenShell.ps1`; measure on the same machine and settings before comparisons |
| Build diagnostics | Additional CI installer and benchmark validation | Windows CI compilation, bootstrapper/MSI extraction and PowerShell syntax checks passed |

## Installation

Download the `OpenShellSetup_0_0_1-pr-8d6fc3f.exe` Windows x64 installer attached to this preview release. The name reflects the validated build commit and the first-release package version. Back up Open-Shell settings before upgrading. This development-line binary was built from commit `8d6fc3fa953b089f419966a9d851f05c1cbc68dc`; the release tag points to the subsequent merged source tree.

Temperature-monitor CPU readings may require access through the separately offered PawnIO driver and helper elevation. Read [Temperature Monitor documentation](Tools/TemperatureMonitor/README.md) before enabling optional elevated startup.

## Build and verification

- Windows CI run [#48806739368](https://github.com/legion2000SR/Open-Shell-Menu/actions/runs/48806739368): **passed**.
- Build and packaging checks passed; this is **not** proof of compatibility with every Windows 11 configuration.
- Interactive opening latency, CPU/GPU sensor support on every machine, long-term memory use and unattended elevated sign-in are not fully tested.
- **No absolute RAM saving, speedup percentage or claim of being faster than upstream** is made without matched Windows measurements.

For details see [CHANGELOG.md](CHANGELOG.md), [Windows 11 validation](docs/windows11-validation.md), and the [performance guide](Tools/Performance/README.md).
