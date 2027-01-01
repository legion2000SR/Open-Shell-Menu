using LibreHardwareMonitor.Hardware;

// Each backend owns its own recovery state. No extra timer or polling thread.
internal sealed class SensorRecovery
{
    private sealed class Channel
    {
        private int misses;
        private long due;
        private int cooldown = 30000;

        internal bool NeedsProbe(bool enabled, bool available, long now)
        {
            if (!enabled || available)
            {
                misses = 0;
                due = 0;
                cooldown = 30000;
                return false;
            }
            if (misses == 0) due = now + 15000;
            misses = Math.Min(3, misses + 1);
            if (misses < 3 || now < due) return false;
            due = now + cooldown;
            cooldown = Math.Min(300000, cooldown * 2);
            return true;
        }
    }

    private readonly Channel cpu = new(), gpu = new();
    private BoardReadings? board;

    internal SensorSnapshot Read(Computer computer, bool extended = false, int groups = 7)
    {
        var sample = SensorReader.Read(computer, extended, groups);
        if (extended && (groups & Indicator.Board) != 0 && sample.Metrics is { } metrics)
            (board ??= new()).CopyTo(computer, metrics);
        long now = Environment.TickCount64;
        bool refreshCpu = (groups & 1) != 0 && cpu.NeedsProbe(computer.IsCpuEnabled, sample.Cpu.HasValue, now);
        bool refreshGpu = (groups & 2) != 0 && gpu.NeedsProbe(computer.IsGpuEnabled, sample.Gpu.HasValue, now);
        // Re-enumerate only the affected group, preserving the other reading.
        // The next normal poll reads the new group. Never fabricate a sample.
        if (refreshCpu)
        {
            computer.IsCpuEnabled = false;
            computer.IsCpuEnabled = true;
        }
        if (refreshGpu)
        {
            computer.IsGpuEnabled = false;
            computer.IsGpuEnabled = true;
        }
        return sample;
    }

    internal static bool Verify()
    {
        var channel = new Channel();
        bool Missing(long at) => channel.NeedsProbe(true, false, at);
        if (Missing(0) || Missing(10000) || Missing(14999) || !Missing(15000)) return false;
        if (Missing(44999) || !Missing(45000) || Missing(104999) || !Missing(105000)) return false;
        if (channel.NeedsProbe(true, true, 110000) || Missing(111000) ||
            Missing(126000) || !Missing(127000)) return false;
        return !channel.NeedsProbe(false, false, 200000) && !Missing(300000);
    }
}

internal sealed class SensorRetry
{
    private int delay = 1000;
    private long due;
    internal bool Ready(long now) => now >= due;
    internal bool ProbeDue(long now) => due != 0 && now >= due;
    internal void Failed(long now)
    {
        due = now + delay;
        delay = Math.Min(30000, delay * 2);
    }
    internal void Reset() { delay = 1000; due = 0; }
    internal int LimitDelay(int normal, long now) =>
        due == 0 || normal == Timeout.Infinite ? normal :
            Math.Min(normal, (int)Math.Clamp(due - now, 1, 30000));

    internal static bool Verify()
    {
        var retry = new SensorRetry();
        long now = 0;
        foreach (int ms in new[] { 1000, 2000, 4000, 8000, 16000, 30000, 30000 })
        {
            retry.Failed(now);
            if (retry.Ready(now + ms - 1) || retry.ProbeDue(now + ms - 1) || retry.LimitDelay(30000, now) != ms ||
                retry.LimitDelay(Timeout.Infinite, now) != Timeout.Infinite) return false;
            now += ms;
            if (!retry.Ready(now) || !retry.ProbeDue(now)) return false;
        }
        retry.Reset();
        retry.Failed(now);
        return retry.LimitDelay(30000, now) == 1000;
    }
}

// Explicitly elevated helpers must actually attempt direct hardware access.
// A service response can be transport-successful while containing no CPU
// reading. Normal helpers remain service-first; a failed elevated local
// backend can use that same fallback without oscillating on every poll.
// Reset this preference after an explicit driver/backend reset or disabling
// all hardware indicators. The existing retry schedule owns timing.
internal sealed class SensorSourcePolicy
{
    private readonly bool elevated;
    private bool directFailed;

    internal SensorSourcePolicy(bool elevated) => this.elevated = elevated;
    internal bool UseService => !elevated || directFailed;

    internal bool DirectFailed()
    {
        if (!elevated || directFailed) return false;
        directFailed = true;
        return true;
    }

    internal void Reset() => directFailed = false;

    internal static bool Verify()
    {
        var normal = new SensorSourcePolicy(false);
        if (!normal.UseService || normal.DirectFailed()) return false;
        normal.Reset();
        if (!normal.UseService) return false;

        var elevated = new SensorSourcePolicy(true);
        if (elevated.UseService || !elevated.DirectFailed() ||
            !elevated.UseService || elevated.DirectFailed()) return false;
        elevated.Reset();
        return !elevated.UseService && elevated.DirectFailed() && elevated.UseService;
    }
}
