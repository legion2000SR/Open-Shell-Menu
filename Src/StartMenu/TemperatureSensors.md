# Native temperature sensors — implementation status

The C++ backend in `Src/StartMenu/TemperatureSensors.h/.cpp` is a **first stage**, not a finished Open-Shell feature.

- NVIDIA GPU: reads the first NVML GPU's temperature through `nvml.dll` provided by the installed NVIDIA driver. No external monitoring application required.
- CPU: currently returns unavailable. Windows does not expose a reliable universal CPU package-temperature API; Intel/AMD hardware access needs a separately reviewed, safe backend. Do **not** infer CPU package temperature from ACPI thermal zones.
- AMD/Intel GPU: currently returns unavailable.
- The files are not yet included in the Visual Studio project, installer, settings UI, or taskbar rendering loop.
- The existing PowerShell prototype remains separate and unchanged.
- No Windows compile or runtime verification has been performed for this C++ backend.

## Integration requirements

1. Add the native sources to the correct Visual Studio project and verify x64/x86 builds.
2. Move sensor polling off Explorer's UI thread and rate-limit it (default 2 seconds).
3. Expose a settings group for enable/disable, CPU/GPU visibility, update interval, colours and warnings.
4. Implement a stable Windows 11 taskbar-adjacent display without unsupported Explorer injection.
5. Verify no DLL search-path hijacking, no untrusted driver installation, safe unload, and multi-GPU selection.
6. Run CI and test on Windows 11 24H2/25H2 with DPI changes, Explorer restarts and suspend/resume.

Do not represent this initial backend as an installable or working CPU/GPU temperature monitor.
