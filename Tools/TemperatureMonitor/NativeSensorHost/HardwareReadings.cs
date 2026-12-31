using Microsoft.Win32;
using System.IO.MemoryMappedFiles;
using System.Text;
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
            Add("RestartConsent", "Explorer restart", n => n == 1 ? "Accepted" : "Declined");
            Add("ShutdownResult", "Explorer shutdown result");
            Add("RestartResult", "Explorer restart result");
            Add("FinalTray", "Final taskbar state", Tray);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return rows;
    }

    private static string Tray(int state) => state switch
    {
        0 => "Missing", 1 => "Unresponsive", 2 => "Responding, menu pending",
        3 => "Ready", _ => "Unknown"
    };

    internal static List<Entry> Snapshot()
    {
        var rows = new List<Entry>();
        try
        {
            using var map = MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (view.Capacity is >= 44 and <= 32 * 1024 * 1024)
            {
                var copy = new byte[(int)view.Capacity];
                long before = view.ReadInt64(12);
                if (view.ReadArray(0, copy, 0, copy.Length) == copy.Length &&
                    before == BitConverter.ToInt64(copy, 12) && before == view.ReadInt64(12) &&
                    view.ReadUInt32(0) == BitConverter.ToUInt32(copy, 0))
                    Parse(copy, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), rows);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or ArgumentException) { }
        if (!rows.Any(x => x.Category == "Memory"))
            rows.Add(new("Memory", "Memory timings", "Not reported. Requires an active HWiNFO shared sensor feed with timings."));
        if (!rows.Any(x => x.Category == "Motherboard"))
            rows.Add(new("Motherboard", "Board sensors", "No supported motherboard readings in HWiNFO shared memory."));
        return rows;
    }

    // HWiNFO shared memory v2 (hwisenssm2.h). Honour published strides, including
    // extensions, and read original sensor names rather than user aliases.
    internal static void Parse(byte[] data, long now, List<Entry> result)
    {
        int Word(int at) => BitConverter.ToInt32(data, at);
        if (data.Length < 44 || Word(0) is not (0x48576953 or 0x53695748) || Word(4) != 1) return;
        long time = BitConverter.ToInt64(data, 12);
        if (time > now + 5 || time < now - 60) return;
        int sensors = Word(20), sensorSize = Word(24), sensorCount = Word(28);
        int readings = Word(32), readingSize = Word(36), count = Word(40);
        if (sensors < 44 || sensorSize < 264 || sensorCount is < 1 or > 4096 ||
            sensors + (long)sensorCount * sensorSize > readings || readingSize < 316 ||
            count is < 1 or > 65536 || readings + (long)readingSize * count > data.Length) return;
        string Label(int offset, int size = 128)
        {
            var block = data.AsSpan(offset, size);
            int end = block.IndexOf((byte)0);
            var value = Encoding.Latin1.GetString(end < 0 ? block : block[..end]).Trim();
            return value.Any(char.IsControl) ? "" : value;
        }
        var groups = new string[sensorCount];
        for (int i = 0; i < sensorCount; ++i) groups[i] = Label(sensors + i * sensorSize + 8);
        int timings = 0, board = 0;
        for (int i = 0; i < count; ++i)
        {
            int start = readings + i * readingSize;
            int owner = Word(start + 4);
            if ((uint)owner >= (uint)sensorCount) continue;
            string group = groups[owner];
            double value = BitConverter.ToDouble(data, start + 284);
            if (!double.IsFinite(value)) continue;
            bool memory = group.Contains("Memory Timings", StringComparison.OrdinalIgnoreCase);
            if (!memory && !BoardGroup(group)) continue;
            string name = Label(start + 12), unit = Label(start + 268, 16);
            if (name.Length == 0) continue;
            if (memory)
            {
                if (timings >= 24 || value <= 0 || value > 50000) continue;
                if (unit.Length == 0 && name.StartsWith("t", StringComparison.Ordinal)) unit = "cycles";
                result.Add(new("Memory", name + " (HWiNFO)", $"{value:0.##} {unit}".TrimEnd()));
                ++timings;
            }
            else
            {
                if (board >= 64) continue;
                string? units = Word(start) switch
                {
                    1 when value is >= -100 and <= 250 && unit.EndsWith("C") => "°C",
                    1 when value is >= -148 and <= 482 && unit.EndsWith("F") => "°F",
                    2 when value is >= -30 and <= 60 && unit == "V" => "V",
                    3 when value is >= 0 and <= 100000 && unit == "RPM" => "RPM",
                    5 when value is >= 0 and <= 5000 && unit == "W" => "W",
                    _ => null
                };
                if (units == null) continue;
                result.Add(new("Motherboard", name, $"{value:0.###} {units} · {group}"));
                ++board;
            }
        }
    }

    private static bool BoardGroup(string name) =>
        name.Contains("Motherboard", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Nuvoton NCT", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ITE IT", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ASUS EC", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("GIGABYTE EC", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Super I/O", StringComparison.OrdinalIgnoreCase);

    internal static bool Verify()
    {
        const int first = 48 + 2 * 264, stride = 328;
        var data = new byte[first + 2 * stride];
        void Put(int offset, int value) => BitConverter.TryWriteBytes(data.AsSpan(offset), value);
        Put(0, 0x48576953); Put(4, 1); Put(12, 100);
        Put(20, 48); Put(24, 264); Put(28, 2); Put(32, first); Put(36, stride); Put(40, 2);
        Encoding.ASCII.GetBytes("Memory Timings").CopyTo(data, 56);
        Encoding.ASCII.GetBytes("Board (Nuvoton NCT)").CopyTo(data, 56 + 264);
        Encoding.ASCII.GetBytes("tCL").CopyTo(data, first + 12);
        BitConverter.TryWriteBytes(data.AsSpan(first + 284), 34d);
        Put(first + stride, 3); Put(first + stride + 4, 1);
        Encoding.ASCII.GetBytes("Fan").CopyTo(data, first + stride + 12);
        Encoding.ASCII.GetBytes("RPM").CopyTo(data, first + stride + 268);
        BitConverter.TryWriteBytes(data.AsSpan(first + stride + 284), 720d);
        var rows = new List<Entry>();
        Parse(data, 100, rows);
        if (rows.Count != 2 || rows[0].Value != "34 cycles" || !rows[1].Value.StartsWith("720 RPM")) return false;
        rows.Clear();
        Parse(data, 200, rows);
        Parse(data[..^1], 100, rows);
        Put(36, int.MaxValue);
        Parse(data, 100, rows);
        return rows.Count == 0 && Tray(1) == "Unresponsive" && Tray(2) != Tray(3);
    }
}
