using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

// One feed per visible dashboard. UI callbacks can coalesce and tray-only updates
// must neither overwrite a pending graph reading nor stamp cached values as new.
internal sealed class DashboardFeed
{
    internal sealed record Reading(long Time, SensorSnapshot Snapshot);
    private Reading? pending;

    internal void Publish(long now, SensorSnapshot snapshot) =>
        Volatile.Write(ref pending, new Reading(now, snapshot));

    internal Reading? Take() => Interlocked.Exchange(ref pending, null);
}

// Runs only on the existing sensor worker. Hardware shared by several
// indicators is updated together. Publish each reading at its own cadence.
internal sealed class IndicatorSampler
{
    private readonly TemperatureHistory[] histories;
    internal IndicatorSampler(TemperatureHistory[]? histories = null) =>
        this.histories = histories ?? TemperatureHistory.Groups;

    private readonly long[] due = new long[Indicator.Defaults.Length];
    private readonly float?[] values = new float?[Indicator.Defaults.Length];
    private readonly Dictionary<string,(long Rx,long Tx,long Time)> previous = new();

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        internal uint Length, Load;
        internal ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
    }
    private static float? Memory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? status.Load : null;
    }
    // The live viewer owns a separate sampler so opening it cannot change the
    // baseline used by independently configured tray and widget intervals.
    internal (float? Rx,float? Tx) Network(long now)
    {
        double rx = 0, tx = 0;
        bool valid = false;
        var seen = new HashSet<string>();
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                try
                {
                    var counters = adapter.GetIPStatistics();
                    long read = counters.BytesReceived, sent = counters.BytesSent;
                    seen.Add(adapter.Id);
                    if (previous.TryGetValue(adapter.Id, out var last) && now > last.Time &&
                        read >= last.Rx && sent >= last.Tx)
                    {
                        double factor = 1.0 / ((now - last.Time) * 1000.0);
                        rx += (read - last.Rx) * factor;
                        tx += (sent - last.Tx) * factor;
                        valid = true;
                    }
                    previous[adapter.Id] = (read, sent, now);
                }
                catch (NetworkInformationException) { }
            }
            foreach (var id in previous.Keys.Where(k => !seen.Contains(k)).ToArray()) previous.Remove(id);
        }
        catch (Exception) { previous.Clear(); return (null,null); }
        return valid ? ((float)rx,(float)tx) : (null,null);
    }

    // Preserve CPU/GPU and drive temperatures and fan speed. Only
    // noncritical utilisation, memory, power and network indicators back off.
    internal static bool HasGamingMetrics(Indicator[] indicators)
    {
        for (int i = 2; i <= 9; i++) if (indicators[i].Active) return true;
        return false;
    }

    internal static int GamingPeriod(int index, int normal, bool gaming) =>
        gaming && index is >= 2 and <= 9 ? Math.Max(normal, 5000) : normal;

    internal bool IsDue(int index, Indicator[] indicators, long now) =>
        indicators[index].Active && now >= due[index];

    // ForDashboard sets the same cadence for all five series. Evaluate their
    // deadlines before Publish advances them, using the pre-I/O cutoff.
    internal bool DashboardDue(Indicator[] indicators, long eligible)
    {
        bool any = false;
        for (int i = 0; i < indicators.Length; i++)
        {
            if (!indicators[i].Live) continue;
            if (!IsDue(i, indicators, eligible)) return false;
            any = true;
        }
        return any;
    }

    // Read expensive driver-backed groups only when a consumer needs a fresh
    // sample. RAM and network counters must not wake CPU/GPU/storage drivers.
    internal int DueHardware(Indicator[] indicators, long now)
    {
        int mask = 0;
        for (int i = 0; i < indicators.Length; i++)
            if (indicators[i].Backend != 0 && IsDue(i, indicators, now))
                mask |= indicators[i].Backend;
        return mask;
    }

    // Do not advance another group's deadline just because a driver read
    // crossed it. That group will be sampled on the next worker iteration.
    internal static int WaitUntil(long deadline, long now) => (int)Math.Clamp(deadline - now, 1, 30_000);

    internal void Reset() => Array.Clear(due);

    internal static bool VerifyScheduling()
    {
        var sampler = new IndicatorSampler();
        var config = Indicator.Defaults.Select(d => d with { Enabled = false, Widget = false }).ToArray();
        config[0] = config[0] with { Enabled = true };
        config[1] = config[1] with { Widget = true };
        config[4] = config[4] with { Enabled = true };
        config[8] = config[8] with { Enabled = true };
        config[11] = config[11] with { Enabled = true };
        if (sampler.DueHardware(config, 1) != 7) return false;
        sampler.due[0] = 2000;
        sampler.due[1] = 5000;
        sampler.due[11] = 30000;
        sampler.due[4] = sampler.due[8] = 1000;
        if (sampler.DueHardware(config, 1000) != 0 ||
            sampler.DueHardware(config, 2000) != 1 ||
            sampler.DueHardware(config, 5000) != 3) return false;
        sampler.due[0] = 6000;
        if (sampler.DueHardware(config, 5000) != 2 ||
            sampler.DueHardware(config, 30000) != 7 || WaitUntil(2000, 2001) != 1 ||
            WaitUntil(3000, 2000) != 1000) return false;
        config[1] = config[1] with { Widget = false };
        if (sampler.DueHardware(config, 5000) != 0) return false;
        config[12] = config[12] with { Widget = true };
        if (sampler.DueHardware(config, 5000) != Indicator.Board) return false;
        config[12] = config[12] with { Widget = false };
        sampler.Reset();
        if (sampler.DueHardware(config, 1) != 5 || sampler.DashboardDue(config, 1)) return false;
        var live = new MonitorOptions().ForDashboard().Indicators;
        if (!sampler.DashboardDue(live, 1)) return false;
        // Temperature-only refreshes and a late driver read must not duplicate a point.
        sampler.due[2] = sampler.due[3] = sampler.due[4] = sampler.due[8] = sampler.due[9] = 1000;
        if (sampler.DashboardDue(live, 999) || !sampler.DashboardDue(live, 1000)) return false;
        sampler.due[9] = 1100;
        return !sampler.DashboardDue(live, 1000) && VerifyHistoryCadence();
    }

    private static bool VerifyHistoryCadence()
    {
        var histories = Enumerable.Range(0, Indicator.Defaults.Length / 2)
            .Select(_ => new TemperatureHistory(true)).ToArray();
        var sampler = new IndicatorSampler(histories);
        var options = new MonitorOptions().ForDashboard();
        var config = options.Indicators;
        for (int i = 0; i < config.Length; i++)
            config[i] = config[i] with { Enabled = false, Widget = false, Live = false };
        config[0] = config[0] with { Enabled = true, Seconds = 10 };
        config[1] = config[1] with { Widget = true, Seconds = 10 };
        config[2] = config[2] with { Enabled = true, Seconds = 1 };
        var metrics = new float?[config.Length];
        metrics[2] = 12;
        var raw = new SensorSnapshot(42, 55, "", "") { Metrics = metrics };
        for (long t = 0; t <= 60_000; t += 1000)
        {
            sampler.Publish(options, raw, t, 0, out int delay, out int updated);
            if (delay != 1000 || updated != (t % 10_000 == 0 ? 7 : 4)) return false;
        }
        var slow = histories[0].Snapshot(60_000);
        var mixed = histories[0].GraphData(60_000, 60_000, config[0], config[1]);
        var fast = histories[1].Snapshot(60_000);
        if (slow.Length != 7 || mixed.Length != 7 || fast.Length != 61 ||
            slow.Any(s => s.Interval != 10_000 || s.Cpu != 42 || s.Gpu != null) ||
            mixed.Any(s => s.Gpu != 55) || fast.Any(s => s.Interval != 1000)) return false;
        // A retry/early wake with no eligible reading must not add history.
        sampler.Publish(options, raw, 60_001, 0, out _, out int early);
        return early == 0 && histories[0].Snapshot(60_001).Length == 7 &&
            histories[1].Snapshot(60_001).Length == 61;
    }
    internal SensorSnapshot Publish(MonitorOptions options, SensorSnapshot raw, long now,
        int adaptiveDelay, out int delay, out int updatedMask, bool gaming = false, long? dueAt = null)
    {
        long eligible = dueAt ?? now;
        var config = options.Indicators;
        bool traffic = config[8].Active || config[9].Active;
        if (!traffic) previous.Clear();
        (float? Rx,float? Tx) network = default;
        if (IsDue(8, config, eligible) || IsDue(9, config, eligible))
            network = Network(now);
        delay = Timeout.Infinite;
        updatedMask = 0;
        for (int i = 0; i < config.Length; i++)
        {
            var d = config[i];
            if (!d.Active) { values[i] = null; due[i] = 0; continue; }
            if (eligible >= due[i])
            {
                updatedMask |= 1 << i;
                values[i] = i switch { 4 => Memory(), 8 => network.Rx, 9 => network.Tx, _ => raw.At(i) };
                int period = GamingPeriod(i, d.Period(options.RefreshSeconds), gaming);
                if (d.Backend == Indicator.Board) period = Math.Max(period, BoardReadings.Period);
                if (i < 2 && d.Seconds == 0 && adaptiveDelay > 0 && !d.Warn(values[i])) period = adaptiveDelay;
                due[i] = now + period;
            }
            int wait = WaitUntil(due[i], now);
            delay = delay < 0 ? wait : Math.Min(delay, wait);
        }
        for (int i = 0; i < config.Length; i += 2)
        {
            bool first = config[i].Enabled && config[i].History;
            bool second = config[i+1].Enabled && config[i+1].History;
            // A tile alone never enables full history or alerts. Paired series
            // share timestamps, but unrelated fast indicators must not fill
            // or shorten this pair's history. Use its own next deadline.
            bool shortA = !first && config[i].Widget, shortB = !second && config[i+1].Widget;
            bool trackA = first || shortA, trackB = second || shortB;
            int mask = (trackA ? 1 << i : 0) | (trackB ? 1 << (i+1) : 0);
            if ((updatedMask & mask) == 0) continue;
            int interval = Math.Min(trackA ? WaitUntil(due[i], now) : int.MaxValue,
                trackB ? WaitUntil(due[i+1], now) : int.MaxValue);
            var history = histories[i / 2];
            if (first || second)
                history.Record(now, first ? values[i] : null, second ? values[i+1] : null, interval);
            if (shortA || shortB)
                history.RecordRecent(now, shortA ? values[i] : null, shortB ? values[i+1] : null, interval);
        }
        return new SensorSnapshot(values[0], values[1], raw.CpuName, raw.GpuName)
            { Metrics = config.Skip(2).Any(d => d.Active) ? (float?[])values.Clone() : null };
    }
}
