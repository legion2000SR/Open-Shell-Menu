using System.Windows.Forms;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;

// Shell tools have their own short-lived STA and never start sensor polling.
if (args is ["--folder-menu"] or ["--verify-taskbar-tools"])
{
    string mode = args[0];
    var toolsThread = new Thread(() =>
    {
        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (mode == "--verify-taskbar-tools")
                Environment.ExitCode = TaskbarFolders.Verify() && TaskbarLayout.Verify() ? 0 : 1;
            else TaskbarFolders.Show();
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Taskbar tools: " + error);
            if (mode != "--verify-taskbar-tools") MessageBox.Show(error.Message,"LegionShell");
            Environment.ExitCode = 1;
        }
    });
    toolsThread.SetApartmentState(ApartmentState.STA);
    toolsThread.Start();
    toolsThread.Join();
    return;
}

if (args is ["--sensor-service"])
{
    System.ServiceProcess.ServiceBase.Run(new SensorService());
    return;
}
if (args is ["--install-sensor-service"] or ["--uninstall-sensor-service"])
{
    Environment.ExitCode = SensorServiceSetup.Configure(args[0] == "--install-sensor-service");
    return;
}
if (args is ["--verify-sensor-disconnect"])
{
    // Exit with an open pipe to exercise loss of a tray process.
    var client = new SensorServiceClient();
    Environment.Exit(client.TryRead(1, default, out _) ? 0 : 1);
}
if (args is ["--verify-sensor-service"])
{
    Environment.ExitCode = SensorServiceClient.Verify() ? 0 : 1;
    return;
}

// Prefer the ordinary tray when the machine service provides sensor access.
// Leave the per-user task intact for users who later remove the service.
if (args.Contains("--tray") && !SensorServiceSetup.MonitorInstalled) return;
if (args.Contains("--scheduled") && SensorServiceSetup.Installed) return;

// Installer-only migration of existing elevated tasks; never create a new task.
if (args.Contains("--migrate-startup-tasks", StringComparer.OrdinalIgnoreCase))
{
    bool tasksMigrated = ElevatedStartupTask.MigrateLegacyTasks();
    bool directoryRetired = ElevatedStartupTask.RetireLegacyDirectory();
    Environment.ExitCode = tasksMigrated && directoryRetired ? 0 : 1;
    return;
}

// Internal UAC-authorised entry point for registering/removing the elevated
// interactive sensor logon task. Do this before acquiring the tray mutex.
int startupCommandIndex = Array.FindIndex(args,
    arg => arg.Equals("--configure-startup", StringComparison.OrdinalIgnoreCase));
if (startupCommandIndex >= 0)
{
    bool valid = startupCommandIndex + 2 < args.Length &&
        (args[startupCommandIndex + 1].Equals("enable", StringComparison.OrdinalIgnoreCase) ||
         args[startupCommandIndex + 1].Equals("disable", StringComparison.OrdinalIgnoreCase));
    Environment.ExitCode = valid && ElevatedStartupTask.Configure(
        args[startupCommandIndex + 1].Equals("enable", StringComparison.OrdinalIgnoreCase),
        args[startupCommandIndex + 2]) ? 0 : 1;
    return;
}

// Verify the portable driver payload without starting a hardware session.
if (args.Contains("--verify-hawk-payload", StringComparer.OrdinalIgnoreCase))
{
    bool verified = HawkSensorBackend.Verify();
    TemperatureDiagnostics.Log("Embedded HAWK driver verification: " + (verified ? "passed" : "FAILED"));
    Environment.ExitCode = verified ? 0 : 1;
    return;
}

// Exercise the real published sensor session before the installer is built.
// CI checks that Open/Read/Close do not throw; a VM need not report temperatures.
if (args.Contains("--verify-hawk-session", StringComparer.OrdinalIgnoreCase))
{
    try
    {
        Environment.ExitCode = HawkSensorBackend.VerifySession() ? 0 : 1;
    }
    catch (Exception error)
    {
        TemperatureDiagnostics.Log("HAWK session self-check failed: " + error);
        Environment.ExitCode = 1;
    }
    return;
}

