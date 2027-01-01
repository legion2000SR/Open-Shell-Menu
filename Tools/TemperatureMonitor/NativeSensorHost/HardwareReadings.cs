using System.Globalization;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
using System.Text.Json;
using Entry = SystemInformationForm.Entry;

// On-demand inventory only. No service setup, hardware writes or extra tray polling.
internal static partial class HardwareReadings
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
            Add("SecondaryBefore", "Secondary taskbars before setup");
            Add("SecondaryExpected", "Secondary taskbars checked after setup");
            Add("SecondaryReady", "Secondary taskbars responding after setup");
            Add("SecondaryFinal", "Secondary taskbars responding at final check");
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

    // Older viewers read a combined packet. New ones can retain the first
    // packet (memory) even if the board scan takes the rest of their deadline.
    internal const byte Request = 64;
    internal const byte SplitRequest = 65;
    internal const int MaxBytes = 65536;

    internal static List<Entry> Snapshot()
    {
        var rows = new List<Entry>();
        string reason = "Hardware Monitor is disabled or not installed.";
        if (SensorServiceSetup.MonitorInstalled && MonitorOptions.Load().Enabled)
        {
            reason = "HAWK returned no supported sensors for this group.";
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
                        rows = Read(machine, memory: true);
                        rows.AddRange(Read(machine, memory: false));
                    }
                    finally { machine.Close(); }
                }
                else if (SensorServiceSetup.Installed)
                    rows = SensorServiceClient.ReadInventory();
                else reason = "Requires the sensor service or the elevated Hardware Monitor.";
            }
            catch (Exception error)
            {
                reason = Failure(error);
            }
        }
        if (!rows.Any(x => x.Category == "Memory"))
            rows.Add(new("Memory", "SPD timings", reason));
        if (!rows.Any(x => x.Category == "Motherboard"))
            rows.Add(new("Motherboard", "Board sensors", reason));
        return rows;
    }

    internal static string Failure(Exception error)
    {
        TemperatureDiagnostics.Log("Hardware inventory unavailable: " + error.GetType().Name);
        return error switch
        {
            OperationCanceledException or TimeoutException => "HAWK timed out. Refresh to retry.",
            UnauthorizedAccessException => "Access to the HAWK sensor session was denied.",
            InvalidDataException or JsonException => "Invalid response from the sensor service.",
            IOException => "Sensor connection unavailable. Choose Retry HAWK sensor access, then refresh.",
            _ => "HAWK inventory failed. Check TemperatureMonitor.log."
        };
    }

    internal static List<Entry> Read(Computer computer, bool memory)
    {
        var rows = new List<Entry>();
        bool enabled = memory ? computer.IsMemoryEnabled : computer.IsMotherboardEnabled;
        try
        {
            if (memory)
            {
                long deadline = Environment.TickCount64 + 5000;
                computer.IsMemoryEnabled = true;
                ReadModules(computer, rows, deadline);
            }
            else
            {
                computer.IsMotherboardEnabled = true;
                foreach (var device in computer.Hardware)
                    if (device.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController)
                        CollectBoard(device, rows, 0);
            }
        }
        catch (Exception error)
        {
            string reason = Failure(error);
            if (rows.Count < (memory ? 64 : 128))
                rows.Add(memory ? new("Memory", "SPD timings", reason) : new("Motherboard", "Board sensors", reason));
        }
        finally
        {
            if (memory) computer.IsMemoryEnabled = enabled;
            else computer.IsMotherboardEnabled = enabled;
        }
        return rows;
    }

    private static void CollectBoard(IHardware hardware, List<Entry> rows, int depth)
    {
        if (depth > 4 || rows.Count >= 128) return;
        try { hardware.Update(); } catch { return; }
        foreach (var sensor in hardware.Sensors)
        {
            if (rows.Count >= 128) break;
            if (sensor.Value is not float value || !float.IsFinite(value)) continue;
            var entry = Format(false, 0, sensor.SensorType, sensor.Name, sensor.Index, value);
            if (entry != null) rows.Add(entry);
        }
        foreach (var child in hardware.SubHardware) CollectBoard(child, rows, depth + 1);
    }

    // Accept only base timing fields from the bundled BlackSharp report.
    // Profile settings, raw bytes and serial numbers must never become rows.
    private static void AddReportedTimings(string? report, int module, List<Entry> rows)
    {
        if (string.IsNullOrEmpty(report) || report.Length > 262144) return;
        using var reader = new StringReader(report);
        bool timings = false;
        uint seen = 0;
        while (rows.Count < 64 && reader.ReadLine() is { } line)
        {
            string field = line.Trim();
            if (!timings)
            {
                if (field is "VolatileData" or "ExtensionProfiles" or "SPDFields" or "SPDDump") break;
                if (field == "SDRAMTimings") timings = true;
                continue;
            }
            int colon = field.IndexOf(':');
            if (colon < 1) break;
            int index = field[..colon] switch
            {
                "MinimumCycleTimeNanoseconds" => 20,
                "MaximumCycleTimeNanoseconds" => 21,
                "MinimumCASLatencyTimeNanoseconds" => 22,
                "MinimumRASToCASDelayTimeNanoseconds" => 23,
                "MinimumRowPrechargeDelayTimeNanoseconds" => 24,
                "MinimumActiveToPrechargeDelayTimeNanoseconds" => 25,
                "MinimumActiveToActiveRefreshDelayTimeNanoseconds" => 26,
                "MinimumRefreshRecoveryDelayTime1Nanoseconds" => 27,
                "MinimumRefreshRecoveryDelayTime2Nanoseconds" => 28,
                "MinimumRefreshRecoveryDelayTime4Nanoseconds" => 29,
                "MinimumFourActivateWindowTimeNanoseconds" => 30,
                _ => -1
            };
            if (index < 0 || (seen & (1u << index)) != 0 ||
                !float.TryParse(field.AsSpan(colon + 1).Trim(), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out float value) ||
                Format(true, module, SensorType.Timing, "SPD", index, value) is not Entry timing) continue;
            rows.Add(timing);
            seen |= 1u << index;
        }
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
        if (!HawkSensorBackend.MemoryBindingAvailable || !VerifySpd()) return false;
        // Simulate a DIMM with report-only timings. Exclude profiles, serials,
        // null values and duplicate fields even when profiles look like timings.
        var timings = new List<Entry>();
        AddReportedTimings("""
            Memory
              ModuleSerialNumber: private
              SDRAMTimings
                MinimumCycleTimeNanoseconds: 0.416
                MaximumCycleTimeNanoseconds: (null)
                MinimumCASLatencyTimeNanoseconds: 14
                MinimumCASLatencyTimeNanoseconds: 28
                MinimumRASToCASDelayTimeNanoseconds: NaN
                MinimumRowPrechargeDelayTimeNanoseconds: 0
              VolatileData
              ExtensionProfiles
                MinimumActiveToPrechargeDelayTimeNanoseconds: 12
            """, 2, timings);
        AddReportedTimings("SDRAMTimings\n  (null)\nExtensionProfiles\n  MinimumCycleTimeNanoseconds: 1", 3, timings);
        if (timings.Count != 2 || timings[0].Property != "SPD tCK min" ||
            timings[0].Value != $"Module 2 · {0.416f:0.####} ns" ||
            timings[1] != new Entry("Memory", "SPD tAA min (CAS)", "Module 2 · 14 ns")) return false;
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

// Only instantiated when a motherboard indicator or widget is selected. Reuse
// the worker's HAWK session; a fast dashboard refresh must not poll Super I/O.
internal sealed class BoardReadings
{
    internal const int Period = 5000;
    private long next;
    private float? fan, vcore;

    internal void CopyTo(Computer computer, float?[] metrics)
    {
        if (Environment.TickCount64 >= next)
        {
            fan = vcore = null;
            try
            {
                computer.IsMotherboardEnabled = true;
                foreach (var device in computer.Hardware)
                    if (device.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController)
                        Visit(device, 0);
            }
            catch (Exception) { fan = vcore = null; }
            next = Environment.TickCount64 + Period;
        }
        metrics[12] = fan;
        metrics[13] = vcore;
    }

    private void Visit(IHardware device, int depth)
    {
        if (depth > 4) return;
        try { device.Update(); } catch (Exception) { return; }
        foreach (var sensor in device.Sensors)
            if (sensor.Value is float value) Consider(sensor.SensorType, sensor.Name, value);
        foreach (var child in device.SubHardware) Visit(child, depth + 1);
    }

    private void Consider(SensorType type, string name, float value)
    {
        if (type == SensorType.Fan && value is >= 0 and <= 100000 && (!fan.HasValue || value > fan))
            fan = value;
        // Do not guess the mapping of generic VIN channels, VID or auxiliary rails.
        if (type == SensorType.Voltage && !vcore.HasValue && value is > 0 and <= 3 &&
            name.Trim().ToUpperInvariant() is "VCORE" or "CPU VCORE" or "CPU CORE" or "CPU CORE VOLTAGE" or "VCORE CPU")
            vcore = value;
    }

    internal static bool Verify()
    {
        var board = new BoardReadings();
        board.Consider(SensorType.Voltage, "VIN1", 1.25f);
        board.Consider(SensorType.Voltage, "CPU VID", 1.12f);
        board.Consider(SensorType.Voltage, "Vcore", float.NaN);
        board.Consider(SensorType.Fan, "CPU fan", -1);
        if (board.fan != null || board.vcore != null) return false;
        board.Consider(SensorType.Fan, "CPU fan", 0);
        if (board.fan != 0) return false;
        board.Consider(SensorType.Fan, "Chassis", 1450);
        board.Consider(SensorType.Fan, "Aux", 850);
        board.Consider(SensorType.Voltage, " CPU VCore ", 1.235f);
        return board.fan == 1450 && board.vcore == 1.235f;
    }
}
