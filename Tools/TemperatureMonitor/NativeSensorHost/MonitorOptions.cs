using System.Drawing;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Threading;

internal sealed class MonitorOptions
{
    private const string SettingsKey = @"Software\OpenShell\StartMenu\Settings";

    public bool Enabled { get; private set; } = true;
    public bool ShowCpu { get; private set; } = true;
    public bool ShowGpu { get; private set; } = true;
    public bool ShowTooltip { get; private set; } = true;
    public bool ElevationAutoOfferDismissed { get; private set; }
    public bool ElevatedStartupEnabled { get; private set; }
    public bool ElevatedStartupConfigured { get; private set; }
    public int RefreshSeconds { get; private set; } = 2;
    public bool AdaptivePolling { get; private set; } = true;
    public bool GamingLowResource { get; private set; }
    public int WarningThreshold { get; private set; } = 85;
    public Color TextColor { get; private set; } = Color.White;
    public Color CpuNumberColor { get; private set; } = Color.FromArgb(0x3B, 0x82, 0xF6);
    public Color GpuNumberColor { get; private set; } = Color.FromArgb(0x39, 0xFF, 0x14);
    public Color WarningColor { get; private set; } = Color.FromArgb(255, 96, 96);

    internal bool Notify { get; private set; }
    internal Indicator[] Indicators { get; private set; } = Indicator.Defaults;
    // Temporary worker demand. Keep the user's tray, history and widget choices intact.
    internal MonitorOptions ForDashboard()
    {
        var copy = (MonitorOptions)MemberwiseClone();
        copy.Indicators = (Indicator[])Indicators.Clone();
        foreach (int i in new[] { 2, 3, 4, 8, 9 })
            copy.Indicators[i] = Indicators[i] with { Live = true, Seconds = 1 };
        return copy;
    }

    public static MonitorOptions Load()
    {
        var result = new MonitorOptions();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKey);
            result.Enabled = Value(key, "EnableTemperatureMonitor", 1) != 0;
            result.ShowCpu = Value(key, "TempShowCpu", 1) != 0;
            result.ShowGpu = Value(key, "TempShowGpu", 1) != 0;
            result.ShowTooltip = Value(key, "TempShowTooltip", 1) != 0;
            result.ElevationAutoOfferDismissed = Value(key, "TempElevationAutoOfferDismissed", 0) != 0;
            result.ElevatedStartupEnabled = Value(key, "TempElevatedStartup", 0) != 0;
            result.ElevatedStartupConfigured = Value(key, "TempElevatedStartupConfigured", 0) != 0;
            result.RefreshSeconds = Math.Clamp(Value(key, "TempRefreshSeconds", 2), 1, 30);
            result.AdaptivePolling = Value(key, "TempAdaptivePolling", 1) != 0;
            result.GamingLowResource = Value(key, "GamingLowResource", 0) != 0;
            result.WarningThreshold = Math.Clamp(Value(key, "TempWarningThreshold", 85), 30, 115);
            result.TextColor = FromColorRef(Value(key, "TempTextColor", 0xFFFFFF));

            // Keep the same COLORREF defaults as native Open-Shell Settings
            // (RGB #3B82F6 CPU and #39FF14 GPU).
            result.CpuNumberColor = FromColorRef(
                Value(key, "TempCpuNumberColor", 0xF6823B));
            result.GpuNumberColor = FromColorRef(
                Value(key, "TempGpuNumberColor", 0x14FF39));
            result.WarningColor = FromColorRef(Value(key, "TempWarningColor", 0x6060FF));
            result.Notify = Value(key, "HardwareNotify", 0) != 0;
            result.Indicators = Indicator.Defaults.Select((d,i) =>
            {
                string prefix = "Hardware" + d.Key;
                int limit = Value(key, prefix + "Limit", i < 2 ? -1 : d.Limit);
                return d with {
                    Enabled = result.Enabled && Value(key, "TempShow" + d.Key, i < 2 ? 1 : 0) != 0,
                    Widget = result.Enabled && Value(key, "Widget" + d.Key, 0) != 0,
                    WidgetColor = Value(key, "Widget" + d.Key + "Color", d.ColorRef) & 0xffffff,
                    Seconds = Math.Clamp(Value(key, prefix + "Seconds", 0), 0, 30),
                    History = Value(key, prefix + "History", 1) != 0,
                    Limit = i < 2 && limit < 0 ? result.WarningThreshold : Math.Max(0, limit),
                    ColorRef = Value(key, i < 2 ? "Temp" + d.Key + "NumberColor" : prefix + "Color", d.ColorRef),
                    Alert = Value(key, prefix + "Alert", Value(key,"TempWarningColor",0x6060FF))
                };
            }).ToArray();
        }
        catch (Exception)
        {
            // If permissions or preferences are unavailable, fall back to safe defaults.
        }
        return result;
    }

    internal static Color ReadAccent()
    {
        const int defaultAccent = 0x483FE0; // COLORREF, RGB(224,63,72)
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKey);
            return FromColorRef(Value(key, "LegionAccentColor", defaultAccent));
        }
        catch (Exception) { return FromColorRef(defaultAccent); }
    }

    internal static Color Mix(Color background, Color accent, int percent)
    {
        int Blend(int a, int b) => (a * (100 - percent) + b * percent) / 100;
        return Color.FromArgb(Blend(background.R, accent.R), Blend(background.G, accent.G),
            Blend(background.B, accent.B));
    }

    internal static Color VisibleAccent(Color value, bool light)
    {
        int brightness = (299 * value.R + 587 * value.G + 114 * value.B) / 1000;
        if (light && brightness > 155) return Mix(Color.Black, value, 15000 / brightness);
        if (!light && brightness < 95) return Mix(Color.White, value, 15500 / (255 - brightness));
        return value;
    }

    public static void Save(string name, int value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKey, true);
            key?.SetValue(name, value, RegistryValueKind.DWord);
        }
        catch (Exception) { /* Settings may be managed by policy. */ }
    }

    private static int Value(RegistryKey? key, string name, int fallback)
    {
        var value = key?.GetValue(name);
        return value is int n ? n : fallback;
    }

    internal static Color FromColorRef(int value) => Color.FromArgb(
        value & 255, (value >> 8) & 255, (value >> 16) & 255);
}


