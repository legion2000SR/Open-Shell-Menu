using Microsoft.Win32;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class TemperatureMenuRenderer : ToolStripProfessionalRenderer
{
    // Match StartContext::Popup in StartContextMenu.h. Selection uses the raw
    // accent. The marker, glyphs and icon backgrounds use its readable variant.
    private readonly Color canvas, ink, muted, accent, selection, iconAccent, iconBackground, divider;

    private TemperatureMenuRenderer(bool light, Color raw)
    {
        RoundedEdges = false;
        canvas = light ? Color.FromArgb(249, 249, 250) : Color.FromArgb(29, 29, 32);
        ink = light ? Color.FromArgb(29, 29, 32) : Color.FromArgb(235, 235, 239);
        muted = light ? Color.FromArgb(103, 103, 110) : Color.FromArgb(170, 170, 178);
        divider = light ? Color.FromArgb(218, 218, 223) : Color.FromArgb(62, 62, 68);
        accent = MonitorOptions.VisibleAccent(raw, light);
        selection = MonitorOptions.Mix(canvas, raw, light ? 13 : 20);
        iconBackground = MonitorOptions.Mix(light ? Color.White : Color.FromArgb(34, 34, 38), accent, light ? 20 : 28);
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
        Color menu = SystemColors.Menu;
        return 299 * menu.R + 587 * menu.G + 114 * menu.B >= 128000;
    }

    internal static void Apply(ContextMenuStrip menu)
    {
        // Read the current shell mode and accent once per invocation, including
        // when the user switches themes while the monitor is already running.
        ApplyPalette(menu, SystemInformation.HighContrast ? null :
            new TemperatureMenuRenderer(LightMode(), MonitorOptions.ReadAccent()));
    }

    private static void ApplyPalette(ToolStripDropDown menu, TemperatureMenuRenderer? renderer)
    {
        if (renderer == null) menu.RenderMode = ToolStripRenderMode.System;
        else menu.Renderer = renderer;
        menu.BackColor = renderer?.canvas ?? SystemColors.Menu;
        menu.ForeColor = renderer?.ink ?? SystemColors.MenuText;
        foreach (ToolStripItem entry in menu.Items)
            if (entry is ToolStripMenuItem { HasDropDownItems: true } parent)
                ApplyPalette(parent.DropDown, renderer);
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
        int inset = Px(e.Item, 14);
        using var brush = new SolidBrush(divider);
        e.Graphics.FillRectangle(brush, inset, e.Item.Height / 2,
            Math.Max(0, e.Item.Width - 2 * inset), Px(e.Item, 1));
    }

    private static void RoundedFill(Graphics graphics, Rectangle rect, int diameter, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;
        diameter = Math.Min(diameter, Math.Min(rect.Width, rect.Height));
        using var path = new GraphicsPath();
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        using var background = new SolidBrush(canvas);
        e.Graphics.FillRectangle(background, 0, 0, item.Width, item.Height);
        if (!item.Enabled || !item.Selected) return;
        var row = new Rectangle(Point.Empty, item.Size);
        row.Inflate(-Px(item, 4), -Px(item, 1));
        RoundedFill(e.Graphics, row, Px(item, 10), selection);
        using var marker = new SolidBrush(accent);
        int x = item.RightToLeft == RightToLeft.Yes ? item.Width - Px(item, 8) : Px(item, 5);
        int inset = Px(item, 5);
        e.Graphics.FillRectangle(marker, x, inset, Px(item, 2), Math.Max(0, item.Height - 2 * inset));
    }

    private Color GlyphColor(bool enabled, bool highlighted) =>
        !enabled ? muted : highlighted ? iconAccent : accent;

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = GlyphColor(e.Item?.Enabled == true, e.Item?.Selected == true);
        base.OnRenderArrow(e);
    }

    private enum CommandGlyph { None, Sliders, DisablePower, EnablePower }

    private static CommandGlyph GlyphFor(string text)
    {
        // Keep the sliders and power commands distinct from indicator switches.
        if (string.Equals(text, "Monitor Options", StringComparison.OrdinalIgnoreCase))
            return CommandGlyph.Sliders;
        if (string.Equals(text, "Disable Hardware Monitor", StringComparison.OrdinalIgnoreCase))
            return CommandGlyph.DisablePower;
        if (string.Equals(text, "Enable Hardware Monitor", StringComparison.OrdinalIgnoreCase))
            return CommandGlyph.EnablePower;
        return CommandGlyph.None;
    }

    private static void DrawCommandGlyph(Graphics graphics, Rectangle bounds, int size,
        CommandGlyph glyph, Color color)
    {
        // Draw vector outlines in a 16-unit coordinate space, centred in
        // the existing icon margin. No additional GDI bitmaps or fonts.
        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(bounds.Left + (bounds.Width - size) / 2f,
                bounds.Top + (bounds.Height - size) / 2f);
            graphics.ScaleTransform(size / 16f, size / 16f);
            using var pen = new Pen(color, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            if (glyph == CommandGlyph.Sliders)
            {
                void Track(float y, float knob)
                {
                    graphics.DrawLine(pen, 1.5f, y, knob - 2.2f, y);
                    graphics.DrawLine(pen, knob + 2.2f, y, 14.5f, y);
                    graphics.DrawEllipse(pen, knob - 1.65f, y - 1.65f, 3.3f, 3.3f);
                }
                Track(3, 6);
                Track(8, 10);
                Track(13, 7);
            }
            else if (glyph is CommandGlyph.DisablePower or CommandGlyph.EnablePower)
            {
                graphics.DrawArc(pen, 2.1f, 2.1f, 11.8f, 11.8f, -58, 296);
                graphics.DrawLine(pen, 8, 1, 8, 7.3f);
            }
        }
        finally { graphics.Restore(state); }
    }

    internal static bool VerifyCommandGlyphs()
    {
        if (GlyphFor("Monitor options") != CommandGlyph.Sliders ||
            GlyphFor("Disable Hardware Monitor") != CommandGlyph.DisablePower ||
            GlyphFor("Enable Hardware Monitor") != CommandGlyph.EnablePower ||
            GlyphFor("Show CPU temperature") != CommandGlyph.None ||
            GlyphFor("Show GPU temperature") != CommandGlyph.None) return false;

        // Known results from the native Start popup for the default accent.
        // Also cover a custom colour, and both contrast adjustments at extremes.
        Color red = MonitorOptions.FromColorRef(0x483FE0);
        if (!VerifyPalette(false, red, Color.FromArgb(68,35,40), Color.FromArgb(87,42,47), Color.FromArgb(233,120,126)) ||
            !VerifyPalette(true, red, Color.FromArgb(245,224,226), Color.FromArgb(248,216,218), Color.FromArgb(152,42,48)) ||
            !VerifyPalette(false, Color.FromArgb(10,120,219), Color.FromArgb(25,47,69), Color.FromArgb(27,58,88), Color.FromArgb(83,160,229)) ||
            new TemperatureMenuRenderer(false, Color.Black).accent != Color.FromArgb(102,102,102) ||
            new TemperatureMenuRenderer(true, Color.White).accent != Color.FromArgb(147,147,147)) return false;
        return true;
    }

    private static bool VerifyPalette(bool light, Color raw, Color expectedSelection,
        Color expectedBackground, Color expectedIcon)
    {
        var renderer = new TemperatureMenuRenderer(light, raw);
        if (renderer.selection != expectedSelection || renderer.iconBackground != expectedBackground ||
            renderer.GlyphColor(true, true) != expectedIcon || renderer.GlyphColor(true, false) != raw ||
            renderer.GlyphColor(false, true) != renderer.muted) return false;

        using var menu = new ContextMenuStrip();
        var parent = new ToolStripMenuItem("Options");
        parent.DropDownItems.Add("Child");
        menu.Items.Add(parent);
        ApplyPalette(menu, renderer);
        if (!ReferenceEquals(parent.DropDown.Renderer, renderer) || parent.DropDown.BackColor != renderer.canvas ||
            parent.DropDown.ForeColor != renderer.ink) return false;
        ApplyPalette(menu, null);
        if (menu.Renderer is TemperatureMenuRenderer || parent.DropDown.Renderer is TemperatureMenuRenderer ||
            parent.DropDown.BackColor != SystemColors.Menu || parent.DropDown.ForeColor != SystemColors.MenuText) return false;

        foreach (int size in new[] { 16, 32 })
        {
            foreach (var glyph in new[] { CommandGlyph.Sliders, CommandGlyph.DisablePower, CommandGlyph.EnablePower })
            {
                using var bitmap = new Bitmap(size + 8, size + 8);
                using (var graphics = Graphics.FromImage(bitmap))
                    DrawCommandGlyph(graphics, new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                        size, glyph, renderer.GlyphColor(true, true));
                int pixels = 0;
                for (int y = 0; y < bitmap.Height; y++)
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        Color pixel = bitmap.GetPixel(x, y);
                        // Antialiased edges round when GDI+ converts premultiplied pixels.
                        if (pixel.A > 100 && Math.Abs(pixel.R - expectedIcon.R) <= 3 &&
                            Math.Abs(pixel.G - expectedIcon.G) <= 3 && Math.Abs(pixel.B - expectedIcon.B) <= 3)
                            pixels++;
                    }
                if (pixels < size) return false;
            }
        }
        return true;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var item = e.Item;
        e.TextColor = item.Enabled ? ink : muted;
        base.OnRenderItemText(e);
        if (item.Image != null) return;
        // Fit the native 40-pixel icon column to the space WinForms reserves
        // before the text. Mirror the glyph and marker together in RTL menus.
        bool rtl = item.RightToLeft == RightToLeft.Yes;
        int margin = rtl ? item.Width - e.TextRectangle.Right : e.TextRectangle.Left;
        int edge = Px(item, 8);
        int radius = Math.Min(Px(item, 12), Math.Min(item.Height / 2 - Px(item, 1), (margin - edge) / 2));
        if (radius <= 0) return;
        int centre = rtl ? item.Width - edge - radius : edge + radius;
        var bounds = new Rectangle(centre - radius, item.Height / 2 - radius, 2 * radius, 2 * radius);
        bool active = item is ToolStripMenuItem { Checked: true };
        bool highlighted = item.Selected || active;
        Color color = GlyphColor(item.Enabled, highlighted);
        if (item.Enabled && highlighted)
            RoundedFill(e.Graphics, bounds, Px(item, 8), iconBackground);
        var commandGlyph = GlyphFor(item.Text ?? string.Empty);
        if (commandGlyph != CommandGlyph.None)
        {
            DrawCommandGlyph(e.Graphics, bounds, Math.Min(bounds.Width, Px(item, 16)), commandGlyph, color);
            return;
        }
        string glyph = active ? "\uE73E" : item.Text switch
        {
            "Live dashboard..." => "\uE9D2",
            "Network activity..." => "\uE968",
            "Install Sensor Service..." or "Uninstall Sensor Service..." => "\uE713",
            "Show indicators" => "\uE9D2",
            "Show Window" => "\uE8A7",
            "Restore missing CPU icon" => "\uE7A7",
            "Refresh temperature tray icons" => "\uE72C",
            "Retry HAWK sensor access" or
            "Run as Administrator" => "\uEA18",
            "System Information..." => "\uE946",
            "Temperature History..." or "Performance History..." => "\uE9D9",
            "LegionShell Settings" => "\uE713",
            _ => "\uE739"
        };
        using var font = new Font("Segoe MDL2 Assets", Math.Min(bounds.Width, Px(item, 16)), FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(e.Graphics, glyph, font, bounds, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
