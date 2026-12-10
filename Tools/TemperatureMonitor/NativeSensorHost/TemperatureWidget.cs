using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;

// Separate, taskbar-adjacent UI process. It never injects CLR code into Explorer.
internal sealed class TemperatureWidget : Form
{
    private readonly Computer? computer;
    private readonly int parentPid;
    private readonly bool onTaskbar;
    private bool taskbarPositionAvailable = true;
    private readonly System.Windows.Forms.Timer positioningTimer = new() { Interval = 300 };
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2000 };
    private readonly ContextMenuStrip menu = new();
    private readonly ToolTip tooltip = new() { AutoPopDelay = 12000, InitialDelay = 550, ReshowDelay = 100 };
    private readonly Font labelFont = new("Segoe UI", 9.0f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly SemaphoreSlim sensorGate = new(1, 1);
    private readonly CancellationTokenSource stopped = new();
    private SensorSnapshot snapshot = SensorSnapshot.Unavailable;
    private MonitorOptions options = MonitorOptions.Load();
    private ToolStripMenuItem? cpuMenu;
    private ToolStripMenuItem? gpuMenu;
    private bool refreshPending;

    public TemperatureWidget(Computer? computer, int parentPid, bool onTaskbar = false)
    {
        this.computer = computer;
        this.parentPid = parentPid;
        this.onTaskbar = onTaskbar;
        Text = "Open-Shell CPU and GPU Temperatures";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(27, 25, 28);
        Size = new Size(207, 34);
        Cursor = Cursors.Arrow;

        cpuMenu = new ToolStripMenuItem("Show CPU temperature")
        {
            Checked = options.ShowCpu, CheckOnClick = true
        };
        cpuMenu.CheckedChanged += (_, _) =>
        {
            MonitorOptions.Save("TempShowCpu", cpuMenu.Checked ? 1 : 0);
            LoadOptions();
        };
        gpuMenu = new ToolStripMenuItem("Show GPU temperature")
        {
            Checked = options.ShowGpu, CheckOnClick = true
        };
        gpuMenu.CheckedChanged += (_, _) =>
        {
            MonitorOptions.Save("TempShowGpu", gpuMenu.Checked ? 1 : 0);
            LoadOptions();
        };
        menu.Items.Add(cpuMenu);
        menu.Items.Add(gpuMenu);

        var interval = new ToolStripMenuItem("Update interval");
        foreach (int seconds in new[] { 1, 2, 5, 10 })
        {
            int selected = seconds;
            interval.DropDownItems.Add($"{seconds} seconds", null, (_, _) =>
            {
                MonitorOptions.Save("TempRefreshSeconds", selected);
                LoadOptions();
            });
        }
        menu.Items.Add(interval);

        var threshold = new ToolStripMenuItem("Warning temperature");
        foreach (int degrees in new[] { 75, 85, 95 })
        {
            int selected = degrees;
            threshold.DropDownItems.Add($"{degrees}°C", null, (_, _) =>
            {
                MonitorOptions.Save("TempWarningThreshold", selected);
                LoadOptions();
            });
        }
        menu.Items.Add(threshold);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open-Shell Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Exit temperature monitor", null, (_, _) => Close());
        ContextMenuStrip = menu;

        refreshTimer.Tick += async (_, _) => await RefreshAsync();
        positioningTimer.Tick += (_, _) =>
        {
            if (onTaskbar) Reposition();
        };
        Shown += async (_, _) =>
        {
            Reposition();
            await RefreshAsync();
            refreshTimer.Start();
            if (onTaskbar) positioningTimer.Start();
        };
        SystemEvents.DisplaySettingsChanged += DisplayChanged;
    }

    private void DisplayChanged(object? sender, EventArgs e)
    {
        if (!IsDisposed && IsHandleCreated) BeginInvoke(Reposition);
    }

    private void LoadOptions()
    {
        options = MonitorOptions.Load();
        refreshTimer.Interval = options.RefreshSeconds * 1000;
        if (cpuMenu != null && cpuMenu.Checked != options.ShowCpu)
            cpuMenu.Checked = options.ShowCpu;
        if (gpuMenu != null && gpuMenu.Checked != options.ShowGpu)
            gpuMenu.Checked = options.ShowGpu;
        Visible = options.Enabled && taskbarPositionAvailable;
        Invalidate();
        UpdateTooltip();
    }

    // These HWND queries only measure the desktop; the sensor process never
    // subclasses Explorer or attempts to modify the Windows 11 XAML taskbar.
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? title);

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    // Do not activate or steal keyboard focus when the readout is updated.
    protected override bool ShowWithoutActivation => onTaskbar;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            if (onTaskbar)
                parameters.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return parameters;
        }
    }

    private void Reposition()
    {
        if (!onTaskbar)
        {
            var work = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromHandle(Handle).WorkingArea;
            Location = new Point(work.Right - Width - 12, work.Bottom - Height - 5);
            return;
        }

        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !GetWindowRect(taskbar, out NativeRect bar))
        {
            taskbarPositionAvailable = false;
            Visible = false;
            return;
        }

        int barWidth = bar.Right - bar.Left;
        int barHeight = bar.Bottom - bar.Top;
        Rectangle screen = Screen.FromHandle(taskbar).Bounds;

        // The taskbar must be horizontal, large enough, and actually on-screen.
        // Auto-hidden taskbars may move a few pixels outside the monitor.
        if (barWidth < 850 || barHeight < Height || bar.Top < screen.Top ||
            bar.Bottom > screen.Bottom || bar.Right > screen.Right)
        {
            taskbarPositionAvailable = false;
            Visible = false;
            return;
        }

        int gap = Math.Max(8, DeviceDpi / 12);
        IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        int x;
        if (tray != IntPtr.Zero && GetWindowRect(tray, out NativeRect trayRect) &&
            trayRect.Left > bar.Left && trayRect.Left < bar.Right)
            x = trayRect.Left - Width - gap;
        else
            // Windows 11 may not expose TrayNotifyWnd. Leave the rightmost
            // section free for its clock, notifications, and tray icons.
            x = bar.Right - Math.Max(250, DeviceDpi * 250 / 96) - Width;

        int minX = bar.Left + Math.Max(125, barWidth / 7);
        if (x < minX)
        {
            taskbarPositionAvailable = false;
            Visible = false;
            return;
        }

        int y = bar.Top + (barHeight - Height) / 2;
        if (Location.X != x || Location.Y != y)
            Location = new Point(x, y);

        taskbarPositionAvailable = true;
        if (options.Enabled && !Visible)
            Show();
    }

    private async Task RefreshAsync()
    {
        if (refreshPending || stopped.IsCancellationRequested) return;
        refreshPending = true;
        try
        {
            LoadOptions();
            if (parentPid > 0 && !ParentAlive(parentPid))
            {
                Close();
                return;
            }
            if (!options.Enabled || computer == null)
            {
                snapshot = SensorSnapshot.Unavailable;
            }
            else
            {
                // Sensor refresh can block on the driver. Keep it off the UI thread.
                if (!await sensorGate.WaitAsync(0)) return;
                try
                {
                    snapshot = await Task.Run(() =>
                    {
                        try { return SensorReader.Read(computer); }
                        catch { return SensorSnapshot.Unavailable; }
                    }, stopped.Token);
                }
                finally { sensorGate.Release(); }
            }

            if (!IsDisposed && !stopped.IsCancellationRequested)
            {
                UpdateTooltip();
                Invalidate();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { snapshot = SensorSnapshot.Unavailable; }
        finally { refreshPending = false; }
    }

    private static bool ParentAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch { return false; }
    }

    private void OpenSettings()
    {
        try
        {
            string startMenu = Path.Combine(AppContext.BaseDirectory, "StartMenu.exe");
            if (File.Exists(startMenu))
                Process.Start(new ProcessStartInfo(startMenu, "-settings") { UseShellExecute = true });
        }
        catch { /* Settings may be unavailable in a standalone test build. */ }
    }

    private void UpdateTooltip()
    {
        if (!options.ShowTooltip)
        {
            tooltip.SetToolTip(this, "");
            return;
        }
        tooltip.SetToolTip(this,
            $"{snapshot.CpuName}: {Display(snapshot.Cpu)}\n{snapshot.GpuName}: {Display(snapshot.Gpu)}");
    }

    private static string Display(float? value) => value.HasValue
        ? $"{Math.Round(value.Value):0}°C" : "N/A";

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var background = new SolidBrush(Color.FromArgb(27, 25, 28));
        using var border = new Pen(Color.FromArgb(82, 36, 40));
        using (var shape = new GraphicsPath())
        {
            int radius = 8;
            shape.AddArc(rect.Left, rect.Top, radius, radius, 180, 90);
            shape.AddArc(rect.Right - radius, rect.Top, radius, radius, 270, 90);
            shape.AddArc(rect.Right - radius, rect.Bottom - radius, radius, radius, 0, 90);
            shape.AddArc(rect.Left, rect.Bottom - radius, radius, radius, 90, 90);
            shape.CloseFigure();
            e.Graphics.FillPath(background, shape);
            e.Graphics.DrawPath(border, shape);
        }

        var parts = new List<(string text, bool warning)>();
        if (options.ShowCpu)
            parts.Add(($"CPU {Display(snapshot.Cpu)}", snapshot.Cpu >= options.WarningThreshold));
        if (options.ShowGpu)
            parts.Add(($"GPU {Display(snapshot.Gpu)}", snapshot.Gpu >= options.WarningThreshold));
        if (parts.Count == 0) parts.Add(("Temperatures hidden", false));

        int gap = 10;
        int totalWidth = parts.Sum(p => TextRenderer.MeasureText(p.text, labelFont,
            Size.Empty, TextFormatFlags.NoPadding).Width) + (parts.Count - 1) * gap;
        int x = Math.Max(6, (Width - totalWidth) / 2);
        foreach (var (text, warning) in parts)
        {
            Color color = warning ? options.WarningColor : options.TextColor;
            int textWidth = TextRenderer.MeasureText(text, labelFont, Size.Empty,
                TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(e.Graphics, text, labelFont,
                new Rectangle(x, 0, textWidth + 1, Height), color,
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            x += textWidth + gap;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        stopped.Cancel();
        refreshTimer.Stop();
        refreshTimer.Dispose();
        positioningTimer.Stop();
        positioningTimer.Dispose();
        SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        tooltip.Dispose();
        menu.Dispose();
        labelFont.Dispose();
        base.OnFormClosed(e);
    }
}
