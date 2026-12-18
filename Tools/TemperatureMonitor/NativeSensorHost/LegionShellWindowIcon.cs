using System.Drawing;

// Use the installer artwork for top-level helper windows and the apphost.
// Each form owns a separate icon copy so closing either window is safe.
internal static class LegionShellWindowIcon
{
    internal static Icon Create()
    {
        using var stream = typeof(LegionShellWindowIcon).Assembly.GetManifestResourceStream("LegionShell.AppIcon.ico")
            ?? throw new InvalidOperationException("LegionShell window icon is missing.");
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }
}