// A single, whitelisted WMI query in an isolated helper process. The
// regular tray window launches this worker for each hardware category and
// kills it at a deadline if the WMI provider becomes unresponsive.
int systemInfoProbeIndex = Array.FindIndex(args,
    arg => arg.Equals("--system-info-probe", StringComparison.OrdinalIgnoreCase));
if (systemInfoProbeIndex >= 0)
{
    if (systemInfoProbeIndex + 2 >= args.Length ||
        !int.TryParse(args[systemInfoProbeIndex + 1], out int probe))
    {
        Environment.ExitCode = 2;
        return;
    }
    Environment.ExitCode = SystemInformationForm.WriteProbeResult(
        probe, args[systemInfoProbeIndex + 2]);
    return;
}

// CI regression: a simulated hung WMI provider must stop at the deadline,
// with a valid timeout status, instead of permanently holding the viewer.
if (args.Contains("--verify-system-info-timeout", StringComparer.OrdinalIgnoreCase))
{
    bool timedOutSafely = SystemInformationForm.VerifyTimeoutAsync()
        .GetAwaiter().GetResult();
    Environment.ExitCode = timedOutSafely ? 0 : 1;
    TemperatureDiagnostics.Log("WMI timeout regression check: " +
        (timedOutSafely ? "passed" : "FAILED"));
    return;
}

// CI regression: Overview must include every graphics adapter returned by
// Windows WMI, not just the first adapter, without starting sensor polling.
if (args.Contains("--verify-system-info-gpus", StringComparer.OrdinalIgnoreCase))
{
    bool complete = SystemInformationForm.VerifyOverviewGraphicsAdapters();
    Environment.ExitCode = complete ? 0 : 1;
    TemperatureDiagnostics.Log("System Information multi-GPU overview regression: " +
        (complete ? "passed" : "FAILED"));
    return;
}

// Test tab-specific formatting on an STA thread without touching the clipboard.
if (args.Contains("--verify-system-info-copy", StringComparer.OrdinalIgnoreCase))
{
    bool passed = false;
    var testThread = new Thread(() =>
    {
        try { passed = SystemInformationForm.VerifySelectedTabCopy() && TemperatureHistory.Verify() && Indicator.Verify() && WidgetFeed.Verify(); }
        catch (Exception error) { TemperatureDiagnostics.Log("Tab copy regression: " + error); }
    });
    testThread.SetApartmentState(ApartmentState.STA);
    testThread.Start();
    testThread.Join();
    Environment.ExitCode = passed ? 0 : 1;
    return;
}

// A standalone, on-demand hardware information viewer. This launches no
// temperature monitoring and does not compete for the tray mutex. Use an STA
// UI thread so Windows Forms clipboard operations work correctly.
if (args.Contains("--system-info", StringComparer.OrdinalIgnoreCase))
{
    // The tray owns the live sample buffer, including when elevated.
    if (TemperatureTray.TryShowExistingViewer()) return;
    var uiThread = new Thread(() =>
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SystemInformationForm());
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("System Information viewer failed: " + error);
            Environment.ExitCode = 1;
        }
    });
    uiThread.SetApartmentState(ApartmentState.STA);
    uiThread.Start();
    uiThread.Join();
    return;
}

