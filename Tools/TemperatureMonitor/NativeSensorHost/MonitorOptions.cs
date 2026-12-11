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
            int originalTextColor = Value(key, "TempTextColor", 0xFFFFFF);
            result.TextColor = FromColorRef(originalTextColor);

            // Prefer separate per-device colours. On first upgrade honour an
            // existing user-selected shared colour rather than silently
            // overwriting it. The old white default means aqua CPU/gold GPU.
            int defaultCpu = originalTextColor == 0xFFFFFF
                ? ColorTranslator.ToWin32(Color.Aqua) : originalTextColor;
            int defaultGpu = originalTextColor == 0xFFFFFF
                ? ColorTranslator.ToWin32(Color.Gold) : originalTextColor;
            result.CpuNumberColor = FromColorRef(
                Value(key, "TempCpuNumberColor", defaultCpu));
            result.GpuNumberColor = FromColorRef(
                Value(key, "TempGpuNumberColor", defaultGpu));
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

    public static bool TrySaveNumberColor(bool cpu, Color value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKey, true);
            if (key == null)
                return false;

            key.SetValue(cpu ? "TempCpuNumberColor" : "TempGpuNumberColor",
                ColorTranslator.ToWin32(value), RegistryValueKind.DWord);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool TryResetNumberColors()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKey, true);
            if (key == null)
                return true;

            key.DeleteValue("TempCpuNumberColor", throwOnMissingValue: false);
            key.DeleteValue("TempGpuNumberColor", throwOnMissingValue: false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int Value(RegistryKey? key, string name, int fallback)
    {
        var value = key?.GetValue(name);
        return value is int n ? n : fallback;
    }

    private static Color FromColorRef(int value) => Color.FromArgb(
        value & 255, (value >> 8) & 255, (value >> 16) & 255);
}
