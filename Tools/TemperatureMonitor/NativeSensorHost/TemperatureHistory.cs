using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep a minute-spaced series only for active history. Never fill gaps
// after sleep or start a timer to collect data from an inactive source.
internal sealed class DaySamples<T> where T : struct
{
    internal const int Duration = 86_400_000;
    private readonly Queue<(long Time,T Value)> points = new();
    private long? last;

    internal void Add(long now, T value)
    {
        if (last.HasValue && now - last.Value < 60_000) return;
        while (points.TryPeek(out var p) && now - p.Time > Duration) points.Dequeue();
        points.Enqueue((now, value));
        last = now;
    }

    internal IEnumerable<T> Values(long now, int duration)
    {
        foreach (var p in points)
            if (now - p.Time <= duration) yield return p.Value;
    }

    internal void Reset()
    {
        last = null;
        points.Clear();
        points.TrimExcess();
    }
}

// Single producer (sensor worker), snapshots on demand by the tray UI.
internal sealed class TemperatureHistory
{
    private const int WindowMs = 3_600_000;
    private readonly int Capacity; // Both endpoints at the fastest (1 s) poll rate.
    internal readonly record struct Sample(long Time, float? Cpu, float? Gpu, int Interval);
    internal static readonly TemperatureHistory Live = new();
    internal static readonly TemperatureHistory[] Groups = { Live, new(true), new(true), new(true), new(true), new(true), new(true) };
    private readonly bool extended;
    internal TemperatureHistory(bool extended = false, int capacity = 3601)
    {
        this.extended = extended;
        Capacity = capacity;
    }
    private const int InitialCapacity = 64;
    private readonly Queue<Sample> samples = new(InitialCapacity);
    private readonly DaySamples<Sample> day = new();
    private Sample latest;

    private float? Valid(float? value) => value is float v && float.IsFinite(v) && v >= 0 &&
        (extended || v <= 150) ? v : null;

    internal void Record(long now, float? cpu, float? gpu, int interval)
    {
        lock (samples)
        {
            while (samples.Count >= Capacity || (samples.Count > 0 && now - samples.Peek().Time > WindowMs))
                samples.Dequeue();
            // Grow only as readings arrive. At the logical limit, release
            // the excess from Queue's geometric growth (once, not per poll).
            latest = new(now, Valid(cpu), Valid(gpu), interval);
            samples.Enqueue(latest);
            if (Capacity >= 3601) day.Add(now, latest with { Interval = 60000 });
            if (samples.Count == Capacity && samples.EnsureCapacity(0) > Capacity)
                samples.TrimExcess();
        }
    }

    private readonly Queue<Sample> recent = new(24);

    internal void RecordRecent(long now, float? first, float? second, int interval)
    {
        lock (samples)
        {
            if (recent.Count >= 24) recent.Dequeue();
            recent.Enqueue(new(now, Valid(first), Valid(second), interval));
        }
    }

    internal Sample[] GraphData(long now, int duration, Indicator first, Indicator second)
    {
        bool fullA = first.Enabled && first.History, fullB = second.Enabled && second.History;
        bool shortA = first.Widget && !fullA, shortB = second.Widget && !fullB;
        lock (samples)
        {
            if (!shortA && !shortB) return Snapshot(now, duration);
            // Merge by sampling time so copy, labels and curves agree for mixed pairs.
            var rows = new SortedDictionary<long, Sample>();
            if (fullA || fullB)
                foreach (var s in Range(now, duration))
                    rows[s.Time] = new(s.Time, fullA ? s.Cpu : null, fullB ? s.Gpu : null, s.Interval);
            foreach (var s in recent)
            {
                if (now - s.Time > duration) continue;
                rows.TryGetValue(s.Time, out var existing);
                rows[s.Time] = new(s.Time, shortA ? s.Cpu : existing.Cpu,
                    shortB ? s.Gpu : existing.Gpu, s.Interval);
            }
            return rows.Values.ToArray();
        }
    }

    internal void Reset()
    {
        lock (samples)
        {
            day.Reset();
            samples.Clear();
            recent.Clear();
            if (samples.EnsureCapacity(0) > InitialCapacity)
            {
                samples.TrimExcess();
                samples.EnsureCapacity(InitialCapacity);
            }
        }
    }

    private IEnumerable<Sample> Range(long now, int duration)
    {
        if (duration <= WindowMs || Capacity < 3601)
        {
            foreach (var s in samples)
                if (now - s.Time <= duration) yield return s;
            yield break;
        }
        foreach (var s in day.Values(now, duration))
            if (s.Time < latest.Time) yield return s;
        if (samples.Count != 0 && now - latest.Time <= duration) yield return latest;
    }

