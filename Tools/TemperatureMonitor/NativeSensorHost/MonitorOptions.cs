using System.Drawing;
using Microsoft.Win32;

internal sealed class MonitorOptions
{
    private const string SettingsKey = @"Software\OpenShell\StartMenu\Settings";

    public bool Enabled { get; private set; } = true;
    public bool ShowCpu { get; private set; } = true;
    public bool ShowGpu { get; private set; } = true;
    public bool ShowTooltip { get; private set; } = true;
    public bool PawnIoAutoOfferDismissed { get; private set; }
    public bool ElevationAutoOfferDismissed { get; private set; }
    public bool ElevatedStartupEnabled { get; private set; }
    public bool ElevatedStartupConfigured { get; private set; }
    public int RefreshSeconds { get; private set; } = 2;
    public int WarningThreshold { get; private set; } = 85;
    public Color TextColor { get; private set; } = Color.White;
    public Color CpuNumberColor { get; private set; } = Color.FromArgb(0x3B, 0x82, 0xF6);
    public Color GpuNumberColor { get; private set; } = Color.FromArgb(0x39, 0xFF, 0x14);
    public Color WarningColor { get; private set; } = Color.FromArgb(255, 96, 96);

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
            result.PawnIoAutoOfferDismissed = Value(key, "TempPawnIoAutoOfferDismissed", 0) != 0;
            result.ElevationAutoOfferDismissed = Value(key, "TempElevationAutoOfferDismissed", 0) != 0;
            result.ElevatedStartupEnabled = Value(key, "TempElevatedStartup", 0) != 0;
            result.ElevatedStartupConfigured = Value(key, "TempElevatedStartupConfigured", 0) != 0;
            result.RefreshSeconds = Math.Clamp(Value(key, "TempRefreshSeconds", 2), 1, 30);
            result.WarningThreshold = Math.Clamp(Value(key, "TempWarningThreshold", 85), 30, 115);
            result.TextColor = FromColorRef(Value(key, "TempTextColor", 0xFFFFFF));

            // Keep the same COLORREF defaults as native Open-Shell Settings
            // (RGB #3B82F6 CPU and #39FF14 GPU).
            result.CpuNumberColor = FromColorRef(
                Value(key, "TempCpuNumberColor", 0xF6823B));
            result.GpuNumberColor = FromColorRef(
                Value(key, "TempGpuNumberColor", 0x14FF39));
            result.WarningColor = FromColorRef(Value(key, "TempWarningColor", 0x6060FF));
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

    private static Color FromColorRef(int value) => Color.FromArgb(
        value & 255, (value >> 8) & 255, (value >> 16) & 255);
}
