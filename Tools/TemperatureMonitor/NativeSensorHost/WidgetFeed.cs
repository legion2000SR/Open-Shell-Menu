using System.IO.MemoryMappedFiles;

// Single writer on the existing sensor worker. No sensor code runs in Explorer.
// Layout matches HardwareWidgets.h: sequence, version, tick, mask, then
// 14 rows of COLORREF + 24 readings in tenths (network in 10 B/s steps, Vcore in mV) (-1 means missing).
internal sealed class WidgetFeed : IDisposable
{
    internal const string Name = @"Local\LegionShell.StartWidgets.v3";
    private const int Row = 25, Length = 4 + 14 * Row;
    private readonly string name;
    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private int[]? frame;
    private long retry, lastPublished;

    internal WidgetFeed(string name = Name) => this.name = name;

    private static int Encode(int index, float? sample)
    {
        if (sample is not float v || !float.IsFinite(v) || v < 0) return -1;
        double scaled = v * (index is 8 or 9 ? 100000.0 : index == 13 ? 1000.0 : 10.0);
        return scaled > int.MaxValue ? -1 : (int)Math.Round(scaled);
    }

    internal void Publish(Indicator[] config, SensorSnapshot sample, long now, int updatedMask = -1)
    {
        int mask = 0;
        for (int i = 0; i < config.Length; i++)
            if (config[i].Widget) mask |= 1 << i;
        if (mask == 0) { if (file != null) Dispose(); return; }
        if (now < retry) return;
        try
        {
            if (view == null)
            {
                file = MemoryMappedFile.CreateNew(name, Length * 4);
                view = file.CreateViewAccessor(0, Length * 4, MemoryMappedFileAccess.Write);
                frame = new int[Length];
            }
            var data = frame!;
            bool changed = data[3] != mask;
            for (int i = 0; i < config.Length; i++)
            {
                int start = 4 + i * Row;
                int bit = 1 << i;
                bool wasEnabled = (data[3] & bit) != 0;
                if (!config[i].Widget)
                {
                    if (wasEnabled) Array.Clear(data, start, Row);
                    continue;
                }
                if (data[start] != config[i].WidgetColor) changed = true;
                data[start] = config[i].WidgetColor;
                if (!wasEnabled)
                    Array.Fill(data, -1, start + 1, Row - 2);
                else if ((updatedMask & bit) != 0)
                    Array.Copy(data, start + 2, data, start + 1, Row - 2);
                else continue;
                data[start + Row - 1] = Encode(i, sample.At(i));
                changed = true;
            }
            // Keep the existing reader freshness contract (65 seconds),
            // but don't write the shared frame on unrelated worker wakes.
            if (!changed && now - lastPublished < 30_000) return;
            lastPublished = now;
            data[1] = 3;
            data[2] = unchecked((int)now);
            data[3] = mask;
            view.Write(0, unchecked(++data[0]));
            Thread.MemoryBarrier();
            view.WriteArray(4, data, 1, Length - 1);
            Thread.MemoryBarrier();
            view.Write(0, unchecked(++data[0]));
        }
        catch (Exception error)
        {
            Dispose();
            retry = now + 30000;
            TemperatureDiagnostics.Log("Start widget feed: " + error.Message);
        }
    }

    public void Dispose()
    {
        view?.Dispose();
        view = null;
        file?.Dispose();
        file = null;
        frame = null;
    }

    internal static bool Verify()
    {
        if (Encode(13, 1.235f) != 1235 || Encode(12, 0) != 0 || Encode(13, float.NaN) != -1) return false;
        if (Encode(8, 0.001f) != 100 || Encode(9, 0.00025f) != 25 || Encode(8, null) != -1) return false;
        using var feed = new WidgetFeed(Name + "." + Guid.NewGuid());
        var config = Indicator.Defaults.Select(d => d with { Enabled = false }).ToArray();
        if (config.Any(x => x.Widget)) return false;
        feed.Publish(config, SensorSnapshot.Unavailable, 0);
        if (feed.file != null) return false;
        for (int i = 0; i < config.Length; i++)
        {
            var d = config[i];
            config[i] = d with { Widget = true, WidgetColor = 123 };
            if (Indicator.Mask(config) != (d.Backend == 0 ? 0 : d.Backend | (i < 2 ? 0 : 128)) ||
                config[i].Enabled || config[i].Warn(100)) return false;
            var metrics = Enumerable.Repeat<float?>(42, config.Length).ToArray();
            feed.Publish(config, new SensorSnapshot(42,42,"","") { Metrics = metrics }, 1000);
            feed.Publish(config, SensorSnapshot.Unavailable, 2000);
            using var reader = MemoryMappedFile.OpenExisting(feed.name, MemoryMappedFileRights.Read);
            using var map = reader.CreateViewAccessor(0, Length * 4, MemoryMappedFileAccess.Read);
            int start = (4 + i * Row) * 4;
            if (map.ReadInt32(4) != 3 || (map.ReadInt32(0) & 1) != 0 || map.ReadInt32(12) != (1 << i) ||
                map.ReadInt32(start) != 123 || map.ReadInt32(start + 92) != (i is 8 or 9 ? 4200000 : i == 13 ? 42000 : 420) ||
                map.ReadInt32(start + 96) != -1) return false;
            config[i] = d;
        }
        feed.Publish(config, SensorSnapshot.Unavailable, 3000);
        if (feed.file != null) return false;
        config[0] = config[0] with { Widget = true };
        config[2] = config[2] with { Widget = true };
        var values = new float?[config.Length];
        values[2] = 10;
        feed.Publish(config, new SensorSnapshot(42, null, "", "") { Metrics = values }, 4000, 5);
        values[2] = 20;
        feed.Publish(config, new SensorSnapshot(42, null, "", "") { Metrics = values }, 5000, 4);
        var frame = feed.frame!;
        int cpu = 4, load = 4 + 2 * Row;
        if (frame[cpu + 23] != -1 || frame[cpu + 24] != 420 ||
            frame[load + 23] != 100 || frame[load + 24] != 200) return false;
        int sequence = frame[0];
        feed.Publish(config, SensorSnapshot.Unavailable, 6000, 0);
        if (frame[0] != sequence || frame[2] != 5000) return false;
        feed.Publish(config, SensorSnapshot.Unavailable, 35000, 0);
        return frame[0] != sequence && frame[2] == 35000 && frame[cpu + 24] == 420 &&
            frame[load + 24] == 200;
    }
}
