using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Security.Principal;
using System.ComponentModel;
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
    private readonly ToolStripMenuItem elevateReaderItem;
    private readonly System.Windows.Forms.Timer displayTimer = new() { Interval = 1000 };
    private readonly CancellationTokenSource stop = new();
    private readonly AutoResetEvent settingsChanged = new(false);
    private readonly Thread sensorThread;
    private SensorSnapshot latest = SensorSnapshot.Unavailable;
    private MonitorOptions settings = MonitorOptions.Load();
    private Icon? ownedCpuIcon, ownedGpuIcon;
    private string cpuState = "", gpuState = "";
    private bool exiting;
    private bool driverSetupRunning;
    private bool driverPromptOpen;
    private bool autoPromptAttempted;
    private int missingCpuReadings;
    private int resetBackendRequested;
    private bool elevationOfferAttempted;
    private bool elevationPromptOpen;
    private readonly bool isElevated =
        new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);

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
        elevateReaderItem = new ToolStripMenuItem("Run temperature monitor as administrator...");
        enabledItem.Click += (_, _) => SaveSetting("EnableTemperatureMonitor", !settings.Enabled);
        cpuItem.Click += (_, _) => SaveSetting("TempShowCpu", !settings.ShowCpu);
        gpuItem.Click += (_, _) => SaveSetting("TempShowGpu", !settings.ShowGpu);
        pawnIoItem.Click += async (_, _) => await OfferPawnIoSetupAsync();
        elevateReaderItem.Click += (_, _) => OfferElevatedSensorAccess(automatic: false);
        menu.Items.AddRange(new ToolStripItem[] { enabledItem, cpuItem, gpuItem,
            new ToolStripSeparator(), pawnIoItem, elevateReaderItem,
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

        // The icon state is set before hardware polling begins. Even if
        // hardware access fails, enabled icons must remain visible with "--".
        TemperatureDiagnostics.Log(
            $"Tray starting with Enabled={settings.Enabled}, ShowCpu={settings.ShowCpu}, ShowGpu={settings.ShowGpu}, parent={parentPid}");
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
            // Only offer setup after three *successful hardware polls* with
            // genuinely missing CPU temperatures. Never prompt at launch,
            // never prompt for a failed hardware backend, and never restart
            // GPU sensing just because CPU is missing.
            if (settings.Enabled && settings.ShowCpu &&
                Volatile.Read(ref missingCpuReadings) >= 3)
            {
                if (!autoPromptAttempted && !driverPromptOpen &&
                    !settings.PawnIoAutoOfferDismissed &&
                    !PawnIoDriverSetup.IsCompatibleInstalled())
                {
                    autoPromptAttempted = true;
                    TemperatureDiagnostics.Log("CPU remained N/A; offering optional PawnIO setup.");
                    _ = OfferPawnIoSetupAsync(automatic: true);
                }
                else if (!elevationOfferAttempted && !elevationPromptOpen &&
                    !isElevated && !settings.ElevationAutoOfferDismissed &&
                    PawnIoDriverSetup.IsCompatibleInstalled())
                {
                    elevationOfferAttempted = true;
                    TemperatureDiagnostics.Log("CPU N/A with PawnIO present: offering isolated sensor elevation.");
                    OfferElevatedSensorAccess(automatic: true);
                }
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

    private async Task OfferPawnIoSetupAsync(bool automatic = false)
    {
        if (exiting || driverSetupRunning || driverPromptOpen)
            return;

        // Protect against overlapping dialogs, including WinForms reentrancy
        // while a message box is displayed. The GPU polling thread continues.
        driverPromptOpen = true;
        pawnIoItem.Enabled = false;
        try
        {
            if (PawnIoDriverSetup.IsCompatibleInstalled())
            {
                if (!automatic)
                    MessageBox.Show(
                        "PawnIO is already installed. If CPU is still N/A, Windows may " +
                        "be restricting low-level sensor access. GPU monitoring is unaffected.",
                        "Open-Shell CPU sensor access",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!PawnIoDriverSetup.VerifyPackagedInstaller(out string verificationError))
            {
                TemperatureDiagnostics.Log("PawnIO setup unavailable: " + verificationError);
                if (!automatic)
                    MessageBox.Show(verificationError, "Open-Shell CPU sensor access",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            const string explanation =
                "Open-Shell cannot read the CPU temperature sensors.\n\n" +
                "Would you like to install the official PawnIO 2.2.0 Windows " +
                "hardware-access driver bundled with Open-Shell?\n\n" +
                "This installs a system-wide driver, not another temperature " +
                "monitoring application. Windows will ask for administrator " +
                "permission. You can decline and GPU monitoring will continue.";

            var answer = MessageBox.Show(explanation, "Open-Shell CPU sensor access",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (automatic)
            {
                // A declined or failed attempt must not nag at every login.
                // The tray command remains available for deliberate retries.
                MonitorOptions.Save("TempPawnIoAutoOfferDismissed", 1);
                TemperatureDiagnostics.Log("Automatic PawnIO offer answered: " + answer);
            }

            if (answer != DialogResult.Yes || exiting)
                return;

            driverSetupRunning = true;
            DriverInstallResult result = await PawnIoDriverSetup.InstallWithConsentAsync();
            TemperatureDiagnostics.Log("PawnIO setup result: " + result.Message);
            if (!exiting)
                MessageBox.Show(result.Message +
                    (result.Success && !result.RebootRequired
                        ? "\n\nIf CPU remains N/A, further sensor permissions may be needed."
                        : ""),
                    "Open-Shell CPU sensor access", MessageBoxButtons.OK,
                    result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (result.Success && !result.RebootRequired && !exiting)
            {
                // One deliberate reset after successful driver installation.
                // Never reset the backend for ordinary missing CPU samples.
                Interlocked.Exchange(ref resetBackendRequested, 1);
                settingsChanged.Set();
            }
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("PawnIO setup UI failed: " + error);
            if (!exiting)
                MessageBox.Show("CPU sensor setup could not complete. " +
                    "The GPU monitor is unaffected.",
                    "Open-Shell CPU sensor access",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            driverSetupRunning = false;
            driverPromptOpen = false;
            if (!exiting)
                pawnIoItem.Enabled = true;
        }
    }

    private void OfferElevatedSensorAccess(bool automatic)
    {
        // Only elevate the standalone sensor helper, never StartMenu.exe or
        // Explorer. Windows UAC handles the explicit privilege grant.
        if (exiting || isElevated || elevationPromptOpen)
            return;

        elevationPromptOpen = true;
        elevateReaderItem.Enabled = false;
        try
        {
            var choice = MessageBox.Show(
                "The PawnIO driver is installed, but the CPU temperature is not " +
                "available to the normal Open-Shell sensor process.\n\n" +
                "Run only the temperature monitor as administrator? Windows " +
                "will request UAC approval. Open-Shell and Explorer remain " +
                "non-administrator processes.\n\n" +
                "You will need to approve this again after signing in. " +
                "Choosing No keeps GPU monitoring running.",
                "Open-Shell CPU temperature permissions",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (automatic)
            {
                // Never nag on subsequent sign-ins. The manual tray command
                // remains available if the user changes their mind.
                MonitorOptions.Save("TempElevationAutoOfferDismissed", 1);
            }

            if (choice != DialogResult.Yes || exiting)
                return;

            string helperPath = Environment.ProcessPath ??
                Path.Combine(AppContext.BaseDirectory, "NativeSensorHost.exe");
            if (!File.Exists(helperPath))
                throw new FileNotFoundException("Temperature sensor helper was not found.", helperPath);

            // The existing single-instance mutex intentionally forces the
            // elevated helper to wait until this normal helper has exited.
            // Do not close the current icons until Windows has approved UAC
            // and a replacement process has actually been created.
            using Process? replacement = Process.Start(new ProcessStartInfo
            {
                FileName = helperPath,
                Arguments = "--tray --parent " + parentPid,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (replacement == null)
                throw new InvalidOperationException("Windows did not start the elevated monitor.");

            TemperatureDiagnostics.Log(
                "Elevated sensor helper launched; handing over tray monitoring.");
            ExitThread();
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223)
        {
            TemperatureDiagnostics.Log("Elevation was cancelled; normal GPU monitoring continues.");
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Elevated sensor startup failed: " + error);
            if (!exiting)
                MessageBox.Show(
                    "Could not start the temperature monitor as administrator. " +
                    "Normal monitoring will continue.\n\n" + error.Message,
                    "Open-Shell CPU temperature permissions",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            elevationPromptOpen = false;
            if (!exiting)
                elevateReaderItem.Enabled = true;
        }
    }

    private void ReadSensors()
    {
        Computer? computer = null;
        int activeMask = 0;
        long retryAfter = 0;
        long nextCpuDiagnostic = 0;
        long nextGpuDiagnostic = 0;
        int cpuNoReadingCount = 0;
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
                                cpuNoReadingCount = Math.Min(cpuNoReadingCount + 1, 3);
                            else
                                cpuNoReadingCount = 0;
                            Volatile.Write(ref missingCpuReadings, cpuNoReadingCount);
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
                    cpuNoReadingCount = 0;
                    Volatile.Write(ref missingCpuReadings, 0);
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
        elevateReaderItem.Visible = !isElevated;
        elevateReaderItem.Enabled = !elevationPromptOpen;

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