    internal Sample[] Snapshot(long now, int duration = WindowMs)
    {
        lock (samples)
            return Range(now, duration).ToArray();
    }

    // Weight each reading by its scheduled observation interval, bounded by
    // the next actual reading. Do not extend it across missing-poll gaps.
    internal static (float? Min, float? Max, float? Average) Statistics(Sample[] data, bool cpu)
    {
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        double sum = 0;
        long total = 0;
        for (int i = 0; i < data.Length; i++)
        {
            var sample = data[i];
            if ((cpu ? sample.Cpu : sample.Gpu) is not float value) continue;
            long weight = Math.Max(1, i + 1 < data.Length
                ? Math.Min(sample.Interval, data[i + 1].Time - sample.Time)
                : sample.Interval);
            min = Math.Min(min, value);
            max = Math.Max(max, value);
            sum += (double)value * weight;
            total += weight;
        }
        return total == 0 ? (null, null, null) : (min, max, (float)(sum / total));
    }

    internal static bool Verify()
    {
        if (!PerformanceDashboard.Verify()) return false;
        var live = new TemperatureHistory(true, 61);
        for (int i = 0; i < 80; ++i) live.Record(i * 1000, 0.015f, 2, 1000);
        if (live.Snapshot(79000, 60000).Length != 61 ||
            TemperatureGraphs.Rate(0.00025f) != "250 B/s" ||
            TemperatureGraphs.Rate(0.015f) != "15 KB/s" ||
            TemperatureGraphs.Rate(2) != "2 MB/s" ||
            TemperatureGraphs.Rate(1000) != "1 GB/s" ||
            TemperatureGraphs.NetworkCeiling(0.015f) is < 0.015f or > 0.021f) return false;
        var history = new TemperatureHistory();
        var widget = Indicator.Defaults[0] with { Widget = true, Enabled = false };
        var tray = Indicator.Defaults[1];
        for (int i = 0; i < 30; ++i)
        {
            history.Record(i * 1000, null, 50, 1000);
            history.RecordRecent(i * 1000, i, null, 1000);
        }
        var paired = history.GraphData(30000, WindowMs, widget, tray);
        if (paired.Length != 30 || paired[5].Cpu != null || paired[6].Cpu != 6 ||
            paired[^1].Gpu != 50 || history.Snapshot(30000)[^1].Cpu != null) return false;
        history.Reset();
        if (history.GraphData(30000, WindowMs, widget, tray).Length != 0) return false;
        if (history.samples.EnsureCapacity(0) != InitialCapacity) return false;
        history.Record(0, 42, 50, 2000);
        history.Record(2000, null, 60, 2000);
        history.Record(4000, float.NaN, 151, 2000);
        var data = history.Snapshot(WindowMs);
        if (data.Length != 3 || data[0].Cpu != 42 || data[1].Cpu != null ||
            data[1].Gpu != 60 || data[2].Cpu != null || data[2].Gpu != null ||
            history.Snapshot(WindowMs + 1).Length != 2) return false;
        history.Reset();
        for (int i = 0; i <= 3700; i++) history.Record(i * 1000L, 55, 62, 1000);
        foreach (int minutes in new[] { 5, 15, 30, 60 })
            if (history.Snapshot(3700000, minutes * 60000).Length != minutes * 60 + 1)
                return false;
        history.Reset();
        if (history.Snapshot(3700000).Length != 0 ||
            history.samples.EnsureCapacity(0) != InitialCapacity) return false;
        for (int n = 0; n <= 1500; n++) history.Record(n * 60000L, n % 70, null, 1000);
        history.Record(90001000, 75, null, 1000);
        var day = history.Snapshot(90001000, DaySamples<Sample>.Duration);
        if (day.Length != 1441 || day[0].Time != 3660000 || day[^1].Cpu != 75 ||
            day[^1].Interval != 1000 || day[0].Interval != 60000) return false;
        history.Reset();
        if (history.Snapshot(90001000, DaySamples<Sample>.Duration).Length != 0) return false;
        var weighted = Statistics(new Sample[] { new(0, 40, null, 6000), new(6000, 60, null, 2000) }, true);
        if (weighted.Min != 40 || weighted.Max != 60 || weighted.Average != 45) return false;
        long now = Environment.TickCount64;
        history.Record(now - 4000, 50, 65, 2000);
        history.Record(now - 2000, null, 67, 2000);
        history.Record(now, 54, 63, 2000);
        using var chart = new TemperatureGraphs(history) { Size = new Size(680, 300) };
        using var bitmap = new Bitmap(680, 300);
        chart.DrawToBitmap(bitmap, chart.ClientRectangle);
        return chart.CopyText().Contains("N/A\t67") && chart.CopyText().Contains("54\t63") &&
            chart.AccessibleDescription?.Contains("Avg  52 °C") == true;
    }
}

