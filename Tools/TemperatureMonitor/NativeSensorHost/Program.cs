using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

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
    public static SensorSnapshot Read(Computer computer)
    {
        float? cpu = null;
        float? gpu = null;
        string cpuName = "CPU", gpuName = "GPU";
        int gpuPriority = -1;

        foreach (var hardware in computer.Hardware)
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware)
                sub.Update();

            if (hardware.HardwareType == HardwareType.Cpu)
            {
                var reading = Select(hardware, "CPU Package", "CPU (Tctl/Tdie)",
                    "Core (Tctl/Tdie)", "CPU Tctl/Tdie", "Tdie",
                    "CPU Core", "Core Max", "Core Average", "Package");
                // Some LibreHardwareMonitor CPU backends expose only
                // per-core sensors, not a package sensor. Use a real CPU
                // temperature rather than reporting N/A in that case.
                reading ??= SelectAnyCpuTemperature(hardware);
                if (reading.HasValue && !cpu.HasValue)
                {
                    cpu = reading;
                    cpuName = hardware.Name;
                }
            }
            else if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                var reading = Select(hardware, "GPU Core", "GPU Temperature", "GPU Package");
                int priority = hardware.HardwareType == HardwareType.GpuIntel ? 1 : 2;
                if (reading.HasValue && priority > gpuPriority)
                {
                    gpu = reading;
                    gpuPriority = priority;
                    gpuName = hardware.Name;
                }
            }
        }

        return new SensorSnapshot(cpu, gpu, cpuName, gpuName);
    }

    private static float? SelectAnyCpuTemperature(IHardware hardware)
    {
        float? hottest = null;
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature ||
                sensor.Value is not float value || !float.IsFinite(value) ||
                value < 0 || value > 150)
                continue;
            hottest = hottest.HasValue ? Math.Max(hottest.Value, value) : value;
        }
        return hottest;
    }

    private static float? Select(IHardware hardware, params string[] names)
    {
        foreach (var name in names)
            foreach (var sensor in hardware.Sensors)
                if (sensor.SensorType == SensorType.Temperature &&
                    sensor.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                    sensor.Value is float value && float.IsFinite(value) &&
                    value >= -20 && value <= 150)
                    return value;

        return null; // Never substitute an unrelated motherboard/ACPI thermal zone.
    }
}
