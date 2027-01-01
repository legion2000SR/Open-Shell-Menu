using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// UI-thread only. Samples come from the existing worker and are discarded on close.
internal sealed class PerformanceDashboard : Form
{
    private readonly record struct Sample(long Time, float? Cpu, float? Gpu, float? Ram, float? Down, float? Up)
    {
        internal float? Read(int series) => series switch
        {
            0 => Cpu, 1 => Gpu, 2 => Ram, 3 => Down, _ => Up
        };
    }

    private readonly Queue<Sample> samples = new(320);
    private readonly Icon windowIcon = LegionShellWindowIcon.Create();
    private readonly DaySamples<Sample> day = new();
    private readonly ComboBox range = new() { DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 144, AccessibleName = "Dashboard history range" };
    private static readonly int[] Periods = { 60, 300, 900, 3600, 86400 };
    private Sample last;
    private int seconds = 60;

    internal PerformanceDashboard()
    {
        Text = "Live dashboard - LegionShell";
        Icon = windowIcon;
        DoubleBuffered = ResizeRedraw = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(820, 510);
        MinimumSize = new Size(450, 350);
        BackColor = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(17, 17, 19);
        ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : Color.WhiteSmoke;
        range.Items.AddRange(new object[] { "1 minute", "5 minutes", "15 minutes", "1 hour", "24 hours" });
        range.SelectedIndex = 0;
        range.SelectedIndexChanged += (_, _) =>
        {
            if (range.SelectedIndex < 0) return;
            seconds = Periods[range.SelectedIndex];
            Invalidate();
        };
        Controls.Add(range);
        range.Location = new Point(12, 8);
    }

    protected override void Dispose(bool disposing)
    {
        try { base.Dispose(disposing); }
        finally { if (disposing) windowIcon?.Dispose(); }
    }

    internal static Rectangle Fit(Rectangle area, Size size)
    {
        int w = Math.Min(area.Width, size.Width), h = Math.Min(area.Height, size.Height);
        return new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
    }

    internal void PresentAt(Point cursor)
    {
        var area = Screen.FromPoint(cursor).WorkingArea;
        if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
        Bounds = Fit(area, Size);
        if (!Visible) Show();
        Bounds = Fit(area, Size); // account for a DPI change during handle creation
        Activate();
    }

    internal void Consume(DashboardFeed feed)
    {
        if (feed.Take() is not { } update) return;
        var (now, reading) = update;
        float? Value(int i) => reading.At(i) is float v && float.IsFinite(v) && v >= 0 ? v : null;
        last = new Sample(now, Value(2), Value(3), Value(4), Value(8), Value(9));
        while (samples.Count >= 3601 || (samples.TryPeek(out var s) && now - s.Time > 3600000))
            samples.Dequeue();
        samples.Enqueue(last);
        day.Add(now, last);
        Invalidate();
    }

