// Standalone native sensor host prototype. Open-Shell UI integration is pending.
// Emits one JSON line per request; no third-party monitoring application required.
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

using var computer = new Computer
{
    IsCpuEnabled = true,
    IsGpuEnabled = true
};
computer.Open();
try
{
    while (Console.ReadLine() is { } request)
    {
        if (request != "read") { Console.WriteLine("{}"); continue; }
        float? cpu = null, gpu = null;
        foreach (var hardware in computer.Hardware)
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware) sub.Update();
            if (hardware.HardwareType == HardwareType.Cpu)
            {
                cpu ??= SelectTemperature(hardware, "CPU Package", "CPU (Tctl/Tdie)", "Core (Tctl/Tdie)", "CPU Tctl/Tdie");
            }
            else if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                gpu ??= SelectTemperature(hardware, "GPU Core", "GPU Temperature");
            }
        }
        Console.WriteLine(JsonSerializer.Serialize(new { cpuCelsius = cpu, gpuCelsius = gpu }));
    }
}
finally
{
    computer.Close();
}

static float? SelectTemperature(IHardware hardware, params string[] names)
{
    foreach (var name in names)
        foreach (var sensor in hardware.Sensors)
            if (sensor.SensorType == SensorType.Temperature &&
                sensor.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                sensor.Value is float value && float.IsFinite(value) &&
                value >= -20 && value <= 150)
                return value;
    return null;
}