// Exercise the real menu action on an STA thread, as in the running tray.
// Testing only menu labels previously allowed a broken click or invisible
// viewer to pass a Windows CI run.
if (args.Contains("--verify-tray-menu", StringComparer.OrdinalIgnoreCase))
{
    int verificationExitCode = 1;
    var verifyThread = new Thread(() =>
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var tray = new TemperatureTray(0, verifyMenuOnly: true);
            using var dispatcher = new Control();
            _ = dispatcher.Handle;
            // Test using a REAL Windows Forms message pump. The previous
            // direct callback ran before Application.Run and could never
            // reliably exercise one-shot WinForms timers / foreground focus.
            dispatcher.BeginInvoke((Action)(() =>
            {
                try
                {
                    bool glyphsValid = TemperatureMenuRenderer.VerifyCommandGlyphs();
                    TemperatureDiagnostics.Log("Temperature tray command glyph checks: " +
                        (glyphsValid ? "passed" : "FAILED"));
                    bool valid = glyphsValid && tray.VerifySystemInformationClick();
                    TemperatureDiagnostics.Log("System Information tray click self-check: " +
                        (valid ? "passed" : "FAILED") + "; binary=" + Environment.ProcessPath);
                    verificationExitCode = valid ? 0 : 1;
                }
                catch (Exception error)
                {
                    TemperatureDiagnostics.Log("Tray menu first-click action failed: " + error);
                }
                finally { tray.ExitThread(); }
            }));
            Application.Run(tray);
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Tray menu click verification failed: " + error);
        }
    });
    verifyThread.SetApartmentState(ApartmentState.STA);
    verifyThread.Start();
    verifyThread.Join();
    Environment.ExitCode = verificationExitCode;
    return;
}

// Verify MSI-style shutdown of the already-running helper. In particular,
// an elevated helper with parentPid=0 must not remain live while Windows
// Installer swaps it out and registers tray icons from a .rbf rollback path.
// No sensor access or driver installation occurs in this test.
if (args.Contains("--verify-tray-shutdown", StringComparer.OrdinalIgnoreCase))
{
    int verificationExitCode = 1;
    var verifyThread = new Thread(() =>
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var tray = new TemperatureTray(0, verifyMenuOnly: true);
            using var dispatcher = new Control();
            _ = dispatcher.Handle;
            using var watchdog = new System.Windows.Forms.Timer { Interval = 3000 };
            watchdog.Tick += (_, _) =>
            {
                watchdog.Stop();
                TemperatureDiagnostics.Log(
                    "Tray installer shutdown signal did not exit within 3 seconds.");
                tray.ExitThread();
            };
            watchdog.Start();
            dispatcher.BeginInvoke((Action)(() =>
            {
                if (!tray.SignalInstallerShutdownForTest())
                {
                    TemperatureDiagnostics.Log(
                        "Tray installer shutdown event could not be signalled.");
                    tray.ExitThread();
                }
            }));
            Application.Run(tray);
            watchdog.Stop();
            verificationExitCode = tray.InstallerShutdownReceived ? 0 : 1;
            TemperatureDiagnostics.Log("Installer tray shutdown self-check: " +
                (verificationExitCode == 0 ? "passed" : "FAILED"));
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Installer tray shutdown regression failed: " + error);
        }
    });
    verifyThread.SetApartmentState(ApartmentState.STA);
    verifyThread.Start();
    verifyThread.Join();
    Environment.ExitCode = verificationExitCode;
    return;
}

// Verify exact MSI .rbf matching AND actual backup/targeted deletion using
// a temporary private HKCU fixture. Never touch real NotifyIconSettings in CI.
if (args.Contains("--verify-tray-history", StringComparer.OrdinalIgnoreCase))
{
    bool valid = LegacyTrayHistory.VerifyMatching() &&
        LegacyTrayHistory.VerifyIsolatedCleanup();
    Environment.ExitCode = valid ? 0 : 1;
    TemperatureDiagnostics.Log("LegionShell stale notification cleanup matching: " +
        (valid ? "passed" : "FAILED"));
    return;
}

// Observe external writes and key creation/deletion without touching actual settings.
if (args.Contains("--verify-adaptive-polling", StringComparer.OrdinalIgnoreCase))
{
    Environment.ExitCode = AdaptiveTemperaturePolling.Verify() ? 0 : 1;
    return;
}

if (args.Contains("--verify-monitor-settings-watch", StringComparer.OrdinalIgnoreCase))
{
    try
    {
        Environment.ExitCode = MonitorSettingsWatcher.Verify() ? 0 : 1;
    }
    catch (Exception error)
    {
        TemperatureDiagnostics.Log("Monitor options notification check failed: " + error);
        Environment.ExitCode = 1;
    }
    return;
}

