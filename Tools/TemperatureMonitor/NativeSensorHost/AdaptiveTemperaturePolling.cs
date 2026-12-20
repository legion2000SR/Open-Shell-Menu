// One policy instance per sensor worker. Temperatures are the only input:
// no extra WMI, CPU utilisation queries, timer threads or driver operations.
internal sealed class AdaptiveTemperaturePolling
{
    private const int StableForMs = 20_000;
    private const int DeepStableForMs = 60_000;
    private const int MaxAdaptiveMs = 10_000;
    private const float MaxStableDrift = 1.5f;
    private const int WarningMargin = 10;

    private long stableSince;
    private int stableSamples, lastMask, lastBase, lastWarning;
    private float? anchorCpu, anchorGpu, previousCpu, previousGpu;

    internal void Reset()
    {
        stableSamples = 0;
        lastMask = lastBase = lastWarning = 0;
        anchorCpu = anchorGpu = previousCpu = previousGpu = null;
    }

    private static bool Cool(float? reading, int warning) =>
        reading is float t && float.IsFinite(t) && t >= 0 && t <= 150 &&
        t < warning - WarningMargin;

    private static bool Stable(float? current, float? anchor, float? previous) =>
        current is float t && anchor is float a && previous is float p &&
        Math.Abs(t - a) <= MaxStableDrift && Math.Abs(t - p) <= 1f;

    internal int NextDelay(int seconds, bool adaptive, bool historyVisible, int mask,
        int warning, float? cpu, float? gpu, long now)
    {
        int normal = Math.Clamp(seconds, 1, 30) * 1000;
        if (mask == 0)
        {
            Reset();
            return Timeout.Infinite;
        }
        if (!adaptive || historyVisible || normal >= MaxAdaptiveMs ||
            ((mask & 1) != 0 && !Cool(cpu, warning)) ||
            ((mask & 2) != 0 && !Cool(gpu, warning)))
        {
            Reset();
            return normal;
        }

        // A missing/new sensor, meaningful movement in either sensor, or
        // cumulative drift over several small steps starts a fresh window.
        if (stableSamples == 0 || lastMask != mask || lastBase != normal ||
            lastWarning != warning || now < stableSince ||
            ((mask & 1) != 0 && !Stable(cpu, anchorCpu, previousCpu)) ||
            ((mask & 2) != 0 && !Stable(gpu, anchorGpu, previousGpu)))
        {
            stableSince = now;
            stableSamples = 1;
            anchorCpu = cpu;
            anchorGpu = gpu;
            previousCpu = cpu;
            previousGpu = gpu;
            lastMask = mask;
            lastBase = normal;
            lastWarning = warning;
            return normal;
        }

        previousCpu = cpu;
        previousGpu = gpu;
        stableSamples = Math.Min(stableSamples + 1, 5);
        long settled = now - stableSince;
        if (stableSamples < 5 || settled < StableForMs) return normal;
        return Math.Min(MaxAdaptiveMs, normal * (settled >= DeepStableForMs ? 3 : 2));
    }

    internal static bool Verify()
    {
        var policy = new AdaptiveTemperaturePolling();
        int Sample(long time, float? cpu = 42, float? gpu = 45, bool adaptive = true,
            bool history = false, int mask = 3, int seconds = 2, int warning = 85) =>
            policy.NextDelay(seconds, adaptive, history, mask, warning, cpu, gpu, time);

        for (int i = 0; i < 10; i++)
            if (Sample(i * 2_000L) != 2_000) return false;
        if (Sample(20_000) != 4_000 || Sample(60_000) != 6_000) return false;
        if (Sample(66_000, cpu: 55) != 2_000) return false;
        if (Sample(68_000, cpu: 76) != 2_000) return false;
        if (Sample(70_000, cpu: null) != 2_000) return false;
        if (Sample(72_000, gpu: float.NaN) != 2_000) return false;
        if (Sample(74_000, history: true) != 2_000 || Sample(76_000, adaptive: false) != 2_000)
            return false;
        if (Sample(78_000, mask: 0) != Timeout.Infinite) return false;
        // A single active GPU does not depend on an unavailable/disabled CPU.
        for (int i = 0; i <= 20; i++)
            if (Sample(80_000 + i * 1_000L, cpu: null, mask: 2, seconds: 1) !=
                (i < 20 ? 1_000 : 2_000)) return false;
        // Drift across several individually small steps must still reset.
        if (Sample(102_000, cpu: null, gpu: 46, mask: 2, seconds: 1) != 2_000 ||
            Sample(104_000, cpu: null, gpu: 47, mask: 2, seconds: 1) != 1_000) return false;
        // Long user-selected intervals are respected, never shortened.
        if (Sample(106_000, seconds: 30) != 30_000) return false;
        policy.Reset();
        for (int i = 0; i <= 5; i++)
            if (Sample(i * 5_000L, seconds: 5) != (i < 4 ? 5_000 : 10_000)) return false;
        if (Sample(60_000, seconds: 5) != 10_000 ||
            Sample(70_000, seconds: 5, history: true) != 5_000 ||
            Sample(75_000, seconds: 5, warning: 50) != 5_000) return false;
        return true;
    }
}
