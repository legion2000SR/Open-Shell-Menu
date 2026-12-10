using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

// Open-Shell owns this helper. Sensor polling stays outside Explorer.
bool nativeMode = args.Contains("--native", StringComparer.OrdinalIgnoreCase);
bool trayMode = args.Contains("--tray", StringComparer.OrdinalIgnoreCase);
string mutexName = trayMode
    ? @"Local\OpenShellTemperatureTray"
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
    Application.Run(new TemperatureTray(parentPid));
}
else if (nativeMode)
{
    // The native publisher opens hardware lazily, only when monitoring is enabled.
    NativeTaskbarPublisher.Run(parentPid);
}
else
{
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);

    var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
    bool opened = false;
    try
    {
        try
        {
            computer.Open();
            opened = true;
        }
        catch
        {
            // Unsupported or inaccessible sensors are displayed as N/A.
        }
        Application.Run(new TemperatureWidget(opened ? computer : null, parentPid));
    }
    finally
    {
        if (opened)
            computer.Close();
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
                    "Core (Tctl/Tdie)", "CPU Tctl/Tdie", "Tdie");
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
