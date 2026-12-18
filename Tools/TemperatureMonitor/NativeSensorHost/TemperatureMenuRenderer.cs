using Microsoft.Win32;
using System.Drawing;
using System.Windows.Forms;

internal sealed class TemperatureMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly Color canvas, ink, muted, accent, selection, iconAccent, divider;

    private TemperatureMenuRenderer(bool light, Color raw)
    {
        RoundedEdges = false;
        canvas = light ? Color.FromArgb(249, 249, 250) : Color.FromArgb(29, 29, 32);
        ink = light ? Color.FromArgb(29, 29, 32) : Color.FromArgb(235, 235, 239);
        muted = light ? Color.FromArgb(103, 103, 110) : Color.FromArgb(170, 170, 178);
        divider = light ? Color.FromArgb(218, 218, 223) : Color.FromArgb(62, 62, 68);
        accent = MonitorOptions.VisibleAccent(raw, light);
        selection = MonitorOptions.Mix(canvas, raw, light ? 13 : 20);
        iconAccent = MonitorOptions.Mix(light ? Color.Black : Color.White, accent, light ? 68 : 70);
    }

    private static bool LightMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("SystemUsesLightTheme") is int system) return system != 0;
            if (key?.GetValue("AppsUseLightTheme") is int apps) return apps != 0;
        }
        catch (Exception) { /* Use the current Windows menu colour. */ }
        return SystemColors.Menu.GetBrightness() >= 0.5f;
    }

    internal static void Apply(ContextMenuStrip menu)
    {
        if (SystemInformation.HighContrast)
        {
            menu.RenderMode = ToolStripRenderMode.System;
            menu.BackColor = SystemColors.Menu;
            menu.ForeColor = SystemColors.MenuText;
            return;
        }
        var renderer = new TemperatureMenuRenderer(LightMode(), MonitorOptions.ReadAccent());
        menu.Renderer = renderer;
        menu.BackColor = renderer.canvas;
        menu.ForeColor = renderer.ink;
    }

    private static int Px(ToolStripItem item, int size) =>
        Math.Max(1, (int)Math.Round(size * (item.Owner?.DeviceDpi ?? 96) / 96.0));

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(canvas);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(divider);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    // The check is drawn in the same slot as the other command glyphs.
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(divider);
        int inset = Px(e.Item, 10), y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, inset, y, e.Item.Width - inset, y);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        bool hot = item.Enabled && item.Selected;
        using var fill = new SolidBrush(hot ? selection : canvas);
        e.Graphics.FillRectangle(fill, 0, 0, item.Width, item.Height);
        if (!hot) return;
        using var marker = new SolidBrush(accent);
        int x = item.RightToLeft == RightToLeft.Yes ? item.Width - Px(item, 6) : Px(item, 4);
        e.Graphics.FillRectangle(marker, x, Px(item, 4), Px(item, 2), item.Height - Px(item, 8));
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var item = e.Item;
        e.TextColor = item.Enabled ? ink : muted;
        base.OnRenderItemText(e);
        bool active = item is ToolStripMenuItem { Checked: true };
        string glyph = active ? "\uE73E" : item.Text switch
        {
            "Show Window" => "\uE8A7",
            "Restore missing CPU icon" => "\uE7A7",
            "Refresh temperature tray icons" => "\uE72C",
            "Set up CPU sensor access (PawnIO)..." or
            "Run as Administrator" => "\uEA18",
            "System Information..." => "\uE946",
            "Temperature History..." => "\uE9D9",
            "LegionShell Settings" => "\uE713",
            _ => "\uE739"
        };
        int margin = Px(item, 30);
        int left = item.RightToLeft == RightToLeft.Yes ? item.Width - margin : 0;
        using var font = new Font("Segoe MDL2 Assets", Px(item, 14), FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(e.Graphics, glyph, font, new Rectangle(left, 0, margin, item.Height),
            !item.Enabled ? muted : active || item.Selected ? iconAccent : ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