// Regression for missing CPU icons after MSI upgrades. The test uses
// predictable -- placeholders (no sensor drivers) and invokes the real
// Refresh temperature tray icons menu command on an STA thread.
if (args.Contains("--verify-tray-icons", StringComparer.OrdinalIgnoreCase))
{
    int verificationExitCode = 1;
    var verifyThread = new Thread(() =>
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var tray = new TemperatureTray(0, verifyIconsOnly: true);
            try
            {
                bool valid = tray.VerifyTrayIconRecovery();
                TemperatureDiagnostics.Log("CPU/GPU tray icon recovery self-check: " +
                    (valid ? "passed" : "FAILED"));
                verificationExitCode = valid ? 0 : 1;
            }
            finally { tray.ExitThread(); }
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("CPU/GPU tray icon regression check failed: " + error);
        }
    });
    verifyThread.SetApartmentState(ApartmentState.STA);
    verifyThread.Start();
    verifyThread.Join();
    Environment.ExitCode = verificationExitCode;
    return;
}

// Open-Shell owns this helper. Sensor polling stays outside Explorer.
bool nativeMode = args.Contains("--native", StringComparer.OrdinalIgnoreCase);
bool taskbarMode = args.Contains("--taskbar", StringComparer.OrdinalIgnoreCase);
bool trayMode = args.Contains("--tray", StringComparer.OrdinalIgnoreCase);
string mutexName = trayMode
    ? @"Local\OpenShellTemperatureTray"
    : taskbarMode ? @"Local\OpenShellTemperatureTaskbar"
    : nativeMode ? @"Local\OpenShellTemperaturePublisher"
    : @"Local\OpenShellTemperatureMonitor";
using var instance = new Mutex(true, mutexName, out var firstInstance);
if (!firstInstance)
{
    // The scheduled elevated helper may arrive after the normal tray was
    // started by StartMenu.exe. Ask that normal tray to release the mutex
    // before we wait. Never kill Explorer or StartMenu to take over.
    if (trayMode)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    try
                    {
                        using var handoff = EventWaitHandle.OpenExisting(
                            ElevatedStartupTask.HandoffEventName);
                        handoff.Set();
                        TemperatureDiagnostics.Log(
                            "Elevated sensor process requested normal tray handoff.");
                        break;
                    }
                    catch (WaitHandleCannotBeOpenedException)
                    {
                        Thread.Sleep(100);
                    }
                }
            }
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Sensor tray handoff request unavailable: " +
                error.GetType().Name);
        }
    }
    // A Windows Installer upgrade can start the new StartMenu process
    // before the OLD sensor helper notices its previous parent has exited.
    // Returning immediately here loses BOTH tray icons for the whole
    // session: StartMenu only launches this helper once. Wait briefly
    // for the previous helper to release the named mutex instead.
    TemperatureDiagnostics.Log("Sensor helper already running; awaiting previous instance during restart.");
    try
    {
        firstInstance = instance.WaitOne(TimeSpan.FromSeconds(12));
    }
    catch (AbandonedMutexException)
    {
        // The previous instance terminated without releasing ownership.
        firstInstance = true;
    }

    if (!firstInstance)
    {
        TemperatureDiagnostics.Log("Previous sensor helper still active after restart grace period.");
        return;
    }

    TemperatureDiagnostics.Log("Acquired sensor helper mutex after previous process exited.");
}

int parentPid = 0;
for (int i = 0; i + 1 < args.Length; i++)
{
    if (args[i].Equals("--parent", StringComparison.OrdinalIgnoreCase))
        int.TryParse(args[i + 1], out parentPid);
}

