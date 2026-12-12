# Open-Shell L2K Fork v0.0.3 — Maintenance Release

**Windows x64 preview · 12 December 2026 · Independent community fork**

v0.0.3 is a **maintenance reissue of the v0.0.2 feature set**, freshly built from the latest verified `master` source. There are **no additional application features** compared with v0.0.2. This separate release provides a new installer version and a clean release asset while retaining the licence-attribution and installer-extraction fixes already included in v0.0.2.

## Included features and fixes (introduced in v0.0.2)

- **Start-button right-click tools:** Run, Task Manager, Command Prompt, Command Prompt (Administrator), Windows PowerShell and Windows PowerShell (Administrator). Administrator entries use the standard UAC prompt, not elevation of Explorer.
- **System Information from temperature tray:** right-click either CPU/GPU icon to open on-demand hardware details for CPU, GPU, memory, motherboard/BIOS, disks, Windows and network adapters. Includes Refresh and Copy summary. No background inventory collection or network upload.
- **Installer-extraction repair:** temporary MSI files are created under the current Windows user's `%TEMP%`, rather than the potentially unwritable `C:\ProgramData`, and partial writes are detected.
- **Installer licence attribution:** credits **Open-Shell L2K Fork**, **legion2000SR**, and <https://github.com/legion2000SR/Open-Shell-Menu>, plus a summary of fork work. Original Classic Shell/Open-Shell author credits and licence text remain unchanged.
- **Windows CI checks:** x64 MSI extraction; normal user-temp extraction and cleanup; mandatory fork URL and original licence text embedded in the MSI.

## Retained from v0.0.1

Windows 11 taskbar and Explorer stability improvements, mixed-DPI and multi-monitor handling, CPU/GPU tray temperatures and colour controls, optional sensor access via PawnIO, L2K branding, and sorted-program-list search optimisation remain present.

## Validation and limitations

The release workflow requires a successful Windows build of the exact release source commit and downloads the installer from that specific build. Compilation, MSI licence content and extraction smoke tests are automated. **Interactive installation and user-interface behaviour on individual Windows PCs have not been fully verified**; this is still a prerelease preview.

No measured across-the-board Start-menu latency or memory advantage over upstream Open-Shell is claimed. The Open-Shell L2K Fork is an independent derivative, not an official upstream Open-Shell release.

## Changes since v0.0.2

**No functional source changes.** This is a versioned rebuild of the validated v0.0.2 code with updated release documentation. For the original feature-level details, see [v0.0.2 release notes](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.2).
