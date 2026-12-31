using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
using System.Text.Json;
using Entry = SystemInformationForm.Entry;

// On-demand inventory only. No service setup, hardware writes or extra tray polling.
internal static class HardwareReadings
{
    internal static IEnumerable<Entry> Upgrade()
    {
        var rows = new List<Entry>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\OpenShell\LegionShell\Recovery");
            if (key?.GetValue("StartedUtc") is not int utc || utc <= 0) return rows;
            rows.Add(new("Windows", "Last interactive upgrade",
                DateTimeOffset.FromUnixTimeSeconds(utc).ToLocalTime().ToString("g")));
            void Add(string name, string title, Func<int, string>? format = null)
            {
                if (key.GetValue(name) is int value && value != -1)
                    rows.Add(new("Windows", title, format?.Invoke(value) ?? ((uint)value).ToString()));
            }
            Add("LaunchError", "Setup launch error");
            Add("MsiResult", "Windows Installer result");
            Add("Controller", "Start menu controller", n => n == 1 ? "Ready" : "Not ready");
            Add("InitialTray", "Taskbar after setup", Tray);
            Add("WaitMs", "Initial taskbar wait", n => $"{n:N0} ms");
            Add("RecoveryStep", "Taskbar recovery", Recovery);
            Add("RecoveryError", "Recovery error");
            Add("RestartConsent", "Explorer restart", n => n == 1 ? "Accepted" : "Declined");
            Add("ShutdownResult", "Explorer shutdown result");
            Add("RestartResult", "Explorer restart result");
            Add("FinalTray", "Final taskbar state", Tray);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return rows;
    }

    private static string Recovery(int step) => step switch
    {
        0 => "Ready without a restart", 1 => "Controller unavailable while the taskbar responded",
        2 => "No Explorer desktop could be verified", 3 => "Could not verify Explorer start time",
        4 => "Awaiting confirmation", 5 => "Restart declined", 6 => "Explorer changed during confirmation",
        7 => "Taskbar recovered during confirmation", 8 => "Taskbar responding again, menu pending",
        9 => "Could not start Restart Manager", 10 => "Restart Manager could not register Explorer",
        11 => "Requested a graceful Explorer restart", 12 => "No verified Explorer shell at setup launch",
        13 => "Installation failed or was cancelled", 14 => "Windows initiated a reboot",
        _ => "Unknown recovery step"
    };

    private static string Tray(int state) => state switch
    {
        0 => "Missing", 1 => "Unresponsive", 2 => "Responding, menu pending",
        3 => "Ready", _ => "Unknown"
    };

    // One read-only command, separate from the existing fixed-size temperature packets.
    internal const byte Request = 64;
    internal const int MaxBytes = 65536;

