using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Single producer (sensor worker), snapshots on demand by the tray UI.
internal sealed class TemperatureHistory
{
    internal const int WindowMs = 300_000;
    internal readonly record struct Sample(long Time, float? Cpu, float? Gpu, int Interval);
    internal static readonly TemperatureHistory Live = new();
    private readonly Queue<Sample> samples = new(320);

    private static float? Valid(float? value) => value is >= 0 and <= 150 ? value : null;

    internal void Record(long now, float? cpu, float? gpu, int interval)
    {
        lock (samples)
        {
            while (samples.Count >= 320 || (samples.Count > 0 && now - samples.Peek().Time > WindowMs))
                samples.Dequeue();
            samples.Enqueue(new(now, Valid(cpu), Valid(gpu), interval));
        }
    }

    internal Sample[] Snapshot(long now)
    {
        lock (samples)
            return samples.Where(s => now - s.Time <= WindowMs).ToArray();
    }

    internal static bool Verify()
    {
        var history = new TemperatureHistory();
        history.Record(0, 42, 50, 2000);
        history.Record(2000, null, 60, 2000);
        history.Record(4000, float.NaN, 151, 2000);
        var data = history.Snapshot(WindowMs);
        if (data.Length != 3 || data[0].Cpu != 42 || data[1].Cpu != null ||
            data[1].Gpu != 60 || data[2].Cpu != null || data[2].Gpu != null ||
            history.Snapshot(WindowMs + 1).Length != 2) return false;
        for (int i = 0; i < 500; i++) history.Record(5000 + i, 55, 62, 1000);
        return history.Snapshot(5500).Length == 320 && history.Snapshot(WindowMs + 5500).Length == 0;
    }
}

internal sealed class TemperatureGraphs : Control
{
    private readonly TemperatureHistory history;
    private MonitorOptions options = MonitorOptions.Load();

    internal TemperatureGraphs(TemperatureHistory history)
    {
        this.history = history;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "CPU and GPU temperature history";
        AccessibleRole = AccessibleRole.Graphic;
        BackColor = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(23, 23, 26);
        ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : Color.WhiteSmoke;
    }

    internal void UpdateOptions(MonitorOptions settings)
    {
        options = settings;
        if (Visible) Invalidate();
    }

    private static float? Reading(TemperatureHistory.Sample s, bool cpu) => cpu ? s.Cpu : s.Gpu;
    private static bool Stale(long age, int interval) => age > interval * 2 + 1500;
    private static string Degrees(float? value) => value is float t ? $"{t:0.#} °C" : "N/A";

    internal string CopyText()
    {
        long now = Environment.TickCount64;
        var lines = new List<string> { "Seconds ago\tCPU (°C)\tGPU (°C)" };
        foreach (var s in history.Snapshot(now))
            lines.Add($"{(now - s.Time) / 1000.0:0.0}\t{s.Cpu?.ToString("0.#") ?? "N/A"}\t{s.Gpu?.ToString("0.#") ?? "N/A"}");
        return string.Join(Environment.NewLine, lines);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        long now = Environment.TickCount64;
        var data = history.Snapshot(now);
        float scale = DeviceDpi / 96f;
        int line = Font.Height + 4;
        int left = TextRenderer.MeasureText("150°", Font).Width + 4;
        int right = Width - 12;
        int height = (Height - line - 4) / 2;
        if (height < line + 18 || right <= left) return;
        bool contrast = SystemInformation.HighContrast;
        Color muted = contrast ? ForeColor : Color.FromArgb(183, 185, 194);
        using var grid = new Pen(contrast ? ForeColor : Color.FromArgb(54, 55, 62));
        using var title = new Font(Font, FontStyle.Bold);
        void Label(string text, int x, int y, int width, Color color, bool bold = false,
            TextFormatFlags align = TextFormatFlags.Left) =>
            TextRenderer.DrawText(g, text, bold ? title : Font, new Rectangle(x, y, width, line),
                color, align | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int ceiling = data.Any(s => s.Cpu > 100 || s.Gpu > 100) ? 150 : 100;
        var descriptions = new List<string>();
        for (int row = 0; row < 2; row++)
        {
            bool cpu = row == 0;
            string name = cpu ? "CPU" : "GPU";
            bool enabled = options.Enabled && (cpu ? options.ShowCpu : options.ShowGpu);
            Color color = cpu ? options.CpuNumberColor : options.GpuNumberColor;
            if (contrast) color = ForeColor;
            else if (color.GetBrightness() < 0.25f) color = MonitorOptions.Mix(color, Color.White, 45);
            int y = row * height;
            int top = y + line + 5, bottom = y + height - 6;
            float? current = enabled && data.Length > 0 && !Stale(now - data[^1].Time, data[^1].Interval)
                ? Reading(data[^1], cpu) : null;
            var values = data.Select(s => Reading(s, cpu)).Where(v => v.HasValue).ToArray();
            string heading = name + "   " + (enabled ? Degrees(current) : "Off");
            string range = values.Length == 0 ? "" : $"Min  {Degrees(values.Min())}      Max  {Degrees(values.Max())}";
            descriptions.Add(heading + " " + range);
            Label(heading, 8, y, Width / 2, color, true);
            Label(range, Width / 2, y, right - Width / 2, muted, false, TextFormatFlags.Right);
            g.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i <= 2; i++)
            {
                int py = bottom - (bottom - top) * i / 2;
                g.DrawLine(grid, left, py, right, py);
                if (i != 1 || bottom - top >= 3 * line)
                    Label($"{ceiling * i / 2}°", 0, py - line / 2, left - 4, muted, false, TextFormatFlags.Right);
            }
            for (int i = 0; i <= 5; i++)
            {
                int px = left + (right - left) * i / 5;
                g.DrawLine(grid, px, top, px, bottom);
                if (!cpu)
                    Label(i == 5 ? "Now" : $"{5 - i} min", Math.Clamp(px - 40, 0, Math.Max(0, Width - 80)),
                        bottom + 6, 80, muted, false, TextFormatFlags.HorizontalCenter);
            }
            if (values.Length == 0)
            {
                Label(!enabled ? "Enable this sensor in Temperature Monitor settings" :
                    "Waiting for readings from the temperature monitor", left, (top + bottom - line) / 2,
                    right - left, muted, false, TextFormatFlags.HorizontalCenter);
                continue;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 2 * scale) { LineJoin = LineJoin.Round };
            using var dot = new SolidBrush(color);
            PointF? previous = null;
            long last = 0;
            foreach (var sample in data)
            {
                if (Reading(sample, cpu) is not float value) { previous = null; continue; }
                float x = right - (right - left) * ((now - sample.Time) / (float)TemperatureHistory.WindowMs);
                float py = bottom - (bottom - top) * value / ceiling;
                var point = new PointF(x, py);
                if (previous is PointF start && !Stale(sample.Time - last, sample.Interval))
                    g.DrawLine(pen, start, point);
                else
                    g.FillEllipse(dot, x - 2 * scale, py - 2 * scale, 4 * scale, 4 * scale);
                previous = point;
                last = sample.Time;
            }
            if (previous is PointF end && current.HasValue)
                g.FillEllipse(dot, end.X - 3 * scale, end.Y - 3 * scale, 6 * scale, 6 * scale);
        }
        AccessibleDescription = string.Join(". ", descriptions);
    }
}
