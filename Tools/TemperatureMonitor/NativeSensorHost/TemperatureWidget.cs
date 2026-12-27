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
    private Computer? computer;
    private long nextSensorRetryTick;
    private string lastPositionState = "";
    private long lastStackingLogTime;
    private readonly int parentPid;
    private readonly bool onTaskbar;
    private bool taskbarPositionAvailable = true;
    private readonly System.Windows.Forms.Timer positioningTimer = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2000 };
    private readonly ContextMenuStrip menu = new();
    private readonly ToolTip tooltip = new() { AutoPopDelay = 12000, InitialDelay = 550, ReshowDelay = 100 };
    private readonly Font labelFont = new("Segoe UI", 8.0f, FontStyle.Bold, GraphicsUnit.Point);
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
        Text = "LegionShell CPU and GPU Temperatures";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(27, 25, 28);
        Size = new Size(174, 26); // Compact enough for a normal Windows 11 taskbar.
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
        menu.Items.Add("LegionShell Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Exit temperature monitor", null, (_, _) => Close());
        ContextMenuStrip = menu;

        refreshTimer.Tick += async (_, _) => await RefreshAsync();
        positioningTimer.Tick += (_, _) =>
        {
            if (onTaskbar) Reposition();
        };
        Shown += async (_, _) =>
        {
            TemperatureDiagnostics.Log($"Display initialised; taskbar={onTaskbar}, enabled={options.Enabled}");
            Reposition();
            refreshTimer.Start();
            if (onTaskbar) positioningTimer.Start();
            // Refresh is asynchronous; the positioning timer must already be
            // active even if a hardware driver is unresponsive.
            await RefreshAsync();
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
        // Avoid occupying a two-sensor-width slot when only one is shown.
        int desiredWidth = options.ShowCpu && options.ShowGpu ? 174 : 98;
        if (Width != desiredWidth || Height != 26)
            Size = new Size(desiredWidth, 26);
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

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
        int x, int y, int width, int height, uint flags);

    private const uint GwHwndPrevious = 3;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private static readonly IntPtr HwndTopmost = new(-1);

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
            NotePosition("Taskbar unavailable (Shell_TrayWnd not found)");
            taskbarPositionAvailable = false;
            Visible = false;
            return;
        }

        int barWidth = bar.Right - bar.Left;
        int barHeight = bar.Bottom - bar.Top;
        Rectangle screen = Screen.FromHandle(taskbar).Bounds;

        // Modern Windows 11 can return a short or DPI-virtualised taskbar.
        // Don't require an 850px width or hide just because its bounds
        // extend a little past the physical monitor.
        if (barWidth < Width + 24 || barHeight < 24 || barWidth < barHeight * 3)
        {
            NotePosition($"Taskbar too small or vertical: {barWidth}x{barHeight}");
            taskbarPositionAvailable = false;
            Visible = false;
            return;
        }

        // Hide during auto-hide, rather than placing the readout above
        // the taskbar when it is retracted to the screen edge.
        if (bar.Top >= screen.Bottom - 8 || bar.Bottom <= screen.Top + 8)
        {
            NotePosition("Taskbar retracted (auto-hide)");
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
            x = bar.Right - Math.Max(240, DeviceDpi * 240 / 96) - Width;

        // Never move beyond the taskbar bounds. XAML does not reserve a
        // slot for third-party labels, so visual verification is required.
        x = Math.Clamp(x, bar.Left + 8, bar.Right - Width - 8);
        int y = bar.Top + (barHeight - Height) / 2;
        y = Math.Clamp(y, screen.Top, Math.Max(screen.Top, screen.Bottom - Height));

        if (Location.X != x || Location.Y != y)
            Location = new Point(x, y);

        taskbarPositionAvailable = true;
        NotePosition($"Positioned at ({x},{y}) in {barWidth}x{barHeight} taskbar, tray anchor {(tray == IntPtr.Zero ? "absent" : "found")}");
        if (options.Enabled && !Visible)
            Show();

        // Windows' own taskbar can move above third-party topmost windows when
        // clicked. Keep our readout visible without taking keyboard focus.
        // Only reorder if Shell_TrayWnd is actually higher in the z-order.
        if (options.Enabled && Visible)
            EnsureAboveTaskbar(taskbar);
    }

    private void EnsureAboveTaskbar(IntPtr taskbar)
    {
        if (!IsHandleCreated || !Visible) return;

        // Inspect the top-level z-order above our window. Do not continually
        // raise the overlay on every positioning timer tick.
        IntPtr higher = GetWindow(Handle, GwHwndPrevious);
        for (int inspected = 0; higher != IntPtr.Zero && inspected < 512; inspected++)
        {
            if (higher == taskbar)
            {
                if (SetWindowPos(Handle, HwndTopmost, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder))
                {
                    // Keep diagnostics useful without writing on every click.
                    long now = Environment.TickCount64;
                    if (now - lastStackingLogTime > 10000)
                    {
                        TemperatureDiagnostics.Log("Restored temperature display above Windows taskbar");
                        lastStackingLogTime = now;
                    }
                }
                return;
            }
            higher = GetWindow(higher, GwHwndPrevious);
        }
    }

    private void NotePosition(string state)
    {
        if (state == lastPositionState) return;
        lastPositionState = state;
        TemperatureDiagnostics.Log(state);
    }

    private SensorSnapshot ReadSensors(bool enabled)
    {
        // Only called from the background worker. Disable closes hardware
        // rather than leaving LibreHardwareMonitor active in the background.
        if (stopped.IsCancellationRequested) return SensorSnapshot.Unavailable;
        if (!enabled)
        {
            if (computer != null)
            {
                try { computer.Close(); } catch { }
                computer = null;
            }
            nextSensorRetryTick = 0;
            return SensorSnapshot.Unavailable;
        }
        if (computer == null)
        {
            if (Environment.TickCount64 < nextSensorRetryTick)
                return SensorSnapshot.Unavailable;
            var newComputer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
            try
            {
                HawkSensorBackend.Open(newComputer);
                computer = newComputer;
                TemperatureDiagnostics.Log("HAWK sensor backend opened");
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("Sensor backend failed: " + error.GetType().Name);
                try { newComputer.Close(); } catch { }
                nextSensorRetryTick = Environment.TickCount64 + 30000;
                return SensorSnapshot.Unavailable;
            }
        }

        try { return SensorReader.Read(computer); }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Sensor read failed: " + error.GetType().Name);
            try { computer.Close(); } catch { }
            computer = null;
            nextSensorRetryTick = Environment.TickCount64 + 30000;
            return SensorSnapshot.Unavailable;
        }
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
            // Never block the UI on driver initialisation, sensor reads or
            // closing sensors when monitoring is disabled.
            bool sample = options.Enabled && (options.ShowCpu || options.ShowGpu);
            if (!await sensorGate.WaitAsync(0)) return;
            try
            {
                snapshot = await Task.Run(() => ReadSensors(sample), stopped.Token);
            }
            finally { sensorGate.Release(); }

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
            int radius = 6;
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

        int gap = 6;
        int totalWidth = parts.Sum(p => TextRenderer.MeasureText(p.text, labelFont,
            Size.Empty, TextFormatFlags.NoPadding).Width) + (parts.Count - 1) * gap;
        int x = Math.Max(3, (Width - totalWidth) / 2);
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
        TemperatureDiagnostics.Log("Display closed");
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


internal static class TemperatureDiagnostics
{
    private static readonly object Sync = new();
    private static readonly string LogFile = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OpenShell", "TemperatureMonitor.log");

    internal static void Log(string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogFile)!);
                File.AppendAllText(LogFile,
                    $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {message}{Environment.NewLine}");
            }
        }
        catch { /* Diagnostics must not prevent the monitor from running. */ }
    }
}