// Watch the parent so settings imports/deletion are observed. A one-shot
// registered wait posts an immediate UI update; bounded polling remains as
// a safety net when registry notifications cannot be armed.
internal sealed class MonitorSettingsWatcher : IDisposable
{
    private const string ParentKey = @"Software\OpenShell\StartMenu";
    private const long RetryMs = 30_000;
    private readonly string path;
    private readonly ManualResetEvent changed = new(false);
    private readonly Action? notify;
    private RegisteredWaitHandle? notificationWait;
    private RegistryKey? key;
    private long nextAttempt;
    private long nextRefresh;

    internal MonitorSettingsWatcher(string path = ParentKey, Action? notify = null)
    {
        this.path = path;
        this.notify = notify;
    }

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle hKey,
        [MarshalAs(UnmanagedType.Bool)] bool watchSubtree, uint notifyFilter,
        SafeWaitHandle hEvent, [MarshalAs(UnmanagedType.Bool)] bool asynchronous);

    private bool Arm()
    {
        try
        {
            // The manual-reset event is consumed only by the STA. A
            // one-shot callback is a wakeup hint, never a registry reader.
            notificationWait?.Unregister(null);
            notificationWait = null;
            changed.Reset();
            // REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET.
            if (key == null || RegNotifyChangeKeyValue(key.Handle, true, 5,
                changed.SafeWaitHandle, true) != 0) return false;
            if (notify != null)
                notificationWait = ThreadPool.RegisterWaitForSingleObject(changed,
                    (_, timedOut) => { if (!timedOut) notify(); },
                    null, Timeout.Infinite, executeOnlyOnce: true);
            return true;
        }
        catch (Exception) { return false; }
    }

    private void StopWatching()
    {
        notificationWait?.Unregister(null);
        notificationWait = null;
        key?.Dispose();
        key = null;
        changed.Reset();
    }

    // Called only from the tray's STA thread. Rearm before reading options
    // so writes during the snapshot trigger another refresh.
    internal bool NeedsReload(bool force = false)
    {
        long now = Environment.TickCount64;
        if (key == null && now >= nextAttempt)
        {
            nextAttempt = now + RetryMs;
            try { key = Registry.CurrentUser.OpenSubKey(path); }
            catch (Exception) { key = null; }
            if (!Arm()) StopWatching();
            else
            {
                nextRefresh = now + RetryMs;
                return true;
            }
        }
        if (key == null) return true;
        if (changed.WaitOne(0))
        {
            if (!Arm()) { StopWatching(); nextAttempt = now; }
            nextRefresh = now + RetryMs;
            return true;
        }
        // A bounded refresh also protects against a lost notification.
        if (force || now >= nextRefresh)
        {
            nextRefresh = now + RetryMs;
            return true;
        }
        return false;
    }

    public void Dispose()
    {
        StopWatching();
        changed.Dispose();
    }

    internal static bool Verify()
    {
        string path = @"Software\OpenShell\MonitorWatcherTest-" + Guid.NewGuid().ToString("N");
        try
        {
            using var parent = Registry.CurrentUser.CreateSubKey(path);
            using var watch = new MonitorSettingsWatcher(path);
            if (!watch.NeedsReload() || watch.key == null || watch.NeedsReload()) return false;
            using (var child = parent.CreateSubKey("Settings"))
                child.SetValue("TempShowCpu", 0, RegistryValueKind.DWord);
            if (!SpinWait.SpinUntil(() => watch.NeedsReload(), 2000)) return false;
            using (var child = parent.OpenSubKey("Settings", true))
                child!.SetValue("TempShowCpu", 1, RegistryValueKind.DWord);
            if (!SpinWait.SpinUntil(() => watch.NeedsReload(), 2000)) return false;
            parent.DeleteSubKey("Settings");
            if (!SpinWait.SpinUntil(() => watch.NeedsReload(), 2000)) return false;
            if (!watch.NeedsReload(force: true)) return false;
            // Verify the non-polling wakeup path against a real registry key.
            using var childForEvent = parent.CreateSubKey("Settings");
            using var notified = new ManualResetEventSlim(false);
            using var eventWatch = new MonitorSettingsWatcher(path, () => notified.Set());
            if (!eventWatch.NeedsReload() || eventWatch.key == null) return false;
            childForEvent.SetValue("TempAdaptivePolling", 0, RegistryValueKind.DWord);
            return notified.Wait(2000) && eventWatch.NeedsReload() &&
                !eventWatch.NeedsReload();
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
    }
}