    internal static List<Entry> Snapshot()
    {
        var rows = new List<Entry>();
        string reason = "Hardware Monitor is disabled or not installed.";
        if (SensorServiceSetup.MonitorInstalled && MonitorOptions.Load().Enabled)
        {
            reason = "No reading available from the current HAWK session.";
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                {
                    // Already elevated tray. Run inside the existing time-limited inventory
                    // worker and always close the temporary session. Never request elevation.
                    var machine = new Computer();
                    try
                    {
                        HawkSensorBackend.Open(machine);
                        rows = Read(machine);
                    }
                    finally { machine.Close(); }
                }
                else if (SensorServiceSetup.Installed)
                    rows = SensorServiceClient.ReadInventory();
                else reason = "Requires the sensor service or the elevated Hardware Monitor.";
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("Hardware inventory unavailable: " + error.GetType().Name);
            }
        }
        if (!rows.Any(x => x.Category == "Memory" && x.Property.StartsWith("SPD ")))
            rows.Add(new("Memory", "SPD timings", reason));
        if (!rows.Any(x => x.Category == "Motherboard"))
            rows.Add(new("Motherboard", "Board sensors", reason));
        return rows;
    }

    internal static List<Entry> Read(Computer computer)
    {
        var rows = new List<Entry>();
        // Read one extra group at a time. Restore the exact temperature service
        // configuration even if this board does not support one of the groups.
        foreach (bool memory in new[] { true, false })
        {
            bool enabled = memory ? computer.IsMemoryEnabled : computer.IsMotherboardEnabled;
            try
            {
                if (memory) computer.IsMemoryEnabled = true;
                else computer.IsMotherboardEnabled = true;
                int module = 0;
                foreach (var device in computer.Hardware)
                {
                    if (memory)
                    {
                        if (device.HardwareType != HardwareType.Memory) continue;
                        if (device.Sensors.Any(sensor => sensor.SensorType == SensorType.Timing)) module++;
                    }
                    else if (device.HardwareType is not (HardwareType.Motherboard or HardwareType.SuperIO or
                        HardwareType.EmbeddedController)) continue;
                    Collect(device, memory, module, rows, 0);
                }
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("HAWK group unavailable: " + error.GetType().Name);
            }
            finally
            {
                if (memory) computer.IsMemoryEnabled = enabled;
                else computer.IsMotherboardEnabled = enabled;
            }
        }
        return rows;
    }

    private static void Collect(IHardware hardware, bool memory, int module, List<Entry> rows, int depth)
    {
        if (depth > 4 || rows.Count >= 128) return;
        // DIMM SPD timings are static. Avoid an extra dynamic sensor refresh.
        if (!memory)
            try { hardware.Update(); } catch { return; }
        foreach (var sensor in hardware.Sensors)
        {
            if (rows.Count >= (memory ? 64 : 128)) break;
            if (sensor.Value is not float value || !float.IsFinite(value)) continue;
            var entry = Format(memory, module, sensor.SensorType, sensor.Name, sensor.Index, value);
            if (entry != null) rows.Add(entry);
        }
        foreach (var child in hardware.SubHardware) Collect(child, memory, module, rows, depth + 1);
    }

    private static Entry? Format(bool memory, int module, SensorType type, string name, int index, float value)
    {
        if (name.Length is 0 or > 96 || name.Any(char.IsControl) || !float.IsFinite(value)) return null;
        if (memory)
        {
            // The library exposes time in ns from the DIMM's SPD. Never infer live
            // controller cycle counts or the active XMP/EXPO profile from those values.
            if (type != SensorType.Timing || value <= 0 || module <= 0) return null;
            string label = index switch
            {
                20 => "tCK min", 21 => "tCK max", 22 => "tAA min (CAS)", 23 => "tRCD min",
                24 => "tRP min", 25 => "tRAS min", 26 => "tRC min", 27 => "tRFC1 min",
                28 => "tRFC2 min", 29 => "tRFC4 min", 30 => "tFAW min", _ => name
            };
            return new("Memory", "SPD " + label, $"Module {module} · {value:0.####} ns");
        }
        string? unit = type switch
        {
            SensorType.Temperature when value is >= -100 and <= 250 => "°C",
            SensorType.Voltage when value is >= -30 and <= 60 => "V",
            SensorType.Fan when value is >= 0 and <= 100000 => "RPM",
            SensorType.Power when value is >= 0 and <= 5000 => "W",
            SensorType.Current when value is >= 0 and <= 2000 => "A",
            _ => null
        };
        return unit == null ? null : new("Motherboard", name, $"{value:0.###} {unit}");
    }

    internal static byte[] Encode(List<Entry> rows)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(rows);
        return bytes.Length <= MaxBytes ? bytes : "[]"u8.ToArray();
    }

    internal static List<Entry> Decode(byte[] bytes)
    {
        if (bytes.Length is < 2 or > MaxBytes) throw new InvalidDataException();
        var entries = JsonSerializer.Deserialize<List<Entry>>(bytes) ?? throw new InvalidDataException();
        if (entries.Count > 128 || entries.Any(e => e == null || e.Category is not ("Memory" or "Motherboard") ||
            string.IsNullOrEmpty(e.Property) || string.IsNullOrEmpty(e.Value))) throw new InvalidDataException();
        return entries;
    }

    internal static bool Verify()
    {
        foreach (var invalid in new byte[][] { "[null]"u8.ToArray(), new byte[MaxBytes + 1],
            Encode(new() { new("Windows", "Unexpected", "value") }) })
        {
            try { Decode(invalid); return false; }
            catch (InvalidDataException) { }
        }
        var rows = Decode(Encode(new()
        {
            Format(true, 1, SensorType.Timing, "CAS", 22, 14)!,
            Format(false, 0, SensorType.Fan, "Chassis fan", 0, 730)!
        }));
        return rows.Count == 2 && rows[0].Property == "SPD tAA min (CAS)" &&
            rows[0].Value.EndsWith("14 ns") && rows[1].Value == "730 RPM" &&
            Format(true, 1, SensorType.Clock, "RAM", 22, 3000) == null &&
            Format(false, 0, SensorType.Temperature, "System", 0, float.NaN) == null &&
            Tray(1) == "Unresponsive" && Tray(2) != Tray(3) &&
            Enumerable.Range(0, 15).Select(Recovery).Distinct().Count() == 15 &&
            Recovery(1).Contains("Controller") && Recovery(11).Contains("graceful");
    }
}
