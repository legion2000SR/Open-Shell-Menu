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
    public int RefreshSeconds { get; private set; } = 2;
    public int WarningThreshold { get; private set; } = 85;
    public Color TextColor { get; private set; } = Color.White;
    public Color CpuNumberColor { get; private set; } = Color.Aqua;
    public Color GpuNumberColor { get; private set; } = Color.Gold;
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
            result.RefreshSeconds = Math.Clamp(Value(key, "TempRefreshSeconds", 2), 1, 30);
            result.WarningThreshold = Math.Clamp(Value(key, "TempWarningThreshold", 85), 30, 115);
            result.TextColor = FromColorRef(Value(key, "TempTextColor", 0xFFFFFF));

            // These default COLORREF values must exactly match the native
            // Open-Shell Settings defaults. Both settings are now editable
            // in Settings -> Temperature Monitor, not the tray menu.
            result.CpuNumberColor = FromColorRef(
                Value(key, "TempCpuNumberColor", 0xFFFF00)); // aqua
            result.GpuNumberColor = FromColorRef(
                Value(key, "TempGpuNumberColor", 0x00D7FF)); // gold
            result.WarningColor = FromColorRef(Value(key, "TempWarningColor", 0x6060FF));
        }
        catch (Exception)
        {
            // If permissions or preferences are unavailable, fall back to safe defaults.
        }
        return result;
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