internal sealed class TemperatureGraphs : Control
{
    private TemperatureHistory history;
    private int group;
    internal void SelectGroup(int index)
    {
        group = index;
        history = TemperatureHistory.Groups[group];
        AccessibleName = First.Name + " and " + Second.Name;
        Invalidate();
    }
    private Indicator First => options.Indicators[group * 2];
    private Indicator Second => options.Indicators[group * 2 + 1];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Minutes { get; set; } = 5;
    internal bool LiveTraffic => group == 4 && Minutes == 1;
    internal readonly TemperatureHistory Traffic = new(true, 61);
    private TemperatureHistory.Sample[] Readings(long now) => LiveTraffic
        ? Traffic.Snapshot(now, Duration) : history.GraphData(now, Duration, First, Second);

    // Counters and exported data use decimal MB/s. Pick readable display units
    // independently for each direction, including very small background transfers.
    internal static string Rate(float mb) => mb switch
    {
        < 0.001f => $"{mb * 1000000:0} B/s",
        < 1 => $"{mb * 1000:0.#} KB/s",
        < 1000 => $"{mb:0.##} MB/s",
        _ => $"{mb / 1000:0.##} GB/s"
    };

    internal static float NetworkCeiling(float peak)
    {
        if (peak <= 0) return 0.001f;
        float step = MathF.Pow(10, MathF.Floor(MathF.Log10(peak)));
        return MathF.Max(0.000002f, MathF.Ceiling(peak / step) * step);
    }
    private int Duration => Minutes * 60_000;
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