if (trayMode)
{
    // WinForms NotifyIcon menus and dialogs must live on a single STA
    // message-pump thread. The previous top-level entry point could run MTA,
    // which was not a reliable environment for showing the hardware viewer.
    var trayThread = new Thread(() =>
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, error) =>
            TemperatureDiagnostics.Log("Tray UI exception: " + error.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, error) =>
            TemperatureDiagnostics.Log("Tray unhandled exception: " + error.ExceptionObject);
        TemperatureDiagnostics.Log($"Starting STA system tray monitor; parent={parentPid}, pid={Environment.ProcessId}");
        try
        {
            Application.Run(new TemperatureTray(parentPid));
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Tray application failed: " + error);
        }
    });
    trayThread.SetApartmentState(ApartmentState.STA);
    trayThread.Start();
    trayThread.Join();
}
else if (nativeMode)
{
    // Retained for manual diagnostics of the experimental Explorer child.
    NativeTaskbarPublisher.Run(parentPid);
}
else
{
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    // Create the window before touching the sensor driver. Opening hardware
    // synchronously here could block the only UI thread indefinitely.
    TemperatureDiagnostics.Log($"Starting UI: taskbar={taskbarMode}, parent={parentPid}, pid={Environment.ProcessId}");
    Application.ThreadException += (_, error) =>
        TemperatureDiagnostics.Log("UI thread exception: " + error.Exception);
    AppDomain.CurrentDomain.UnhandledException += (_, error) =>
        TemperatureDiagnostics.Log("Unhandled exception: " + error.ExceptionObject);
    try
    {
        Application.Run(new TemperatureWidget(null, parentPid, taskbarMode));
    }
    catch (Exception error)
    {
        TemperatureDiagnostics.Log("Application.Run failed: " + error);
    }
}

internal sealed record SensorSnapshot(float? Cpu, float? Gpu, string CpuName, string GpuName)
{
    internal float?[]? Metrics { get; init; }
    internal float? At(int i) => i switch { 0 => Cpu, 1 => Gpu, _ => Metrics?[i] };
    public static readonly SensorSnapshot Unavailable = new(null, null, "CPU", "GPU");

    // Preserve other groups only until their own deadlines; never use an
    // unrequested group's null as a new reading. On a backend failure the
    // owner explicitly replaces this cache with Unavailable.
    internal SensorSnapshot MergeGroups(SensorSnapshot fresh, int groups, int requestedMask)
    {
        if ((groups & requestedMask & Indicator.AllGroups) == (requestedMask & Indicator.AllGroups)) return fresh;
        var merged = new SensorSnapshot((groups & 1) != 0 ? fresh.Cpu : Cpu,
            (groups & 2) != 0 ? fresh.Gpu : Gpu,
            (groups & 1) != 0 ? fresh.CpuName : CpuName,
            (groups & 2) != 0 ? fresh.GpuName : GpuName);
        if (requestedMask < 128) return merged;
        var data = new float?[Indicator.Defaults.Length];
        for (int i = 2; i < data.Length; i++)
        {
            int backend = Indicator.Defaults[i].Backend;
            if ((backend & requestedMask) != 0)
                data[i] = (backend & groups) != 0 ? fresh.At(i) : At(i);
        }
        return merged with { Metrics = data };
    }
}

internal static class SensorReader
{
    private static readonly string[] CpuPreferredNames =
    {
        "CPU Package", "CPU (Tctl/Tdie)", "Core (Tctl/Tdie)",
        "CPU Tctl/Tdie", "Tdie", "CPU Core", "Core Max",
        "Core Average", "Package"
    };

