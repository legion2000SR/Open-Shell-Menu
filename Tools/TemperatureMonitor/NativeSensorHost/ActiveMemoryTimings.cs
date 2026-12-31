using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Text;
using Entry = SystemInformationForm.Entry;

// Runs only inside the viewer's existing, time-limited memory inventory worker.
// The pinned HAWK backend provides clocks and SPD specifications, not the four
// active controller delays. Never infer them from rated ns, MT/s or XMP/EXPO.
internal static class ActiveMemoryTimings
{
    internal const string Group = "ActiveMemory";
    private const string Mapping = "AIDA64_SensorValues";
    private const int MaxBytes = 256 * 1024;
    private readonly record struct Cycles(int CL, int Rcd, int Rp, int Ras);

    internal static List<Entry> Snapshot() => Format(Read(Mapping));

    private static List<Entry> Format(Cycles? timings)
    {
        if (timings is not Cycles t)
            return [new("Memory", "Active timings", "Unavailable (no live timing data)", Group)];
        return [
            new("Memory", "Active timings", "AIDA64 (snapshot)", Group),
            new("Memory", "Active CL", $"{t.CL} cycles", Group),
            new("Memory", "Active tRCD", $"{t.Rcd} cycles", Group),
            new("Memory", "Active tRP", $"{t.Rp} cycles", Group),
            new("Memory", "Active tRAS", $"{t.Ras} cycles", Group)
        ];
    }

    private static Cycles? Read(string mapping)
    {
        try
        {
            // Read only an existing session-local export. No registry (stale
            // after exit), service access, process launch, or polling thread.
            using var file = MemoryMappedFile.OpenExisting(mapping, MemoryMappedFileRights.Read);
            using var view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            var buffer = new byte[(int)Math.Min(MaxBytes, view.Capacity)];
            Cycles? Sample()
            {
                int count = view.ReadArray(0, buffer, 0, buffer.Length);
                int end = Array.IndexOf(buffer, (byte)0, 0, count);
                return end > 0 ? Parse(buffer.AsSpan(0, end)) : null;
            }
            // The publisher can replace its data during a refresh.
            return Stable(Sample);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static Cycles? Stable(Func<Cycles?> read) =>
        read() is Cycles first && read() == first ? first : null;

    private static Cycles? Parse(ReadOnlySpan<byte> data)
    {
        // The export is a sequence of XML-like records. Only the system
        // timing ID is eligible. Labels are localised and are never trusted.
        ReadOnlySpan<byte> id = "<id>SMEMTIM</id>"u8;
        int index = data.IndexOf(id);
        if (index < 0) return null;
        int prefix = index;
        while (prefix > 0 && data[prefix - 1] is 9 or 10 or 13 or 32) --prefix;
        if (!data[..prefix].EndsWith("<sys>"u8)) return null;
        var rest = data[(index + id.Length)..];
        int close = rest.IndexOf("</sys>"u8);
        if (close < 0 || rest.IndexOf(id) >= 0) return null;
        var record = rest[..close];
        int start = record.IndexOf("<value>"u8), end = record.IndexOf("</value>"u8);
        if (start < 0 || end <= start + 7 || end - start > 47 ||
            record.IndexOf("<id>"u8) >= 0 || record.IndexOf("<sys>"u8) >= 0 ||
            record[(start + 7)..].IndexOf("<value>"u8) >= 0) return null;
        string value = Encoding.ASCII.GetString(record[(start + 7)..end]).Trim();
        // Command rate is optional and must never be used as the fourth field.
        int space = value.IndexOf(' ');
        if (space >= 0)
        {
            if (value[space..].Trim().ToUpperInvariant() is not ("CR1" or "CR2" or "CR3" or "1T" or "2T" or "3T"))
                return null;
            value = value[..space];
        }
        string[] fields = value.Split('-');
        if (fields.Length != 4) return null;
        Span<int> clocks = stackalloc int[4];
        for (int i = 0; i < clocks.Length; ++i)
            if (fields[i].Length is < 1 or > 3 ||
                !int.TryParse(fields[i], NumberStyles.None, CultureInfo.InvariantCulture, out clocks[i]) ||
                clocks[i] is < 1 or > 255) return null;
        return new(clocks[0], clocks[1], clocks[2], clocks[3]);
    }

    internal static bool Verify()
    {
        static byte[] Fixture(string value) => Encoding.ASCII.GetBytes(
            "<sys><id>SMEMCLK</id><value>3200</value></sys><sys><id>SMEMTIM</id> " +
            "<label>Localized</label><value>" + value + "</value></sys>");
        var expected = new Cycles(32, 39, 40, 102);
        if (Parse(Fixture("32-39-40-102")) != expected || Parse(Fixture("32-39-40-102 CR2")) != expected ||
            Parse("<sys><id>SPD</id><label>Memory Timings</label><value>32-39-40-102</value></sys>"u8) != null ||
            Parse(Fixture("32-39-40-102").Concat(Fixture("36-40-40-96")).ToArray()) != null) return false;
        foreach (var invalid in new[] { "", "32-39-40", "32-39-40-0", "32-39-40-102-2",
            "32-39-40-102 ns", "32-39-40-102 XMP", "32-39-40-999", "32-39-40-1.5" })
            if (Parse(Fixture(invalid)) != null) return false;
        int reads = 0;
        if (Stable(() => ++reads == 1 ? expected : new Cycles(34, 39, 40, 102)) != null) return false;
        // Exercise the actual Windows mapping on an isolated, per-run name.
        string name = "LegionShell-TimingTest-" + Guid.NewGuid().ToString("N");
        using (var file = MemoryMappedFile.CreateNew(name, 4096))
        using (var view = file.CreateViewAccessor())
        {
            byte[] data = Fixture("32-39-40-102 CR2");
            view.WriteArray(0, data, 0, data.Length);
            var rows = Format(Read(name));
            if (rows.Count != 5 || rows[1].Value != "32 cycles" || rows[2].Value != "39 cycles" ||
                rows[3].Value != "40 cycles" || rows[4].Value != "102 cycles") return false;
        }
        return Read(name) == null && Format(null).Count == 1;
    }
}