    internal string CopyText()
    {
        long now = Environment.TickCount64;
        string digits = group == 4 ? "0.######" : group == 6 ? "0.###" : "0.#";
        var lines = new List<string> { $"Seconds ago\t{First.Name} ({First.Unit})\t{Second.Name} ({Second.Unit})" };
        foreach (var s in Readings(now))
            lines.Add($"{(now - s.Time) / 1000.0:0.0}\t{s.Cpu?.ToString(digits) ?? "N/A"}\t{s.Gpu?.ToString(digits) ?? "N/A"}");
        return string.Join(Environment.NewLine, lines);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        long now = Environment.TickCount64;
        var data = Readings(now);
        float scale = DeviceDpi / 96f;
        int line = Font.Height + 4;
        int left = TextRenderer.MeasureText(group == 4 ? "999.9 MB/s" : "10000", Font).Width + 4;
        int right = Width - 12;
        int tickWidth = TextRenderer.MeasureText("60 min", Font).Width + 8;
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

    
        var descriptions = new List<string>();
        for (int row = 0; row < 2; row++)
        {
            bool cpu = row == 0;
            var indicator = cpu ? First : Second;
            string name = group == 0 ? (cpu ? "CPU" : "GPU") : indicator.Name;
            string FormatValue(float? value) => value is float t
                ? (group == 4 ? Rate(t) : indicator.Unit == "V" ? $"{t:0.000} V" : $"{t:0.#} {indicator.Unit}") : "N/A";
            bool fullHistory = indicator.Enabled && indicator.History;
            bool enabled = LiveTraffic || fullHistory || indicator.Widget;
            Color color = MonitorOptions.FromColorRef(indicator.Widget && !fullHistory ? indicator.WidgetColor : indicator.ColorRef);
            var stats = enabled ? TemperatureHistory.Statistics(data, cpu) : default;
            float peak = stats.Max ?? 0;
            float ceiling = indicator.Unit switch
            {
                "MB/s" => NetworkCeiling(peak),
                "%" => 100, "°C" => peak > 100 ? 150 : 100,
                _ => Math.Max(2, MathF.Ceiling(peak * 0.55f) * 2)
            };
            if (contrast) color = ForeColor;
            else if (color.GetBrightness() < 0.25f) color = MonitorOptions.Mix(color, Color.White, 45);
            int y = row * height;
            int top = y + line + 5, bottom = y + height - 6;
            float? current = enabled && data.Length > 0 && !Stale(now - data[^1].Time, data[^1].Interval)
                ? Reading(data[^1], cpu) : null;
            string heading = name + "   " + (enabled ? FormatValue(current) : "Off");
            string range = !stats.Average.HasValue ? "" : $"Min  {FormatValue(stats.Min)}    Max  {FormatValue(stats.Max)}    Avg  {FormatValue(stats.Average)}";
            if (!LiveTraffic && indicator.Widget && !fullHistory) range = "Last 24 samples   " + range;
            descriptions.Add(heading + " " + range);
            Label(heading, 8, y, Width / 3, color, true);
            Label(range, Width / 3, y, right - Width / 3, muted, false, TextFormatFlags.Right);
            g.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i <= 2; i++)
            {
                int py = bottom - (bottom - top) * i / 2;
                g.DrawLine(grid, left, py, right, py);
                if (i != 1 || bottom - top >= 3 * line)
                    Label(group == 4 ? Rate(ceiling * i / 2) : $"{ceiling * i / 2:0}", 0, py - line / 2, left - 4, muted, false, TextFormatFlags.Right);
            }
            for (int i = 0; i <= 5; i++)
            {
                int px = left + (right - left) * i / 5;
                g.DrawLine(grid, px, top, px, bottom);
                if (!cpu)
                    Label(i == 5 ? "Now" : LiveTraffic ? $"{12 * (5 - i)} s" : Minutes == 1440 ? $"{24.0 * (5 - i) / 5:0.#} h" : $"{Minutes * (5 - i) / 5} min", Math.Clamp(px - tickWidth / 2, 0, Math.Max(0, Width - tickWidth)),
                        bottom + 6, tickWidth, muted, false, TextFormatFlags.HorizontalCenter);
            }
            if (!stats.Average.HasValue)
            {
                Label(!enabled ? "Enable this indicator and its history in Hardware Monitor settings" :
                    "Waiting for a supported reading", left, (top + bottom - line) / 2,
                    right - left, muted, false, TextFormatFlags.HorizontalCenter);
                continue;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(color, 2 * scale) { LineJoin = LineJoin.Round };
            using var dot = new SolidBrush(color);
            PointF? previous = null;
            long last = 0;
            int lastInterval = 0;
            foreach (var sample in data)
            {
                if (Reading(sample, cpu) is not float value) { previous = null; continue; }
                float x = right - (right - left) * ((now - sample.Time) / (float)Duration);
                float py = bottom - (bottom - top) * value / ceiling;
                var point = new PointF(x, py);
                if (previous is PointF start && !Stale(sample.Time - last, lastInterval))
                    g.DrawLine(pen, start, point);
                else
                    g.FillEllipse(dot, x - 2 * scale, py - 2 * scale, 4 * scale, 4 * scale);
                previous = point;
                last = sample.Time;
                lastInterval = sample.Interval;
            }
            if (previous is PointF end && current.HasValue)
                g.FillEllipse(dot, end.X - 3 * scale, end.Y - 3 * scale, 6 * scale, 6 * scale);
        }
        AccessibleDescription = string.Join(". ", descriptions);
    }
}