    private IEnumerable<Sample> VisibleSamples()
    {
        long now = last.Time;
        if (seconds == 86400)
        {
            foreach (var s in day.Values(now, seconds * 1000))
                if (s.Time < now) yield return s;
            if (samples.Count != 0) yield return last;
        }
        else
        {
            foreach (var s in samples)
                if (now - s.Time <= seconds * 1000L) yield return s;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int gap = Math.Max(6, DeviceDpi / 10), top = range.Bottom + gap;
        int w = (ClientSize.Width - gap * 3) / 2, h = (ClientSize.Height - top - 2 * gap) / 2;
        bool hc = SystemInformation.HighContrast;
        using var panel = new SolidBrush(hc ? BackColor : Color.FromArgb(31, 31, 35));
        using var grid = new Pen(hc ? ForeColor : Color.FromArgb(64, 64, 70));
        using var title = new Font(Font, FontStyle.Bold);
        Color muted = hc ? ForeColor : Color.Silver;
        void Label(string text, Font font, Color color, Rectangle box, bool right = false) =>
            TextRenderer.DrawText(g, text, font, box, color, TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
                (right ? TextFormatFlags.Right : TextFormatFlags.Left));
        Label(seconds == 86400 ? "Minute samples while open" : "While dashboard is open", Font, muted,
            new Rectangle(range.Right, range.Top, ClientSize.Width - range.Right - gap, range.Height), true);
        if (w < 60 || h < Font.Height * 3) return;

        long start = last.Time - seconds * 1000L;
        float peak = 0;
        foreach (var s in VisibleSamples())
            if (s.Time >= start) peak = Math.Max(peak, Math.Max(s.Down ?? 0, s.Up ?? 0));
        float network = TemperatureGraphs.NetworkCeiling(peak);
        string Rate(float? val) => val is float v ? TemperatureGraphs.Rate(v) : "N/A";
        for (int i = 0; i < 4; i++)
        {
            int x = gap + i % 2 * (w + gap), y = top + i / 2 * (h + gap);
            var tile = new Rectangle(x, y, w, h);
            g.FillRectangle(panel, tile);
            int line = Font.Height + 4;
            var header = new Rectangle(x + gap, y + gap, w - 2 * gap, line);
            string name = i switch { 0 => "CPU", 1 => "GPU", 2 => "RAM", _ => "Network" };
            string value = i == 3 ? "↓ " + Rate(last.Down) + "   ↑ " + Rate(last.Up) :
                last.Read(i) is float v ? $"{v:0.#}%" : "N/A";
            Label(name, title, ForeColor, header);
            Label(i == 3 ? TemperatureGraphs.Rate(network) : "100%", Font, muted, header, true);
            header.Y += line;
            Label(value, title, ForeColor, header);
            var plot = Rectangle.FromLTRB(x + gap, header.Bottom + gap / 2, x + w - gap, y + h - gap);
            if (plot.Height <= 0) continue;
            for (int row = 0; row <= 4; row++)
            {
                int py = plot.Top + plot.Height * row / 4;
                g.DrawLine(grid, plot.Left, py, plot.Right, py);
            }
            for (int series = i; series <= (i == 3 ? 4 : i); series++)
            {
                Color color = hc ? ForeColor : series switch
                {
                    0 => Color.CornflowerBlue, 1 => Color.SpringGreen, 2 => Color.Gold,
                    3 => Color.DeepSkyBlue, _ => Color.HotPink
                };
                using var pen = new Pen(color, Math.Max(1.5f, DeviceDpi / 48f));
                if (series == 4) pen.DashStyle = DashStyle.Dash;
                PointF? prior = null;
                long priorTime = 0;
                foreach (var s in VisibleSamples())
                {
                    if (s.Time < start || s.Read(series) is not float reading) { prior = null; continue; }
                    float fraction = Math.Clamp(reading / (i == 3 ? network : 100f), 0, 1);
                    var point = new PointF(plot.Left + plot.Width * ((s.Time - start) / (seconds * 1000f)),
                        plot.Bottom - plot.Height * fraction);
                    if (prior is PointF p && s.Time - priorTime < (seconds == 86400 ? 90000 : 3500)) g.DrawLine(pen, p, point);
                    else g.DrawEllipse(pen, point.X - 1, point.Y - 1, 2, 2);
                    prior = point;
                    priorTime = s.Time;
                }
            }
        }
    }

    internal static bool Verify()
    {
        var normal = new MonitorOptions();
        var live = normal.ForDashboard();
        if (Indicator.Mask(live.Indicators) != 131 || Indicator.Mask(normal.Indicators) != 3 ||
            live.Indicators.Skip(2).Any(d => d.Widget || d.Enabled) ||
            live.Indicators.Count(d => d.Live) != 5) return false;
        var upper = new Rectangle(-300, -1080, 1920, 1040);
        var left = new Rectangle(-1920, 25, 1920, 1030);
        if (Fit(upper, new Size(800, 600)) != new Rectangle(260, -860, 800, 600) ||
            Fit(left, new Size(4000, 2000)) != left ||
            !left.Contains(Fit(left, new Size(1200, 850)))) return false;
        using var view = new PerformanceDashboard();
        var values = new float?[Indicator.Defaults.Length];
        values[2] = 37; values[4] = 58; values[8] = 3; values[9] = 0;
        var feed = new DashboardFeed();
        var point = SensorSnapshot.Unavailable with { Metrics = values };
        for (int n = 0; n <= 310; n++)
        {
            // Several worker results can share one queued callback. Only the latest
            // pending sample should be consumed, even across unrelated tray paints.
            feed.Publish(n * 1000L - 1, SensorSnapshot.Unavailable);
            feed.Publish(n * 1000L, point);
            view.Consume(feed);
            view.Consume(feed);
            view.Consume(feed);
        }
        using var bitmap = new Bitmap(view.Width, view.Height);
        view.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        var newest = view.last;
        view.range.SelectedIndex = 1;
        if (view.VisibleSamples().Count() != 301 || view.VisibleSamples().First().Time != 10000 ||
            newest.Time != 310000 || newest.Cpu != 37 || newest.Gpu != null || newest.Up != 0) return false;
        for (int n = 311; n <= 3700; n++)
        {
            feed.Publish(n * 1000L, point);
            view.Consume(feed);
        }
        view.range.SelectedIndex = 2;
        if (view.VisibleSamples().Count() != 901) return false;
        view.range.SelectedIndex = 3;
        if (view.VisibleSamples().Count() != 3601) return false;
        view.range.SelectedIndex = 4;
        return view.VisibleSamples().Count() == 63 && view.VisibleSamples().Last().Time == 3700000;
    }
}
