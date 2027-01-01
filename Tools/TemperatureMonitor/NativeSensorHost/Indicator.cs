internal sealed record Indicator(string Key, string Name, string Unit, int ColorRef, int Limit,
    int Backend, bool Enabled = false, int Seconds = 0, int Alert = 0x6060FF, bool History = true,
    bool Widget = false, int WidgetColor = 0)
{
    internal const int Board = 8, AllGroups = 15;
    internal static readonly Indicator[] Defaults = {
        new("Cpu", "CPU temperature", "°C", 0xf6823b, 85, 1, true),
        new("Gpu", "GPU temperature", "°C", 0x14ff39, 85, 2, true),
        new("CpuLoad", "CPU utilisation", "%", 0x3399ff, 95, 1),
        new("GpuLoad", "GPU utilisation", "%", 0xff88cc, 95, 2),
        new("Ram", "RAM usage", "%", 0x33ddff, 90, 0),
        new("Vram", "VRAM usage", "%", 0x99ee44, 90, 2),
        new("CpuPower", "CPU package power", "W", 0x6688ff, 0, 1),
        new("GpuPower", "GPU power", "W", 0x7777ff, 0, 2),
        new("Download", "Network download", "MB/s", 0xffcc55, 0, 0),
        new("Upload", "Network upload", "MB/s", 0xff99ee, 0, 0),
        new("Fan", "GPU fan speed", "RPM", 0xffffff, 0, 2),
        new("Drive", "Hottest drive", "°C", 0x55ddff, 70, 4),
        new("BoardFan", "Fastest board fan", "RPM", 0xc9f280, 0, Board),
        new("Vcore", "CPU Vcore", "V", 0xffc380, 0, Board),
    };
    internal bool Live { get; init; }
    internal bool Active => Enabled || Widget || Live;
    internal bool Warn(float? value) => Enabled && Limit > 0 && value is float v &&
        (Key is "Fan" or "BoardFan" ? v <= Limit : v >= Limit);
    internal int Period(int normal) => (Seconds == 0 ? normal : Seconds) * 1000;
    internal static int Mask(Indicator[] items)
    {
        int mask = 0;
        for (int i = 0; i < items.Length; i++)
            if (items[i].Active && items[i].Backend != 0)
                mask |= items[i].Backend | (i >= 2 ? 128 : 0);
        return mask;
    }

    // Old clients request one or both temperatures and receive exactly two floats.
    internal static bool ValidRequest(int mask) => mask is >= 1 and <= 3 or >= 129 and <= 143;
    // Keep the original two-float and twelve-float contracts byte-for-byte.
    internal static int Columns(int mask) => mask < 128 ? 2 : (mask & Board) == 0 ? 12 : 14;
    internal static int Encode(SensorSnapshot sample, byte[] bytes, int mask)
    {
        int count = Columns(mask);
        for (int i = 0; i < count; i++)
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 4), sample.At(i) ?? float.NaN);
        return count * 4;
    }
    internal static SensorSnapshot Decode(byte[] bytes, int mask)
    {
        float? Value(int i)
        {
            float v = BitConverter.ToSingle(bytes, i * 4);
            return float.IsFinite(v) && v >= 0 ? v : null;
        }
        var sample = new SensorSnapshot(Value(0), Value(1), "CPU", "GPU");
        if (mask < 128) return sample;
        var values = new float?[Defaults.Length];
        for (int i = 2; i < Columns(mask); i++) values[i] = Value(i);
        return sample with { Metrics = values };
    }

    internal static bool Verify()
    {
        if (Mask(Defaults) != 3 || Defaults.Skip(2).Any(d => d.Enabled) ||
            !IndicatorSampler.VerifyScheduling()) return false;
        for (int i = 0; i < Defaults.Length; i++)
            if (IndicatorSampler.GamingPeriod(i, 2000, true) != (i is >= 2 and <= 9 ? 5000 : 2000) ||
                IndicatorSampler.GamingPeriod(i, 10000, true) != 10000 ||
                IndicatorSampler.GamingPeriod(i, 2000, false) != 2000) return false;
        if (!FullscreenActivity.Covers(-1920,-1080,0,0,-1920,-1080,0,0) ||
            FullscreenActivity.Covers(0,0,1920,1040,0,0,1920,1080) ||
            FullscreenActivity.Covers(0,0,0,0,0,0,0,0)) return false;
        var only = Defaults.Select(d => d with { Enabled = false }).ToArray();
        if (Mask(only) != 0 || ValidRequest(128) || ValidRequest(4) || ValidRequest(144) || !ValidRequest(136) || !BoardReadings.Verify()) return false;
        for (int i = 0; i < only.Length; i++)
        {
            var d = only[i] with { Enabled = true, Limit = 70, Seconds = 5 };
            only[i] = d;
            int expected = d.Backend == 0 ? 0 : d.Backend | (i >= 2 ? 128 : 0);
            if (Mask(only) != expected || (expected != 0 && !ValidRequest(expected)) ||
                d.Warn(null) || !d.Warn(70) || d.Warn(69) != (i is 10 or 12) || d.Period(1) != 5000) return false;
            only[i] = d with { Enabled = false };
        }
        var bytes = new byte[Defaults.Length * 4];
        var values = new float?[Defaults.Length];
        values[6] = 240; values[10] = 1750;
        var sample = new SensorSnapshot(51, null, "CPU", "GPU") { Metrics = values };
        if (Encode(sample, bytes, 3) != 8 || Decode(bytes, 3).At(6) != null ||
            Encode(sample, bytes, 135) != 48 || Decode(bytes, 135).At(12) != null) return false;
        values[12] = 1280; values[13] = 1.234f;
        if (Encode(sample, bytes, 143) != 56 || Decode(bytes, 143).At(13) != 1.234f ||
            Decode(bytes, 143).At(12) != 1280 || Decode(bytes, 135).At(13) != null) return false;
        var copy = Decode(bytes, 135);
        // A CPU-only read must not clear the GPU or drive or publish
        // the old CPU temperature after an actual missing reading.
        var oldMetrics = new float?[Defaults.Length];
        oldMetrics[2] = 25; oldMetrics[3] = 75; oldMetrics[11] = 42;
        var old = new SensorSnapshot(50, 65, "old CPU", "old GPU") { Metrics = oldMetrics };
        var freshMetrics = new float?[Defaults.Length]; freshMetrics[2] = 30;
        var fresh = new SensorSnapshot(null, null, "new CPU", "GPU") { Metrics = freshMetrics };
        var merged = old.MergeGroups(fresh, 1, 135);
        if (merged.Cpu != null || merged.Gpu != 65 || merged.CpuName != "new CPU" ||
            merged.GpuName != "old GPU" || merged.At(2) != 30 || merged.At(3) != 75 || merged.At(11) != 42 ||
            old.MergeGroups(fresh, 7, 135) != fresh || old.MergeGroups(fresh, 1, 3).Metrics != null) return false;
        var history = new TemperatureHistory(true);
        history.Record(0, copy.At(6), copy.At(10), 1000);
        return copy.Cpu == 51 && copy.Gpu == null && history.Snapshot(0)[0].Gpu == 1750 &&
            history.Snapshot(0)[0].Cpu == 240;
    }
}
