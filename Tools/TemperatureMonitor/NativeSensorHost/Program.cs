using System.Windows.Forms;
using System.Management;
using System.Globalization;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.KernelDriver;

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
    return;

// The bundled HAWK backend uses a portable hardware-access driver. It does
// not depend on a separately installed LibreHardwareMonitor GUI or PawnIO.
// Select it before opening any Computer session. Windows may still restrict
// privileged CPU registers; do not bypass its security protections.
HardwareDriver.Kind = HardwareDriverKind.Hawk;

int parentPid = 0;
for (int i = 0; i + 1 < args.Length; i++)
{
    if (args[i].Equals("--parent", StringComparison.OrdinalIgnoreCase))
        int.TryParse(args[i + 1], out parentPid);
}

if (trayMode)
{
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    TemperatureDiagnostics.Log($"Starting system tray monitor; parent={parentPid}, pid={Environment.ProcessId}");
    Application.Run(new TemperatureTray(parentPid));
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
    public static readonly SensorSnapshot Unavailable = new(null, null, "CPU", "GPU");
}

internal static class SensorReader
{
    private static readonly string[] CpuPreferredNames =
    {
        "CPU Package", "CPU (Tctl/Tdie)", "Core (Tctl/Tdie)",
        "CPU Tctl/Tdie", "Tdie", "CPU Core", "Core Max",
        "Core Average", "Package"
    };

    public static SensorSnapshot Read(Computer computer)
    {
        float? cpu = null, gpu = null;
        string cpuName = "CPU", gpuName = "GPU";
        int gpuPriority = -1;

        foreach (var hardware in computer.Hardware)
        {
            hardware.Update();
            UpdateSubHardware(hardware);

            if (hardware.HardwareType == HardwareType.Cpu)
            {
                // Search both root CPU sensors and nested CPU hardware objects.
                // Some backends expose package temperature only in SubHardware.
                var candidate = SelectCpu(hardware);
                if (candidate.Value.HasValue && !cpu.HasValue)
                {
                    cpu = candidate.Value;
                    cpuName = hardware.Name + " - " + candidate.SensorName;
                }
            }
            else if (hardware.HardwareType is HardwareType.GpuNvidia or
                HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                var candidate = Select(EnumerateSensors(hardware, 0),
                    "GPU Core", "GPU Temperature", "GPU Package");
                int priority = hardware.HardwareType == HardwareType.GpuIntel ? 1 : 2;
                if (candidate.HasValue && priority > gpuPriority)
                {
                    gpu = candidate;
                    gpuPriority = priority;
                    gpuName = hardware.Name;
                }
            }
        }
        return new SensorSnapshot(cpu, gpu, cpuName, gpuName);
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

    private static (float? Value, string SensorName) SelectCpu(IHardware hardware)
    {
        var all = EnumerateSensors(hardware, 0).Where(IsTemperature).ToArray();
        foreach (string preferred in CpuPreferredNames)
            foreach (var sensor in all)
                if (sensor.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase))
                    return (sensor.Value, sensor.Name);

        // Fall back to actual CPU core / die measurements, not a motherboard
        // thermal zone or a "distance to TjMax" sensor (which is NOT core °C).
        ISensor? hottest = null;
        foreach (var sensor in all)
        {
            if (sensor.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase) ||
                sensor.Name.Contains("Delta", StringComparison.OrdinalIgnoreCase) ||
                sensor.Name.Contains("Offset", StringComparison.OrdinalIgnoreCase))
                continue;

            if (hottest == null || sensor.Value!.Value > hottest.Value!.Value)
                hottest = sensor;
        }
        return hottest == null ? (null, "unavailable") : (hottest.Value, hottest.Name);
    }

    private static bool IsTemperature(ISensor sensor) =>
        sensor.SensorType == SensorType.Temperature &&
        sensor.Value is float degrees && float.IsFinite(degrees) &&
        degrees >= 0 && degrees <= 150;

    private static float? Select(IEnumerable<ISensor> sensors, params string[] names)
    {
        var temperatures = sensors.Where(IsTemperature).ToArray();
        foreach (string name in names)
            foreach (var sensor in temperatures)
                if (sensor.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return sensor.Value;
        return null;
    }

    // Optional fallback for an already running official LibreHardwareMonitor
    // desktop instance with WMI publishing enabled. Only accept temperature
    // sensors belonging to CPU hardware; ACPI/motherboard zones are not CPU.
    // Never start another monitor, install a driver or elevate privileges.
    internal static (float? Value, string SensorName) ReadCpuFromPublishedWmi()
    {
        try
        {
            using var search = new ManagementObjectSearcher(
                @"root\LibreHardwareMonitor",
                "SELECT Identifier, Name, SensorType, Value FROM Sensor");
            search.Options.Timeout = TimeSpan.FromSeconds(2);
            using var results = search.Get();
            float? hottest = null;
            string hottestName = "CPU";
            float? preferredValue = null;
            string preferredName = "CPU";
            int preferredRank = int.MaxValue;

            foreach (ManagementBaseObject sensor in results)
            {
                using (sensor)
                {
                    if (!string.Equals(Convert.ToString(sensor["SensorType"]),
                        "Temperature", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string id = Convert.ToString(sensor["Identifier"]) ?? "";
                    if (!id.Contains("/intelcpu/", StringComparison.OrdinalIgnoreCase) &&
                        !id.Contains("/amdcpu/", StringComparison.OrdinalIgnoreCase) &&
                        !id.Contains("/cpu/", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string name = Convert.ToString(sensor["Name"]) ?? "";
                    if (name.Contains("Distance", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Delta", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Offset", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (sensor["Value"] is not object raw)
                        continue;
                    float value = Convert.ToSingle(raw, CultureInfo.InvariantCulture);
                    if (!float.IsFinite(value) || value < 0 || value > 150)
                        continue;

                    int rank = Array.FindIndex(CpuPreferredNames,
                        n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (rank >= 0 && rank < preferredRank)
                    {
                        preferredRank = rank;
                        preferredValue = value;
                        preferredName = name;
                    }
                    if (!hottest.HasValue || value > hottest.Value)
                    {
                        hottest = value;
                        hottestName = name;
                    }
                }
            }
            return preferredValue.HasValue
                ? (preferredValue, preferredName)
                : (hottest, hottestName);
        }
        catch
        {
            // WMI namespace may not be published; this is not a required
            // dependency and must not impact GPU monitoring.
            return (null, "CPU");
        }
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
