using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

// Actual Windows notification-area icons; no overlay, and no CLR in Explorer.
internal sealed class TemperatureTray : ApplicationContext
{
    private readonly int parentPid;
    private readonly NotifyIcon cpuIcon;
    private readonly NotifyIcon gpuIcon;
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem enabledItem;
    private readonly ToolStripMenuItem cpuItem;
    private readonly ToolStripMenuItem gpuItem;
    private readonly ToolStripMenuItem pawnIoItem;
    private readonly System.Windows.Forms.Timer displayTimer = new() { Interval = 1000 };
    private readonly CancellationTokenSource stop = new();
    private readonly AutoResetEvent settingsChanged = new(false);
    private readonly Thread sensorThread;
    private SensorSnapshot latest = SensorSnapshot.Unavailable;
    private MonitorOptions settings = MonitorOptions.Load();
    private Icon? ownedCpuIcon, ownedGpuIcon;
    private string cpuState = "", gpuState = "";
    private bool exiting;
    private bool driverPromptOffered;
    private bool driverSetupRunning;
    private int cpuUnavailableSamples;
    private int resetBackendRequested;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    internal TemperatureTray(int parentPid)
    {
        this.parentPid = parentPid;
        enabledItem = new ToolStripMenuItem("Enable temperature monitor");
        cpuItem = new ToolStripMenuItem("Show CPU temperature");
        gpuItem = new ToolStripMenuItem("Show GPU temperature");
        pawnIoItem = new ToolStripMenuItem("Set up CPU sensor access (PawnIO)...");
        enabledItem.Click += (_, _) => SaveSetting("EnableTemperatureMonitor", !settings.Enabled);
        cpuItem.Click += (_, _) => SaveSetting("TempShowCpu", !settings.ShowCpu);
        gpuItem.Click += (_, _) => SaveSetting("TempShowGpu", !settings.ShowGpu);
        pawnIoItem.Click += async (_, _) => await OfferPawnIoSetupAsync(manual: true);
        menu.Items.AddRange(new ToolStripItem[] { enabledItem, cpuItem, gpuItem,
            new ToolStripSeparator(), pawnIoItem,
            new ToolStripSeparator(), new ToolStripMenuItem("Open Open-Shell Settings",
                null, (_, _) => OpenSettings()) });

        cpuIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Open-Shell CPU temperature",
            ContextMenuStrip = menu
        };
        gpuIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Open-Shell GPU temperature",
            ContextMenuStrip = menu
        };
        cpuIcon.DoubleClick += (_, _) => OpenSettings();
        gpuIcon.DoubleClick += (_, _) => OpenSettings();

        UpdateDisplay();
        sensorThread = new Thread(ReadSensors)
        {
            Name = "Open-Shell temperature sensor worker",
            IsBackground = true
        };
        sensorThread.Start();
        displayTimer.Tick += (_, _) =>
        {
            if (parentPid > 0 && !ParentAlive(parentPid))
            {
                ExitThread();
                return;
            }
            UpdateDisplay();
            // Offer once on actual missing CPU readings. No separate app is
            // installed or launched and declining suppresses future popups.
            if (!driverPromptOffered && !driverSetupRunning &&
                settings.Enabled && settings.ShowCpu &&
                !settings.PawnIoPromptDismissed &&
                Volatile.Read(ref cpuUnavailableSamples) >= 3 &&
                !PawnIoDriverSetup.IsCompatibleInstalled())
            {
                driverPromptOffered = true;
                _ = OfferPawnIoSetupAsync(manual: false);
            }
        };
        displayTimer.Start();
        TemperatureDiagnostics.Log("Notification-area temperature icons initialised");
    }

    private static bool ParentAlive(int pid)
    {
        try
        {
            using var parent = Process.GetProcessById(pid);
            return !parent.HasExited;
        }
        catch { return false; }
    }

    private static void OpenSettings()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "StartMenu.exe");
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo(path, "-settings")
                    { UseShellExecute = true });
        }
        catch { /* Open-Shell may be restarting or uninstalling. */ }
    }

    private void SaveSetting(string name, bool value)
    {
        MonitorOptions.Save(name, value ? 1 : 0);
        settingsChanged.Set();
        UpdateDisplay();
    }

    private async Task OfferPawnIoSetupAsync(bool manual)
    {
        if (exiting || driverSetupRunning)
            return;
        driverPromptOffered = true;

        if (PawnIoDriverSetup.IsCompatibleInstalled())
        {
            if (manual)
                MessageBox.Show(
                    "PawnIO is already installed. If CPU temperature is still N/A, " +
                    "Windows may be restricting low-level sensor access. " +
                    "The GPU monitor will continue working.",
                    "Open-Shell CPU sensor access",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!PawnIoDriverSetup.VerifyPackagedInstaller(out string verificationError))
        {
            TemperatureDiagnostics.Log("PawnIO setup unavailable: " + verificationError);
            if (manual)
                MessageBox.Show(verificationError, "Open-Shell CPU sensor access",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string explanation =
            "Open-Shell detects your CPU, but it cannot read its temperature sensors.\n\n" +
            "Install the official PawnIO 2.2.0 Windows hardware-access driver? " +
            "The driver is bundled in your Open-Shell installation, so no " +
            "additional monitoring application is needed.\n\n" +
            "This installs a system-wide driver. Windows will request administrator " +
            "approval. Choosing No keeps the existing GPU monitoring unchanged.";

        var answer = MessageBox.Show(explanation, "Open-Shell CPU sensor access",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            if (!manual)
                MonitorOptions.Save("TempPawnIoPromptDismissed", 1);
            return;
        }

        MonitorOptions.Save("TempPawnIoPromptDismissed", 0);
        driverSetupRunning = true;
        pawnIoItem.Enabled = false;
        try
        {
            DriverInstallResult result = await PawnIoDriverSetup.InstallWithConsentAsync();
            TemperatureDiagnostics.Log("PawnIO setup result: " + result.Message);
            if (!exiting)
                MessageBox.Show(result.Message +
                    (result.Success && !result.RebootRequired
                        ? "\n\nIf CPU still shows N/A, the sensor may need administrator access."
                        : ""),
                    "Open-Shell CPU sensor access", MessageBoxButtons.OK,
                    result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (result.Success && !result.RebootRequired && !exiting)
            {
                // Only a deliberate driver installation can reopen the
                // complete hardware backend, never ordinary CPU N/A samples.
                Interlocked.Exchange(ref resetBackendRequested, 1);
                settingsChanged.Set();
            }
        }
        finally
        {
            driverSetupRunning = false;
            if (!exiting)
                pawnIoItem.Enabled = true;
        }
    }

    private void ReadSensors()
    {
        Computer? computer = null;
        int activeMask = 0;
        long retryAfter = 0;
        long nextCpuDiagnostic = 0;
        long nextGpuDiagnostic = 0;
        int missingCpuSamples = 0;
        WaitHandle[] waits = { stop.Token.WaitHandle, settingsChanged };
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var options = MonitorOptions.Load();
                if (Interlocked.Exchange(ref resetBackendRequested, 0) != 0)
                {
                    if (computer != null)
                        try { computer.Close(); } catch { }
                    computer = null;
                    activeMask = 0;
                    retryAfter = 0;
                }
                int requestedMask = options.Enabled
                    ? (options.ShowCpu ? 1 : 0) | (options.ShowGpu ? 2 : 0)
                    : 0;
                if (computer != null && requestedMask != activeMask)
                {
                    try { computer.Close(); } catch { }
                    computer = null;
                    activeMask = 0;
                }

                SensorSnapshot next = SensorSnapshot.Unavailable;
                if (requestedMask != 0)
                {
                    if (computer == null && Environment.TickCount64 >= retryAfter)
                    {
                        var candidate = new Computer
                        {
                            IsCpuEnabled = (requestedMask & 1) != 0,
                            IsGpuEnabled = (requestedMask & 2) != 0
                        };
                        try
                        {
                            candidate.Open();
                            computer = candidate;
                            activeMask = requestedMask;
                            retryAfter = 0;
                            TemperatureDiagnostics.Log("LibreHardwareMonitor sensor backend opened");
                        }
                        catch (Exception error)
                        {
                            TemperatureDiagnostics.Log("Sensor access unavailable: " + error.GetType().Name);
                            try { candidate.Close(); } catch { }
                            retryAfter = Environment.TickCount64 + 30000;
                        }
                    }

                    if (computer != null)
                    {
                        try
                        {
                            next = SensorReader.Read(computer);
                            if (options.ShowCpu && !next.Cpu.HasValue)
                                missingCpuSamples = Math.Min(missingCpuSamples + 1, 10);
                            else
                                missingCpuSamples = 0;
                            Volatile.Write(ref cpuUnavailableSamples, missingCpuSamples);
                            // Missing CPU sensors must never tear down a GPU
                            // that is successfully reporting temperatures.
                            // Continue polling until Windows grants sensor access.
                            if (options.ShowCpu && !next.Cpu.HasValue &&
                                Environment.TickCount64 >= nextCpuDiagnostic)
                            {
                                TemperatureDiagnostics.Log(
                                    "CPU N/A: " + SensorReader.DescribeMissingCpu(computer));
                                nextCpuDiagnostic = Environment.TickCount64 + 60000;
                            }
                            if (options.ShowGpu && !next.Gpu.HasValue &&
                                Environment.TickCount64 >= nextGpuDiagnostic)
                            {
                                TemperatureDiagnostics.Log(
                                    "GPU N/A: " + SensorReader.DescribeMissingGpu(computer));
                                nextGpuDiagnostic = Environment.TickCount64 + 60000;
                            }
                        }
                        catch (Exception error)
                        {
                            TemperatureDiagnostics.Log("Sensor read failed: " + error.GetType().Name);
                            try { computer.Close(); } catch { }
                            computer = null;
                            activeMask = 0;
                            retryAfter = Environment.TickCount64 + 30000;
                        }
                    }
                }
                else
                {
                    retryAfter = 0;
                    missingCpuSamples = 0;
                    Volatile.Write(ref cpuUnavailableSamples, 0);
                }

                Volatile.Write(ref latest, next);
                int delay = Math.Clamp(options.RefreshSeconds, 1, 30) * 1000;
                if (WaitHandle.WaitAny(waits, delay) == 0)
                    break;
            }
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Sensor worker stopped: " + error);
        }
        finally
        {
            if (computer != null)
                try { computer.Close(); } catch { }
        }
    }

    private void UpdateDisplay()
    {
        if (exiting) return;
        settings = MonitorOptions.Load();
        enabledItem.Checked = settings.Enabled;
        cpuItem.Checked = settings.ShowCpu;
        gpuItem.Checked = settings.ShowGpu;
        cpuItem.Enabled = settings.Enabled;
        gpuItem.Enabled = settings.Enabled;
        pawnIoItem.Enabled = !driverSetupRunning;

        var reading = Volatile.Read(ref latest);
        // Disable hides both icons completely. Settings and the Start-button
        // context menu remain the two ways to re-enable monitoring.
        UpdateIcon(cpuIcon, ref ownedCpuIcon, ref cpuState,
            "CPU", reading.Cpu, reading.CpuName, Color.FromArgb(37, 44, 54),
            settings.Enabled && settings.ShowCpu);
        UpdateIcon(gpuIcon, ref ownedGpuIcon, ref gpuState,
            "GPU", reading.Gpu, reading.GpuName, Color.FromArgb(55, 37, 44),
            settings.Enabled && settings.ShowGpu);
    }

    private void UpdateIcon(NotifyIcon icon, ref Icon? ownedIcon, ref string previous,
        string kind, float? value, string sensorName, Color background, bool visible)
    {
        if (!visible)
        {
            icon.Visible = false;
            return;
        }

        int degrees = value is float temperature && float.IsFinite(temperature) &&
            temperature >= 0 && temperature <= 150
                ? (int)Math.Round(temperature) : -1;
        string digits = degrees < 0 ? "--" : degrees.ToString();
        Color textColor = degrees >= settings.WarningThreshold
            ? settings.WarningColor : settings.TextColor;
        string state = digits + "/" + background.ToArgb() + "/" + textColor.ToArgb();
        if (state != previous)
        {
            Icon created = MakeIcon(digits, textColor, background);
            icon.Icon = created;
            var old = ownedIcon;
            ownedIcon = created;
            previous = state;
            old?.Dispose();
        }
        var description = degrees < 0 ? "N/A" : degrees + "°C";
        string tip = settings.ShowTooltip
            ? kind + ": " + description + " (" + sensorName + ")"
            : "Open-Shell " + kind + " temperature";
        icon.Text = tip.Length > 120 ? tip[..120] : tip;
        if (!icon.Visible)
            icon.Visible = true;
    }

    private static Icon MakeIcon(string digits, Color foreground, Color background)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var fill = new SolidBrush(background);
            using var ink = new SolidBrush(foreground);
            using var border = new Pen(Color.FromArgb(100, 125, 130), 1);
            using var font = new Font("Segoe UI", digits.Length > 2 ? 15 : 20,
                FontStyle.Bold, GraphicsUnit.Pixel);
            using var center = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            graphics.FillRectangle(fill, 0, 0, 32, 32);
            graphics.DrawRectangle(border, 0, 0, 31, 31);
            graphics.DrawString(digits, font, ink,
                new RectangleF(0, -1, 32, 32), center);
        }

        IntPtr nativeIcon = bitmap.GetHicon();
        try
        {
            using var reference = Icon.FromHandle(nativeIcon);
            return (Icon)reference.Clone();
        }
        finally { DestroyIcon(nativeIcon); }
    }

    protected override void ExitThreadCore()
    {
        if (!exiting)
        {
            exiting = true;
            stop.Cancel();
            settingsChanged.Set();
            displayTimer.Stop();
            displayTimer.Dispose();
            cpuIcon.Visible = false;
            gpuIcon.Visible = false;
            cpuIcon.Dispose();
            gpuIcon.Dispose();
            ownedCpuIcon?.Dispose();
            ownedGpuIcon?.Dispose();
            menu.Dispose();
            // The background worker owns the sensor driver. It is marked
            // background so it cannot hold up shutdown if the driver stalls.
        }
        base.ExitThreadCore();
    }
}
