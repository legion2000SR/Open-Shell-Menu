using Microsoft.Win32;

// Use the same per-user settings as the Start menu, including when launched
// from the pinned shortcut without the Start menu process.
internal static class TaskbarLayout
{
    internal static (int Size, int Gap) Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\OpenShell\StartMenu\Settings");
        return Clamp(key?.GetValue("FolderMenuIconSize") as int? ?? 24,
                     key?.GetValue("FolderMenuSpacing") as int? ?? 4);
    }

    private static (int, int) Clamp(int size, int gap) =>
        (Math.Clamp(size, 16, 40), Math.Clamp(gap, 0, 16));

    internal static bool Verify() =>
        Clamp(24, 4) == (24, 4) && Clamp(0, -1) == (16, 0) && Clamp(44, 100) == (40, 16);
}