internal sealed class TemperatureHistoryForm : Form
{
    private readonly TemperatureGraphs chart;
    private readonly ComboBox groups = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 185,
        AccessibleName = "History group" };
    internal bool LiveTraffic => chart.LiveTraffic;
    internal event Action? RangeChanged;
    private readonly System.Windows.Forms.Timer trafficTimer = new() { Interval = 1000 };
    private IndicatorSampler? trafficSampler;
    private bool readingTraffic;
    private int historyMinutes = 5;
    private readonly Button liveButton;

    internal void SelectGroup(int index)
    {
        if (index == 4 && groups.SelectedIndex == 4) ChangeRange(1);
        else groups.SelectedIndex = index;
    }

    private void ChangeRange(int minutes)
    {
        if (minutes != 1) historyMinutes = minutes;
        chart.Minutes = minutes;
        UpdateTraffic();
        StyleButtons();
        chart.Invalidate();
        RangeChanged?.Invoke();
    }

    private void UpdateTraffic()
    {
        bool active = Visible && !IsDisposed && !Disposing &&
            WindowState != FormWindowState.Minimized && LiveTraffic;
        if (active == (trafficSampler != null)) return;
        if (!active)
        {
            trafficTimer.Stop();
            trafficSampler = null;
            return;
        }
        trafficSampler = new IndicatorSampler();
        chart.Traffic.Reset();
        trafficTimer.Start();
        ReadTraffic();
    }

    private async void ReadTraffic()
    {
        var sampler = trafficSampler;
        if (sampler == null || readingTraffic) return;
        readingTraffic = true;
        try
        {
            long now = Environment.TickCount64;
            var rates = await Task.Run(() => sampler.Network(now));
            if (sampler != trafficSampler || IsDisposed || Disposing) return;
            chart.Traffic.Record(now, rates.Rx, rates.Tx, 1000);
            chart.Invalidate();
        }
        finally { readingTraffic = false; }
    }
    private readonly Icon windowIcon;
    private readonly FlowLayoutPanel toolbar = new()
    {
        Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6)
    };
    private Color accent;

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!SystemInformation.HighContrast)
        {
            int dark = 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        }
    }

    internal TemperatureHistoryForm(TemperatureHistory history)
    {
        Text = "Temperature History - LegionShell";
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        // Provide both title-bar and taskbar icon handles. The helper's own
        // executable has the same branded icon for shell fallback/grouping.
        windowIcon = LegionShellWindowIcon.Create();
        Icon = windowIcon;
        ShowIcon = true;
        MinimumSize = new Size(640, 360);
        ClientSize = new Size(760, 440);
        chart = new TemperatureGraphs(history);
        BackColor = SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(18, 18, 20);
        ForeColor = SystemInformation.HighContrast ? SystemColors.ControlText : Color.WhiteSmoke;
        Controls.Add(chart);
        Controls.Add(toolbar);

        Button AddButton(string label, Action action)
        {
            var button = new Button
            {
                Text = label, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 4, 8, 4), FlatStyle = FlatStyle.Flat
            };
            button.Click += (_, _) => action();
            toolbar.Controls.Add(button);
            return button;
        }

        groups.Items.AddRange(new object[] { "CPU / GPU temperatures", "CPU / GPU utilisation",
            "RAM / VRAM", "CPU / GPU power", "Download / upload", "GPU fan / drive temperature", "Board fan / CPU Vcore" });
        toolbar.Controls.Add(groups);
        liveButton = AddButton("Live 60 s", () => ChangeRange(1));
        liveButton.Tag = 1;
        groups.SelectedIndexChanged += (_, _) =>
        {
            chart.SelectGroup(groups.SelectedIndex);
            bool network = groups.SelectedIndex == 4;
            liveButton.Visible = network;
            Text = network ? "Network activity - LegionShell" :
                groups.SelectedIndex == 0 ? "Temperature History - LegionShell" : "Performance History - LegionShell";
            ChangeRange(network ? 1 : historyMinutes);
        };
        trafficTimer.Tick += (_, _) => ReadTraffic();
        VisibleChanged += (_, _) => UpdateTraffic();
        SizeChanged += (_, _) => UpdateTraffic();
        groups.SelectedIndex = 0;
        foreach (int minutes in new[] { 5, 15, 30, 60, 1440 })
        {
            AddButton(minutes == 1440 ? "24 h" : minutes == 60 ? "1 h" : $"{minutes} min", () => ChangeRange(minutes)).Tag = minutes;
        }
        AddButton("Copy data", () =>
        {
            try { Clipboard.SetText(chart.CopyText()); }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                MessageBox.Show(this, "The clipboard is busy. Please try again.", Text);
            }
        });
        AddButton("Reset history", () =>
        {
            if (LiveTraffic) chart.Traffic.Reset();
            else TemperatureHistory.Groups[groups.SelectedIndex].Reset();
            chart.Invalidate();
        });
        Activated += (_, _) => StyleButtons();
        StyleButtons();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            trafficSampler = null;
            trafficTimer.Dispose();
        }
        try { base.Dispose(disposing); }
        finally { if (disposing) windowIcon?.Dispose(); }
    }

    private void StyleButtons()
    {
        accent = MonitorOptions.ReadAccent();
        bool contrast = SystemInformation.HighContrast;
        Color highlight = contrast ? SystemColors.Highlight : MonitorOptions.VisibleAccent(accent, false);
        foreach (Button button in toolbar.Controls.OfType<Button>())
        {
            bool selected = button.Tag is int period && period == chart.Minutes;
            button.AccessibleDescription = selected ? "Selected time range" : null;
            button.FlatAppearance.BorderColor = selected ? highlight : BackColor;
            button.FlatAppearance.MouseOverBackColor = contrast ? SystemColors.ControlDark :
                MonitorOptions.Mix(BackColor, highlight, 18);
            button.BackColor = !selected ? BackColor : contrast ? highlight :
                MonitorOptions.Mix(BackColor, highlight, 25);
            button.ForeColor = selected && contrast ? SystemColors.HighlightText : ForeColor;
        }
    }

    internal void UpdateOptions(MonitorOptions settings)
    {
        if (!Visible || WindowState == FormWindowState.Minimized) return;
        if (accent != MonitorOptions.ReadAccent()) StyleButtons();
        chart.UpdateOptions(settings);
    }
}
