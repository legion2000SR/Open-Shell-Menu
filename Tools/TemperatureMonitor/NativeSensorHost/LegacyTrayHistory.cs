using Microsoft.Win32;
using System.Text.Json;

// Windows 11 keeps a per-user history of notification icon registrations,
// including EXEs that Windows Installer renamed to .rbf rollback files.
// Never clear NotifyIconSettings wholesale: doing so would erase other
// applications' taskbar pinning preferences.
internal static class LegacyTrayHistory
{
    private const string HistoryKey = @"Control Panel\NotifyIconSettings";
    private const int MaxEntriesPerCleanup = 32;

    internal static bool IsObsoleteLegionShellEntry(
        string? executablePath, string? initialTooltip)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return false;

        string path = executablePath.Trim().Trim('"').Replace('/', '\\');
        // The legitimate installed NativeSensorHost.exe must NEVER be
        // deleted, even if its old tooltip or product identity is outdated.
        if (!path.EndsWith(".rbf", StringComparison.OrdinalIgnoreCase))
            return false;

        // MSI rollback files can live in the installed directory (where
        // they inherit an old helper's shell icon) or in Config.Msi.
        // A path within our own installed product directory is sufficient.
        string normalized = "\\" + path.TrimStart('\\') + "\\";
        if (normalized.Contains(@"\Open-Shell\", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains(@"\LegionShell\", StringComparison.OrdinalIgnoreCase))
            return true;

        // If MSI relocated the rollback file outside the installation
        // folder, require an explicit historic Open-Shell or LegionShell
        // CPU/GPU tooltip. Generic "CPU Temp" / "GPU Temp" titles might
        // belong to another monitoring app; never delete those blindly.
        string title = (initialTooltip ?? "").Trim();
        foreach (string prefix in new[]
        {
            "Open-Shell CPU temperature", "Open-Shell GPU temperature",
            "LegionShell CPU temperature", "LegionShell GPU temperature"
        })
        {
            if (title.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                title.StartsWith(prefix + ":", StringComparison.OrdinalIgnoreCase) ||
                title.StartsWith(prefix + " (", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    // Pure regression: no Windows registry or hardware is touched.
    internal static bool VerifyMatching()
    {
        return IsObsoleteLegionShellEntry(
                   @"C:\Program Files\Open-Shell\150606f.rbf", "") &&
               IsObsoleteLegionShellEntry(
                   @"C:\Config.Msi\150606f.rbf", "LegionShell CPU temperature") &&
               IsObsoleteLegionShellEntry(
                   @"C:\Program Files\LegionShell\150606f.RBF", "GPU Temp: --") &&
               !IsObsoleteLegionShellEntry(
                   @"C:\Config.Msi\150606f.RBF", "GPU Temp: --") &&
               !IsObsoleteLegionShellEntry(
                   @"C:\Program Files\Open-Shell\NativeSensorHost.exe",
                   "Open-Shell CPU temperature") &&
               !IsObsoleteLegionShellEntry(
                   @"C:\OtherApp\150606f.rbf", "Other app") &&
               !IsObsoleteLegionShellEntry(
                   @"C:\Program Files\OtherApp\other.exe", "CPU Temp");
    }

    // Verify actual registry enumeration, backup and targeted deletion
    // against a private throwaway subkey, never NotifyIconSettings itself.
    internal static bool VerifyIsolatedCleanup()
    {
        string fixture = @"Software\OpenShell\TrayHistoryTests\" +
            Guid.NewGuid().ToString("N");
        try
        {
            using (var root = Registry.CurrentUser.CreateSubKey(fixture))
            {
                if (root == null)
                    return false;
                using (var old = root.CreateSubKey("old-rollback"))
                {
                    old!.SetValue("ExecutablePath",
                        @"C:\Program Files\Open-Shell\150606f.rbf");
                    old.SetValue("InitialTooltip", "LegionShell CPU temperature");
                    old.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                }
                using (var live = root.CreateSubKey("current-helper"))
                {
                    live!.SetValue("ExecutablePath",
                        @"C:\Program Files\Open-Shell\NativeSensorHost.exe");
                    live.SetValue("InitialTooltip", "CPU Temp");
                    live.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                }
                using (var other = root.CreateSubKey("unrelated"))
                {
                    other!.SetValue("ExecutablePath",
                        @"C:\OtherApp\150606f.rbf");
                    other.SetValue("InitialTooltip", "Other app");
                }
            }
            int count = RemoveObsoleteEntriesAtPath(fixture);
            using var checkedRoot = Registry.CurrentUser.OpenSubKey(fixture);
            using var liveItem = checkedRoot?.OpenSubKey("current-helper");
            using var otherItem = checkedRoot?.OpenSubKey("unrelated");
            return count == 1 &&
                checkedRoot?.OpenSubKey("old-rollback") == null &&
                liveItem?.GetValue("IsPromoted") is int pinned && pinned == 1 &&
                otherItem != null;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log(
                "Isolated LegionShell notification cleanup regression failed: " +
                error);
            return false;
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(fixture, false); }
            catch { /* Temporary fixture cleanup must not touch real history. */ }
        }
    }

    private sealed record BackedUpValue(string Name, string Kind, object? Data);
    private sealed record BackedUpEntry(
        string KeyName, string ExecutablePath, string InitialTooltip,
        List<BackedUpValue> Values);

    internal static int RemoveObsoleteEntries() =>
        RemoveObsoleteEntriesAtPath(HistoryKey);

    private static int RemoveObsoleteEntriesAtPath(string registryPath)
    {
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(registryPath, writable: true);
            if (root == null)
                return 0;

            var entries = new List<BackedUpEntry>();
            foreach (string name in root.GetSubKeyNames())
            {
                using var entry = root.OpenSubKey(name);
                if (entry == null)
                    continue;
                string executable = entry.GetValue("ExecutablePath") as string ?? "";
                string tooltip = entry.GetValue("InitialTooltip") as string ?? "";
                if (!IsObsoleteLegionShellEntry(executable, tooltip))
                    continue;

                var values = new List<BackedUpValue>();
                foreach (string key in entry.GetValueNames())
                {
                    try
                    {
                        values.Add(new BackedUpValue(key,
                            entry.GetValueKind(key).ToString(),
                            entry.GetValue(key, null,
                                RegistryValueOptions.DoNotExpandEnvironmentNames)));
                    }
                    catch (Exception e)
                    {
                        TemperatureDiagnostics.Log(
                            "Cannot back up notification icon value: " +
                            e.GetType().Name);
                        return 0; // Never delete without a complete backup.
                    }
                }

                entries.Add(new BackedUpEntry(name, executable, tooltip, values));
                if (entries.Count > MaxEntriesPerCleanup)
                {
                    TemperatureDiagnostics.Log(
                        "Unexpected number of stale LegionShell entries; refusing cleanup.");
                    return 0;
                }
            }
            if (entries.Count == 0)
                return 0;

            string backupDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OpenShell", "TrayHistoryBackups");
            Directory.CreateDirectory(backupDir);
            string backupFile = Path.Combine(backupDir,
                "LegionShell-rollback-icons-" +
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".json");
            File.WriteAllText(backupFile, JsonSerializer.Serialize(entries,
                new JsonSerializerOptions { WriteIndented = true }));

            int removed = 0;
            foreach (var entry in entries)
            {
                try
                {
                    root.DeleteSubKeyTree(entry.KeyName, throwOnMissingSubKey: false);
                    removed++;
                }
                catch (Exception error)
                {
                    TemperatureDiagnostics.Log(
                        "Could not remove stale LegionShell notification icon: " +
                        error.GetType().Name);
                }
            }
            TemperatureDiagnostics.Log(
                $"Removed {removed} stale LegionShell .rbf taskbar entries. " +
                "Backup: " + backupFile +
                ". Sign out and in if Windows Taskbar Settings still displays cached labels.");
            return removed;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log(
                "Stale LegionShell tray history cleanup unavailable: " + error);
            return 0; // Never interfere with the monitoring helper startup.
        }
    }
}