    public static SensorSnapshot Read(Computer computer, bool extended = false, int groups = 7)
    {
        float? cpu = null, gpu = null;
        string cpuName = "CPU", gpuName = "GPU";
        int gpuPriority = -1;
        IHardware? mainGpu = null, mainCpu = null;
        float? drive = null;
        int prioritySeen = -1;

        foreach (var hardware in computer.Hardware)
        {
            int group = hardware.HardwareType switch
            {
                HardwareType.Cpu => 1,
                HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => 2,
                HardwareType.Storage => 4,
                _ => 0
            };
            if ((group & groups) == 0) continue;
            hardware.Update();
            UpdateSubHardware(hardware);

            if (hardware.HardwareType == HardwareType.Cpu)
            {
                // Search both root CPU sensors and nested CPU hardware objects.
                // Some backends expose package temperature only in SubHardware.
                mainCpu ??= hardware;
                var candidate = SelectTemperature(hardware, true);
                if (candidate is { Value: float degrees } && !cpu.HasValue)
                {
                    mainCpu = hardware;
                    cpu = degrees;
                    cpuName = hardware.Name + " - " + candidate.Name;
                }
            }
            else if (hardware.HardwareType is HardwareType.GpuNvidia or
                HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                var candidate = SelectTemperature(hardware, false)?.Value;
                int priority = hardware.HardwareType == HardwareType.GpuIntel ? 1 : 2;
                if (priority > prioritySeen)
                {
                    mainGpu = hardware;
                    prioritySeen = priority;
                }
                if (candidate.HasValue && priority > gpuPriority)
                {
                    gpu = candidate;
                    mainGpu = hardware;
                    gpuPriority = priority;
                    gpuName = hardware.Name;
                }
            }
            else if (extended && hardware.HardwareType == HardwareType.Storage)
            {
                foreach (var sensor in hardware.Sensors)
                    if (sensor.SensorType == SensorType.Temperature && sensor.Value is float t &&
                        t is >= 0 and <= 150 && (!drive.HasValue || t > drive)) drive = t;
            }
        }
        var result = new SensorSnapshot(cpu, gpu, cpuName, gpuName);
        if (!extended) return result;
        // LibreHardwareMonitor can allocate a sensor-array snapshot for each
        // Sensors access. Reuse one array per selected adapter per read.
        var cpuSensors = mainCpu?.Sensors;
        var gpuSensors = mainGpu?.Sensors;
        var values = new float?[Indicator.Defaults.Length];
        values[2] = Find(cpuSensors, SensorType.Load, "CPU Total");
        values[3] = Find(gpuSensors, SensorType.Load, "GPU Core", "GPU D3D 3D", "D3D 3D");
        values[5] = Find(gpuSensors, SensorType.Load, "GPU Memory");
        if (!values[5].HasValue && Find(gpuSensors, SensorType.Data, "GPU Memory Total") is float total && total > 0 &&
            Find(gpuSensors, SensorType.Data, "GPU Memory Used") is float used && used <= total)
            values[5] = 100 * used / total;
        values[6] = Find(cpuSensors, SensorType.Power, "CPU Package", "Package", "CPU Package Power");
        values[7] = Find(gpuSensors, SensorType.Power, "GPU Package", "GPU Power", "GPU PPT");
        values[10] = Find(gpuSensors, SensorType.Fan, "*");
        values[11] = drive;
        return result with { Metrics = values };
    }

