# Open-Shell L2K Fork v0.0.2 — Feature Release

**Windows x64 preview · 11 December 2026 · Independent community fork**

This release builds on [L2K Fork v0.0.1](https://github.com/legion2000SR/Open-Shell-Menu/releases/tag/v0.0.1) and the original [Open-Shell project](https://github.com/Open-Shell/Open-Shell-Menu). It preserves the upstream Start menu, Explorer integration and original contributors' credits.

## New in v0.0.2

### Start-button right-click administration tools

The custom Open-Shell Start-button context menu now has these direct Windows shortcuts:

- **Run...** — Windows Run dialog
- **Task Manager**
- **Command Prompt**
- **Command Prompt (Administrator)** — Windows UAC approval
- **Windows PowerShell**
- **Windows PowerShell (Administrator)** — Windows UAC approval

This is the *Open-Shell custom context menu*, not the Microsoft-controlled Win+X menu. The previous context menu items, including Settings, CPU/GPU temperature control and the Win+X shortcut, remain available. Elevated variants use Windows' standard `runas` verb rather than elevating the Start menu or Explorer.

**Implementation:** [PR #23](https://github.com/legion2000SR/Open-Shell-Menu/pull/23).

### System Information from the CPU/GPU tray icons

Right-click **either** temperature-monitor icon and select **System Information...** to open a read-only window inside the bundled sensor helper. It provides sections for:

- System overview and Windows version
- CPU details and reported core/thread counts
- GPU adapters and graphics driver versions
- Memory module size, model and speed
- Motherboard and BIOS details
- Physical disks and local volume capacity/free space
- Network adapter details

**Refresh** re-reads the information; **Copy summary** copies the displayed report locally. Inventory uses Windows Management Instrumentation on demand, does not continuously poll and does not upload hardware details. Individual fields depend on the PC and Windows permissions.

**Implementation:** [PR #21](https://github.com/legion2000SR/Open-Shell-Menu/pull/21).

### Fixed setup extraction for standard Windows users

The installer no longer attempts to write its embedded MSI into `C:\\ProgramData`, a directory that can be unwritable to standard users. It now uses a unique MSI path under the user's temporary directory, checks for failed/partial file writes and removes the extracted MSI after setup. A Windows CI test covers the normal extraction route as well as the explicit extraction command.

**Implementation:** [PR #24](https://github.com/legion2000SR/Open-Shell-Menu/pull/24).

### L2K identity and GitHub attribution in the installer licence

The installer licence-agreement page now displays **Open-Shell L2K Fork**, **legion2000SR**, the fork's GitHub repository and a summary of L2K improvements. This is an independent, community-maintained fork, not an upstream Open-Shell release. The original Classic Shell/Open-Shell attributions and existing licence provisions remain unchanged; the additional section is informational.

**Source:** [L2K repository](https://github.com/legion2000SR/Open-Shell-Menu) · [Licence attribution PR #25](https://github.com/legion2000SR/Open-Shell-Menu/pull/25).

### Build and validation improvements

Windows CI now validates each merged `master` commit, builds the sensor helper and MSI/bootstrapper, verifies x64 MSI extraction in a normal user-temp location, and checks that the compiled MSI licence dialog contains both the fork's GitHub address and the original licence text.

## Continued from v0.0.1

This build retains the branded Windows installer, Windows 11 multi-monitor/DPI/taskbar hardening, Explorer safety checks, integrated CPU/GPU temperature numbers with configurable colours, optional PawnIO sensor setup, and the search-list already-sorted fast path. These are inherited features, **not** all new in v0.0.2.

## Verification and limitations

- Windows build and packaging checks are automated; actual Start-button context-menu interaction, all sensors, varied displays and upgrade behaviour still require on-device testing.
- Administrator Command Prompt and PowerShell require normal Windows UAC approval.
- A controlled end-to-end latency or RAM comparison against upstream has **not** been established. No percentage faster Start-menu claim is made.
- This is a **preview feature release** for Windows x64. Back up existing Open-Shell settings before replacing an earlier installer.
- Download the matching EXE and checksum from the GitHub Release assets. Optional sensor-driver installation is consent-based; do not run a downloaded driver installer without reviewing its approval prompt.

The original Open-Shell project's licences, asset notices and author credits remain applicable. This fork is not official upstream software.