    private static void UpdateSubHardware(IHardware hardware)
    {
        foreach (var child in hardware.SubHardware)
        {
            child.Update();
            UpdateSubHardware(child);
        }
    }

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hardware, int depth)
    {
        foreach (var sensor in hardware.Sensors)
            yield return sensor;

        // Limit recursion defensively. Hardware sensor hierarchies are shallow.
        if (depth >= 4) yield break;
        foreach (var child in hardware.SubHardware)
            foreach (var sensor in EnumerateSensors(child, depth + 1))
                yield return sensor;
    }

    private static readonly string[] GpuPreferredNames =
        { "GPU Core", "GPU Temperature", "GPU Package" };

    // One bounded pass over the hardware tree, without iterator chains,
    // LINQ materialisation or a new array of preferred names on each poll.
    private static ISensor? SelectTemperature(IHardware hardware, bool cpu)
    {
        var names = cpu ? CpuPreferredNames : GpuPreferredNames;
        int bestRank = names.Length;
        ISensor? preferred = null, hottest = null;
        ScanTemperatures(hardware, 0, names, cpu, ref bestRank, ref preferred, ref hottest);
        return preferred ?? hottest;
    }

    private static void ScanTemperatures(IHardware hardware, int depth, string[] names, bool cpu,
        ref int rank, ref ISensor? preferred, ref ISensor? hottest)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (!IsTemperature(sensor)) continue;
            for (int i = 0; i < rank; i++)
                if (sensor.Name.Equals(names[i], StringComparison.OrdinalIgnoreCase))
                {
                    preferred = sensor;
                    rank = i;
                    if (rank == 0) return;
                    break;
                }
            // CPU fallback must be a real core/die measurement, not TjMax delta.
            if (cpu && preferred == null &&
                !sensor.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase) &&
                !sensor.Name.Contains("Delta", StringComparison.OrdinalIgnoreCase) &&
                !sensor.Name.Contains("Offset", StringComparison.OrdinalIgnoreCase) &&
                (hottest == null || sensor.Value!.Value > hottest.Value!.Value))
                hottest = sensor;
        }
        if (depth >= 4) return;
        foreach (var child in hardware.SubHardware)
        {
            ScanTemperatures(child, depth + 1, names, cpu, ref rank, ref preferred, ref hottest);
            if (rank == 0) return;
        }
    }

    private static bool IsTemperature(ISensor sensor) =>
        sensor.SensorType == SensorType.Temperature &&
        sensor.Value is float degrees && float.IsFinite(degrees) &&
        degrees >= 0 && degrees <= 150;

    private static float? Find(ISensor[]? sensors, SensorType type, string first,
        string? second = null, string? third = null)
    {
        if (sensors == null) return null;
        int best = 3;
        float? value = null;
        foreach (var sensor in sensors)
        {
            if (sensor.SensorType != type || sensor.Value is not float v || !float.IsFinite(v) ||
                v < 0 || (type == SensorType.Load && v > 100)) continue;
            int rank = first == "*" || sensor.Name.Equals(first, StringComparison.OrdinalIgnoreCase) ? 0 :
                second != null && sensor.Name.Equals(second, StringComparison.OrdinalIgnoreCase) ? 1 :
                third != null && sensor.Name.Equals(third, StringComparison.OrdinalIgnoreCase) ? 2 : 3;
            if (rank >= best) continue;
            if (rank == 0) return v;
            best = rank;
            value = v;
        }
        return value;
    }

    // Diagnostic output for the installed GPU backend. This records names and
    // sensor availability without requiring an external monitoring program.
    internal static string DescribeMissingGpu(Computer computer)
    {
        var devices = computer.Hardware.Where(h => h.HardwareType is
            HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            .ToArray();
        if (devices.Length == 0)
            return "No GPU device enumerated by the sensor backend.";

        return string.Join(" | ", devices.Select(device =>
        {
            var readings = EnumerateSensors(device, 0)
                .Where(s => s.SensorType == SensorType.Temperature)
                .Take(16)
                .Select(s => s.Name + "=" +
                    (s.Value.HasValue ? s.Value.Value.ToString("0.0") : "null"));
            return device.Name + ": " +
                string.Join("; ", readings.DefaultIfEmpty("(no temperature sensors)"));
        }));
    }

    // Called once per minute only when CPU reading is missing.
    // Keep it local to the user's PC; never upload sensor or machine details.
    internal static string DescribeMissingCpu(Computer computer)
    {
        var cpu = computer.Hardware.Where(h => h.HardwareType == HardwareType.Cpu)
            .ToArray();
        if (cpu.Length == 0)
        {
            string hardware = string.Join(", ",
                computer.Hardware.Take(12).Select(h => h.Name + " (" + h.HardwareType + ")"));
            return "No CPU hardware enumerated. Detected: " +
                (hardware.Length > 0 ? hardware : "(none)") +
                ". CPU sensors may require access to a hardware monitoring driver.";
        }

        var descriptions = new List<string>();
        foreach (var device in cpu)
        {
            var readings = EnumerateSensors(device, 0)
                .Where(s => s.SensorType == SensorType.Temperature)
                .Take(24)
                .Select(s => s.Name + "=" +
                    (s.Value.HasValue ? s.Value.Value.ToString("0.0") : "null"));
            descriptions.Add(device.Name + ": " +
                string.Join("; ", readings.DefaultIfEmpty("(no temperature sensors)")));
        }
        return string.Join(" | ", descriptions) +
            ". If no actual CPU temperature is available, check hardware driver access.";
    }
}
