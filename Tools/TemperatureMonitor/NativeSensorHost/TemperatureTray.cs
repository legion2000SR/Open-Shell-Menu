using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Security.Principal;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
using LibreHardwareMonitor.Hardware;

// Actual Windows notification-area icons; no overlay, and no CLR in Explorer.
internal sealed partial class TemperatureTray : ApplicationContext
{
    private readonly int parentPid;
    private readonly long profileOrigin = GetProfileOrigin();

    private static long GetProfileOrigin() => long.TryParse(
        Environment.GetEnvironmentVariable("LEGIONSHELL_STARTUP_TICKS"), out long ticks) ? ticks : 0;

    private void ProfileStartup(string stage)
    {
        if (profileOrigin <= 0 || profileOrigin >= Stopwatch.GetTimestamp()) return;
        double elapsed = Stopwatch.GetElapsedTime(profileOrigin).TotalMilliseconds;
        TemperatureDiagnostics.Log(FormattableString.Invariant(
            $"Startup {profileOrigin} {stage} {elapsed:F2} ms"));
    }
    private readonly bool verifyIconsOnly;
    // This lightweight, private per-session event lets the native Start
    // button request the viewer on the tray thread, even before the first
    // window exists.
    private const string SystemInfoShowEvent = @"Local\OpenShellL2KSystemInfoShowV2";
    // A running (possibly elevated) sensor helper must release its EXE
    // before MSI replaces it. Otherwise Windows Installer can temporarily
    // rename a live executable to a random .rbf rollback path, and Windows
    // Settings may remember that filename as the tray icon's app identity.
    private const string TrayShutdownEvent = @"Local\LegionShellTemperatureTrayStopV1";
    private EventWaitHandle? trayShutdownEvent;
    private RegisteredWaitHandle? trayShutdownWait;
    private EventWaitHandle? systemInfoShowEvent;
    private RegisteredWaitHandle? systemInfoShowWait;
    private TemperatureHistoryForm? historyWindow;
    private readonly List<(EventWaitHandle Signal, RegisteredWaitHandle Wait)> widgetRequests = new();

    private void RegisterWidgetHistory()
    {
        for (int i = 0; i < TemperatureHistory.Groups.Length; ++i)
        {
            int group = i;
            EventWaitHandle? signal = null;
            try
            {
                signal = CreateUserSignalEvent(@"Local\LegionShell.WidgetHistory.v1." + group);
                var wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, timedOut) =>
                {
                    if (timedOut || exiting) return;
                    try
                    {
                        systemInfoDispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!exiting) ShowTemperatureHistory(group);
                        }));
                    }
                    catch (InvalidOperationException) { /* dispatcher shutting down */ }
                }, null, Timeout.Infinite, false);
                widgetRequests.Add((signal, wait));
            }
            catch (Exception error)
            {
                signal?.Dispose();
                TemperatureDiagnostics.Log("Widget graph registration failed: " + error.Message);
            }
        }
    }
    private volatile bool historyPollingDemand;
    private readonly System.Windows.Forms.Timer historyActivation = new() { Interval = 400 };
    private readonly bool verifyMenuOnly;
    private readonly Control systemInfoDispatcher = new();
    // Windows 11's Other system tray icons list remembers the first
    // notification-area tooltip (InitialTooltip), separately for each icon.
    // Register each icon under a short, stable identity BEFORE attaching live
    // sensor readings, which change every second and are not suitable names.
    private const string CpuTrayName = "CPU Temp";
    private const string GpuTrayName = "GPU Temp";
    private readonly NotifyIcon cpuIcon;
    private readonly NotifyIcon gpuIcon;
    private string initialCpuTrayName = "", initialGpuTrayName = "";
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem enabledItem;
    private readonly ToolStripMenuItem cpuItem;
    private readonly ToolStripMenuItem gpuItem;
    private readonly ToolStripMenuItem adaptiveItem;
    private readonly ToolStripMenuItem pawnIoItem;
    private readonly ToolStripMenuItem elevateReaderItem;
    private readonly ToolStripMenuItem serviceItem = new();
    private bool configuringService;
    // Sensor/registry events drive live updates. This slower heartbeat is
    // retained for lost notifications, shell/DPI changes and fallback liveness.
    private readonly System.Windows.Forms.Timer displayTimer = new() { Interval = 5000 };
    private int displayQueued;
    private RegisteredWaitHandle? elevationHandoffWait;
    private Process? parentProcess;
    private readonly CancellationTokenSource stop = new();
    private readonly AutoResetEvent settingsChanged = new(false);
    private EventWaitHandle? elevationHandoff;
    private readonly Thread sensorThread;
    private SensorSnapshot latest = SensorSnapshot.Unavailable;
    private volatile MonitorOptions settings = MonitorOptions.Load();
    private Icon? ownedCpuIcon, ownedGpuIcon;
    private readonly record struct TrayIconState(int Degrees, int Argb, int PixelSize);
    private readonly record struct TrayTooltipState(int Degrees, bool ShowTooltip, string SensorName);
    private TrayIconState? cpuState, gpuState;
    private TrayTooltipState? cpuTooltip, gpuTooltip;
    private MonitorSettingsWatcher? optionsWatcher;
    private volatile bool exiting;
    internal bool InstallerShutdownReceived { get; private set; }
    private bool driverSetupRunning;
    private bool driverPromptOpen;
    private bool autoPromptAttempted;
    private int missingCpuReadings;
    private int resetBackendRequested;
    private bool elevationOfferAttempted;
    private bool elevationPromptOpen;
    private bool startupConfigurationInProgress;
    private readonly bool isElevated = IsProcessElevated();

    private static bool IsProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity)
                .IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception error)
        {
            // Restricted user tokens must not prevent the tray UI from
            // starting. Treat unknown privilege state as unprivileged.
            TemperatureDiagnostics.Log(
                "Could not determine sensor helper elevation: " + error.GetType().Name);
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string className, string windowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message,
        UIntPtr wParam, IntPtr lParam);

    // The sensor helper may run elevated for PawnIO while StartMenu/Explorer
    // must remain unelevated. An event created with the elevated token's
    // default security descriptor can reject OpenEvent(EVENT_MODIFY_STATE)
    // from the Start menu, so the first click launches a second, cold EXE.
    // Create a medium-integrity, SAME-USER event instead. Signalling it only
    // opens this read-only viewer; it grants no sensor/driver privileges.
    [StructLayout(LayoutKind.Sequential)]
    private struct EventSecurityAttributes
    {
        internal int Length;
        internal IntPtr SecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        internal bool InheritHandle;
    }

    [DllImport("advapi32.dll", EntryPoint =
        "ConvertStringSecurityDescriptorToSecurityDescriptorW",
        CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateSecurityDescriptor(
        string sddl, uint revision, out IntPtr descriptor, out uint size);

    [DllImport("kernel32.dll", EntryPoint = "CreateEventW",
        CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateEventWithSecurity(
        ref EventSecurityAttributes attributes,
        [MarshalAs(UnmanagedType.Bool)] bool manualReset,
        [MarshalAs(UnmanagedType.Bool)] bool initialState, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("kernel32.dll", EntryPoint = "OpenEventW",
        CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSignalEvent(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, string name);

    [DllImport("kernel32.dll", EntryPoint = "SetEvent", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SignalEvent(IntPtr handle);

    [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseSignalHandle(IntPtr handle);

    internal static bool TryShowExistingViewer()
    {
        IntPtr handle = OpenSignalEvent(0x0002, false, SystemInfoShowEvent);
        if (handle == IntPtr.Zero) return false;
        try { return SignalEvent(handle); }
        finally { CloseSignalHandle(handle); }
    }

    private static EventWaitHandle CreateUserSignalEvent(string eventName)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string sid = identity.User?.Value ??
                throw new InvalidOperationException("Current Windows user SID missing");
            // Explicit same-user DACL; medium MIC label (no writes from low
            // integrity) lets this user's normal Explorer signal an elevated
            // helper. Keep it session-local and not inheritable.
            string sddl = "D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;" +
                sid + ")S:(ML;;NW;;;ME)";
            if (!CreateSecurityDescriptor(sddl, 1, out IntPtr descriptor, out _))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var attributes = new EventSecurityAttributes
                {
                    Length = Marshal.SizeOf<EventSecurityAttributes>(),
                    SecurityDescriptor = descriptor,
                    InheritHandle = false
                };
                IntPtr native = CreateEventWithSecurity(
                    ref attributes, false, false, eventName);
                if (native == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                var safe = new SafeWaitHandle(native, ownsHandle: true);
                try
                {
                    // Attach the native secure event to the BCL wait type.
                    var result = new EventWaitHandle(false, EventResetMode.AutoReset);
                    result.SafeWaitHandle = safe;
                    TemperatureDiagnostics.Log(
                        "Same-user medium-integrity tray event created: " + eventName);
                    return result;
                }
                catch
                {
                    safe.Dispose();
                    throw;
                }
            }
            finally { LocalFree(descriptor); }
        }
        catch (Exception error)
        {
            // Keep temperature monitoring and the standalone viewer working
            // on locked-down systems where custom named-event ACLs are denied.
            TemperatureDiagnostics.Log(
                "Medium-integrity System Information event unavailable: " + error);
            return new EventWaitHandle(
                false, EventResetMode.AutoReset, eventName);
        }
    }

    internal TemperatureTray(int parentPid, bool verifyMenuOnly = false, bool verifyIconsOnly = false)
    {
        this.verifyMenuOnly = verifyMenuOnly;
        historyActivation.Tick += (_, _) => CompleteHistoryActivation();
        this.parentPid = parentPid;
        this.verifyIconsOnly = verifyIconsOnly;
        // Windows 11 may remember an old MSI-rollback (.rbf) copy of this
        // helper under a random executable name. Remove ONLY obsolete,
        // positively identified LegionShell rollback icon history; back up
        // matching keys before deletion and leave all live EXE/pin entries
        // and other apps untouched. Do this before registering new icons.
        if (!verifyMenuOnly && !verifyIconsOnly)
            LegacyTrayHistory.RemoveObsoleteEntries();
        if (!isElevated)
        {
            try
            {
                elevationHandoff = new EventWaitHandle(
                    false, EventResetMode.AutoReset,
                    ElevatedStartupTask.HandoffEventName);
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log(
                    "Could not create tray elevation handoff signal: " + error);
            }
        }
        enabledItem = new ToolStripMenuItem("Enable temperature monitor");
        cpuItem = new ToolStripMenuItem("Show CPU temperature");
        gpuItem = new ToolStripMenuItem("Show GPU temperature");
        adaptiveItem = new ToolStripMenuItem("Adaptive temperature polling");
        pawnIoItem = new ToolStripMenuItem("Set up CPU sensor access (PawnIO)...");
        elevateReaderItem = new ToolStripMenuItem("Run as Administrator");
        enabledItem.Click += (_, _) => SaveSetting("EnableTemperatureMonitor", !settings.Enabled);
        cpuItem.Click += (_, _) => SaveSetting("TempShowCpu", !settings.ShowCpu);
        gpuItem.Click += (_, _) => SaveSetting("TempShowGpu", !settings.ShowGpu);
        adaptiveItem.Click += (_, _) => SaveSetting("TempAdaptivePolling", !settings.AdaptivePolling);
        pawnIoItem.Click += async (_, _) => await OfferPawnIoSetupAsync();
        serviceItem.Click += async (_, _) => await ConfigureServiceAsync();
        RefreshServiceMenu();
        elevateReaderItem.Click += (_, _) => OfferElevatedSensorAccess(automatic: false);
        var tools = new TraySubmenu("Monitor Options");
        tools.DropDownItems.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("Show Window", null, (_, _) => ShowHardwareWindow()),
            new ToolStripSeparator(), adaptiveItem,
            new ToolStripMenuItem("Restore missing CPU icon", null, (_, _) => RestoreCpuIcon()),
            new ToolStripMenuItem("Refresh temperature tray icons", null, (_, _) => RefreshTrayIcons()),
            pawnIoItem
        });
        menu.Items.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("LegionShell Settings", null, (_, _) => OpenSettings()),
            new ToolStripMenuItem("System Information...", null, (_, _) => ShowHardwareWindow()),
            new ToolStripMenuItem("Temperature History...", null, (_, _) => ShowTemperatureHistory()),
            new ToolStripMenuItem("Performance History...", null, (_, _) => ShowTemperatureHistory(1)),
            new ToolStripMenuItem("Network activity...", null, (_, _) => ShowTemperatureHistory(4)),
            CreateIndicatorsMenu(), new ToolStripSeparator(), tools, serviceItem, elevateReaderItem, enabledItem
        });

        // Both tray icons use this menu. Update colours on demand, without a timer.
        menu.Opening += (_, _) =>
        {
            RefreshServiceMenu();
            TemperatureMenuRenderer.Apply(menu);
            indicatorMenu.DropDown.Renderer = menu.Renderer;
            indicatorMenu.DropDown.BackColor = menu.BackColor;
            indicatorMenu.DropDown.ForeColor = menu.ForeColor;
            tools.DropDown.Renderer = menu.Renderer;
            tools.DropDown.BackColor = menu.BackColor;
            tools.DropDown.ForeColor = menu.ForeColor;
        };

        cpuIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = CpuTrayName,
            ContextMenuStrip = menu
        };
        gpuIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = GpuTrayName,
            ContextMenuStrip = menu
        };
        // Reserve right-click for the menu, including System Information.
        cpuIcon.MouseDoubleClick += OnTemperatureDoubleClick;
        gpuIcon.MouseDoubleClick += OnTemperatureDoubleClick;
        cpuIcon.MouseClick += OnTemperatureClick;
        gpuIcon.MouseClick += OnTemperatureClick;

        // Register the Start button route without constructing a hidden form.
        if (!verifyIconsOnly)
        {
            try
            {
                _ = systemInfoDispatcher.Handle; // Stable STA dispatcher.
                RegisterWidgetHistory();
                systemInfoShowEvent = CreateUserSignalEvent(SystemInfoShowEvent);
                systemInfoShowWait = ThreadPool.RegisterWaitForSingleObject(
                    systemInfoShowEvent,
                    (_, timedOut) =>
                    {
                        if (timedOut || exiting) return;
                        try
                        {
                            systemInfoDispatcher.BeginInvoke((Action)(() =>
                            {
                                if (!exiting)
                                {
                                    // The Start-button's native context menu may still
                                    // own foreground activation when its SetEvent reaches
                                    // our UI thread. Showing immediately can leave the
                                    // form behind Explorer until the second click.
                                    // Use the same deferred first-click path as the tray
                                    // context menu, which coalesces repeated requests.
                                    SystemInformationForm.ShowAfterMenu();
                                }
                            }));
                        }
                        catch (ObjectDisposedException) { /* tray exiting */ }
                        catch (InvalidOperationException) { /* tray exiting */ }
                    }, null, Timeout.Infinite, executeOnlyOnce: false);
            }
            catch (Exception error)
            {
                // An unavailable IPC event must not prevent the tray icons
                // or the fallback standalone System Information from working.
                TemperatureDiagnostics.Log("System Information IPC unavailable: " + error);
                systemInfoShowWait?.Unregister(null);
                systemInfoShowEvent?.Dispose();
                systemInfoShowWait = null;
                systemInfoShowEvent = null;
            }
        }

        // Shutdown signalling is independent from the hardware viewer.
        // The installer asks our current-session helper to exit gracefully
        // before replacing files. It works with an elevated helper without
        // elevating Explorer or altering PawnIO's driver permissions.
        if (!verifyIconsOnly)
        {
            try
            {
                _ = systemInfoDispatcher.Handle;
                trayShutdownEvent = CreateUserSignalEvent(TrayShutdownEvent);
                trayShutdownWait = ThreadPool.RegisterWaitForSingleObject(
                    trayShutdownEvent,
                    (_, timedOut) =>
                    {
                        if (timedOut || exiting) return;
                        try
                        {
                            systemInfoDispatcher.BeginInvoke((Action)(() =>
                            {
                                if (!exiting)
                                {
                                    InstallerShutdownReceived = true;
                                    TemperatureDiagnostics.Log(
                                        "LegionShell installer requested sensor helper shutdown.");
                                    ExitThread();
                                }
                            }));
                        }
                        catch (ObjectDisposedException) { /* tray exiting */ }
                        catch (InvalidOperationException) { /* tray exiting */ }
                    }, null, Timeout.Infinite, executeOnlyOnce: false);
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("Installer tray shutdown event unavailable: " + error);
                trayShutdownWait?.Unregister(null);
                trayShutdownEvent?.Dispose();
                trayShutdownWait = null;
                trayShutdownEvent = null;
            }
        }

    // CI inspects the REAL menu attached to both NotifyIcons, without
        // reading sensors, showing tray icons, or requiring PawnIO permissions.
        if (verifyMenuOnly || verifyIconsOnly)
        {
            sensorThread = new Thread(() => { });
            if (verifyIconsOnly)
                UpdateDisplay(); // No hardware access; show both -- placeholders.
            return;
        }

        TemperatureDiagnostics.Log("System Information menu available on CPU/GPU tray: " +
            HasSystemInformationMenu + "; helper=" + Environment.ProcessPath);

        // The icon state is set before hardware polling begins. Even if
        // hardware access fails, enabled icons must remain visible with "--".
        TemperatureDiagnostics.Log(
            $"Tray starting with Enabled={settings.Enabled}, ShowCpu={settings.ShowCpu}, ShowGpu={settings.ShowGpu}, parent={parentPid}");
        UpdateDisplay();
        ProfileStartup("tray-ready");
        sensorThread = new Thread(ReadSensors)
        {
            Name = "Open-Shell temperature sensor worker",
            IsBackground = true
        };
        sensorThread.Start();
        RegisterLifecycleNotifications();
        displayTimer.Tick += (_, _) =>
        {
            if (exiting) return;
            if (!isElevated && elevationHandoffWait == null && elevationHandoff?.WaitOne(0) == true)
            {
                TemperatureDiagnostics.Log("Normal tray released for elevated sensor helper.");
                ExitThread();
                return;
            }
            if (parentPid > 0 && parentProcess == null && !ParentAlive(parentPid))
            {
                ExitThread();
                return;
            }
            ProcessDisplayUpdate();
        };
        displayTimer.Start();
        TemperatureDiagnostics.Log("Notification-area temperature icons initialised");
    }

    private static Point SubmenuLocation(Rectangle area, Rectangle parent, int rowY, Size child, bool rtl)
    {
        int left = parent.Left - child.Width + 1;
        int right = parent.Right - 1;
        bool fitsLeft = left >= area.Left, fitsRight = right + child.Width <= area.Right;
        bool openLeft = fitsLeft && fitsRight ? rtl : fitsLeft ||
            (!fitsRight && parent.Left - area.Left > area.Right - parent.Right);
        return new Point(
            Math.Clamp(openLeft ? left : right, area.Left, Math.Max(area.Left, area.Right - child.Width)),
            Math.Clamp(rowY, area.Top, Math.Max(area.Top, area.Bottom - child.Height)));
    }

    private static Rectangle WindowBounds(Control control)
    {
        if (control.IsHandleCreated && GetWindowRect(control.Handle, out var r))
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        return control.Bounds;
    }

    private sealed class TraySubmenu : ToolStripMenuItem
    {
        internal TraySubmenu(string label) : base(label) { }

        private Point Position(ContextMenuStrip root, Size size) =>
            SubmenuLocation(Screen.FromHandle(root.Handle).WorkingArea, WindowBounds(root),
                root.PointToScreen(Bounds.Location).Y, size, root.RightToLeft == RightToLeft.Yes);

        // ToolStripDropDown re-queries its owner even when Location is set
        // explicitly. Supply the anchor here for every layout and DPI pass.
        protected override Point DropDownLocation =>
            GetCurrentParent() is ContextMenuStrip { Visible: true } root
                ? Position(root, DropDown.Size) : base.DropDownLocation;

        protected override void OnDropDownShow(EventArgs e)
        {
            base.OnDropDownShow(e);
            if (GetCurrentParent() is not ContextMenuStrip root || !root.Visible) return;
            DropDown.MaximumSize = Screen.FromHandle(root.Handle).WorkingArea.Size;
            var point = Position(root, DropDown.GetPreferredSize(Size.Empty));
            DropDownDirection = point.X < WindowBounds(root).Left
                ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right;
        }

        protected override void OnDropDownOpened(EventArgs e)
        {
            base.OnDropDownOpened(e);
            if (GetCurrentParent() is not ContextMenuStrip root || !root.Visible) return;
            var child = DropDown;
            void Align()
            {
                if (root.IsDisposed || child.IsDisposed || !root.Visible || !child.Visible ||
                    !root.IsHandleCreated || !child.IsHandleCreated) return;
                var actual = WindowBounds(child);
                var target = Position(root, actual.Size);
                if (actual.Location == target) return;
                const uint keepSizeZOrderAndFocus = 0x0001 | 0x0004 | 0x0010;
                SetWindowPos(child.Handle, IntPtr.Zero, target.X, target.Y, 0, 0, keepSizeZOrderAndFocus);
            }
            Align();
            // A transition between different scale factors may post another resize.
            if (root.IsHandleCreated && !root.IsDisposed) root.BeginInvoke((Action)Align);
        }
    }

    // Wait callbacks do not touch WinForms state; they enqueue one STA
    // operation. Reset the queue flag before reading the latest sample so
    // a reading arriving during a paint cannot be lost.
    private void QueueDisplayRefresh()
    {
        if (exiting || Interlocked.Exchange(ref displayQueued, 1) != 0) return;
        try
        {
            systemInfoDispatcher.BeginInvoke((Action)(() =>
            {
                Interlocked.Exchange(ref displayQueued, 0);
                if (!exiting) ProcessDisplayUpdate();
            }));
        }
        catch (InvalidOperationException) { Interlocked.Exchange(ref displayQueued, 0); }
    }

    private void QueueTrayExit(bool handoff)
    {
        if (exiting) return;
        try
        {
            systemInfoDispatcher.BeginInvoke((Action)(() =>
            {
                if (exiting) return;
                if (handoff) TemperatureDiagnostics.Log("Normal tray released for elevated sensor helper.");
                ExitThread();
            }));
        }
        catch (InvalidOperationException) { }
    }

    private void RegisterLifecycleNotifications()
    {
        if (!isElevated && elevationHandoff != null)
        {
            try
            {
                elevationHandoffWait = ThreadPool.RegisterWaitForSingleObject(elevationHandoff,
                    (_, timedOut) => { if (!timedOut) QueueTrayExit(true); },
                    null, Timeout.Infinite, executeOnlyOnce: true);
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("Elevation wait unavailable: " + error.GetType().Name);
            }
        }
        if (parentPid <= 0) return;
        try
        {
            parentProcess = Process.GetProcessById(parentPid);
            parentProcess.Exited += (_, _) => QueueTrayExit(false);
            parentProcess.EnableRaisingEvents = true;
            if (parentProcess.HasExited) QueueTrayExit(false);
        }
        catch (Exception)
        {
            parentProcess?.Dispose();
            parentProcess = null; // heartbeat fallback
        }
    }

    private void ProcessDisplayUpdate()
    {
        if (exiting) return;
        UpdateDisplay(forceSettings: false);
        if (!startupConfigurationInProgress &&
            settings.ElevatedStartupEnabled != settings.ElevatedStartupConfigured)
        {
            _ = SynchronizeElevatedStartupAsync();
        }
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
                !settings.ElevatedStartupEnabled &&
                PawnIoDriverSetup.IsCompatibleInstalled())
            {
                elevationOfferAttempted = true;
                TemperatureDiagnostics.Log("CPU N/A with PawnIO present: offering isolated sensor elevation.");
                OfferElevatedSensorAccess(automatic: true);
            }
        }
    }

    // CI sends the same EVENT_MODIFY_STATE signal used by SetupHelper.exe.
    // It must not require administrator sensor access to stop the tray.
    internal bool SignalInstallerShutdownForTest()
    {
        if (trayShutdownEvent == null)
            return false;
        IntPtr handle = OpenSignalEvent(0x0002, false, TrayShutdownEvent);
        if (handle == IntPtr.Zero)
        {
            TemperatureDiagnostics.Log("Tray shutdown event OpenEvent failed: " +
                Marshal.GetLastWin32Error());
            return false;
        }
        try { return SignalEvent(handle); }
        finally { CloseSignalHandle(handle); }
    }

    private void OnTemperatureDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) ShowTemperatureHistory();
    }

    private void OnTemperatureClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Middle) ShowTemperatureHistory();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr handle, int command);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter,
        int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowStyle(IntPtr handle, int index);

    private const int SwHide = 0, SwShowNormal = 1, SwShow = 5;
    private const uint SwpShowWithoutMove = 0x0040 | 0x0001 | 0x0002 | 0x0004 | 0x0010;

    private static bool EnsureHistoryNativeVisible(Form viewer)
    {
        // On a hidden-start sensor host, WinForms.Visible can be true while
        // WS_VISIBLE is still clear. ShowWindow can also consume the process's
        // initial STARTUPINFO show command on its first call. Explicitly
        // show the actual HWND, even when WinForms thinks it is already shown.
        if (IsWindowVisible(viewer.Handle)) return true;
        LogHistoryWindow(viewer, "native visibility mismatch; restoring");
        ShowWindow(viewer.Handle, SwShowNormal);
        if (!IsWindowVisible(viewer.Handle))
            ShowWindow(viewer.Handle, SwShow);
        if (!IsWindowVisible(viewer.Handle))
            SetWindowPos(viewer.Handle, IntPtr.Zero, 0, 0, 0, 0, SwpShowWithoutMove);
        if (!IsWindowVisible(viewer.Handle))
        {
            // Resynchronise WinForms' visible state as a final fallback.
            viewer.Hide();
            viewer.Show();
            ShowWindow(viewer.Handle, SwShow);
        }
        bool visible = IsWindowVisible(viewer.Handle);
        LogHistoryWindow(viewer, visible ? "native visibility restored" : "native visibility restore failed");
        return visible;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr handle, out HistoryWindowRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct HistoryWindowRect
    {
        internal int Left, Top, Right, Bottom;
        public override string ToString() => $"{Left},{Top},{Right},{Bottom}";
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out int value, int size);

    private static int HistoryCloakState(Form viewer)
    {
        // DWMWA_CLOAKED identifies a window composed on another virtual
        // desktop or otherwise hidden by DWM despite WS_VISIBLE.
        return viewer.IsHandleCreated &&
            DwmGetWindowAttribute(viewer.Handle, 14, out int value, sizeof(int)) == 0
            ? value : -1;
    }

    private static void LogHistoryWindow(Form viewer, string action)
    {
        IntPtr hwnd = viewer.Handle;
        bool knownBounds = GetWindowRect(hwnd, out var nativeBounds);
        TemperatureDiagnostics.Log($"Temperature History {action}: hwnd={hwnd}, " +
            $"visible={IsWindowVisible(hwnd)}, managedVisible={viewer.Visible}, " +
            $"style=0x{GetWindowStyle(hwnd, -16):X8}, foreground={GetForegroundWindow() == hwnd}, " +
            $"cloaked={HistoryCloakState(viewer)}, nativeBounds={(knownBounds ? nativeBounds.ToString() : "unknown")}, " +
            $"managedBounds={viewer.Bounds}, state={viewer.WindowState}");
    }

    private void CompleteHistoryActivation()
    {
        historyActivation.Stop();
        if (historyWindow is not { IsDisposed: false } viewer) return;
        try
        {
            // Allow the shell's NotifyIcon/ToolStrip activation to settle.
            // Do not pull back a window that the user closed or minimized.
            if (!exiting && viewer.Visible && viewer.WindowState == FormWindowState.Normal)
            {
                if (!EnsureHistoryNativeVisible(viewer))
                {
                    TemperatureDiagnostics.Log("Temperature History is still hidden after native show.");
                    if (!verifyMenuOnly)
                        MessageBox.Show("Windows did not make the Temperature History window visible.",
                            "LegionShell", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                viewer.BringToFront();
                if (GetForegroundWindow() != viewer.Handle)
                    SetForegroundWindow(viewer.Handle);
                LogHistoryWindow(viewer, "after menu dismissal");
            }
        }
        finally { if (!viewer.IsDisposed) viewer.TopMost = false; }
    }

    internal static Rectangle CenterHistoryBounds(Rectangle area, Size size)
    {
        int width = Math.Min(area.Width, size.Width);
        int height = Math.Min(area.Height, size.Height);
        return new Rectangle(area.Left + (area.Width - width) / 2,
            area.Top + (area.Height - height) / 2, width, height);
    }

    // Only the UI thread reads Windows Forms state; the worker reads a
    // published flag instead of touching controls owned by another thread.
    private void UpdateHistoryPollingDemand()
    {
        bool active = !exiting && historyWindow is { Visible: true, IsDisposed: false } form &&
            form.WindowState != FormWindowState.Minimized && !form.LiveTraffic;
        if (active == historyPollingDemand) return;
        historyPollingDemand = active;
        settingsChanged.Set(); // interrupt even the longest adaptive wait
    }

    private void ShowTemperatureHistory(int group = 0)
    {
        if (exiting) return;
        try
        {
            if (menu.Visible) menu.Close();
            historyActivation.Stop();
            // Recreate a viewer Windows has cloaked on another virtual desktop.
            // The actual sensor history belongs to the tray and remains intact.
            if (historyWindow is { Visible: true, IsDisposed: false } old &&
                HistoryCloakState(old) > 0)
            {
                LogHistoryWindow(old, "cloaked; recreating");
                old.Dispose();
                historyWindow = null;
            }
            if (historyWindow == null || historyWindow.IsDisposed)
            {
                historyWindow = new TemperatureHistoryForm(TemperatureHistory.Live);
                historyWindow.RangeChanged += UpdateHistoryPollingDemand;
                historyWindow.VisibleChanged += (_, _) => UpdateHistoryPollingDemand();
                historyWindow.SizeChanged += (_, _) => UpdateHistoryPollingDemand();
                historyWindow.FormClosed += (_, _) => UpdateHistoryPollingDemand();
                // Keep the chart and selected period across user closes. The
                // display tick skips hidden windows. ExitThreadCore disposes it.
                historyWindow.FormClosing += (sender, e) =>
                {
                    if (!exiting && e.CloseReason == CloseReason.UserClosing &&
                        sender is TemperatureHistoryForm form)
                    {
                        e.Cancel = true;
                        historyActivation.Stop();
                        form.TopMost = false;
                        form.Hide();
                    }
                };
            }

            var viewer = historyWindow;
            viewer.SelectGroup(group);
            // An existing visible window on a different display used to be
            // considered "already opened" (including screens above the primary
            // at negative Y). Each explicit tray request returns it to the primary
            // work area. Apply bounds again after Show, when its DPI is known.
            if (viewer.WindowState != FormWindowState.Normal)
                viewer.WindowState = FormWindowState.Normal;
            viewer.StartPosition = FormStartPosition.Manual;
            var primaryArea = (Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position)).WorkingArea;
            viewer.Bounds = CenterHistoryBounds(primaryArea, viewer.Size);
            if (!viewer.Visible) viewer.Show();
            viewer.Bounds = CenterHistoryBounds(primaryArea, viewer.Size);
            if (!EnsureHistoryNativeVisible(viewer))
                throw new InvalidOperationException("Windows did not make the Temperature History window visible.");
            viewer.Bounds = CenterHistoryBounds(primaryArea, viewer.Size);
            viewer.UpdateOptions(settings);
            UpdateHistoryPollingDemand();
            viewer.TopMost = true;
            viewer.BringToFront();
            viewer.Activate();
            SetForegroundWindow(viewer.Handle);
            viewer.Refresh();
            LogHistoryWindow(viewer, "initial activation");
            historyActivation.Start();
            TemperatureDiagnostics.Log($"Temperature History requested: visible={viewer.Visible}, " +
                $"state={viewer.WindowState}, bounds={viewer.Bounds}, primaryArea={primaryArea}, " +
                $"focused={viewer.ContainsFocus}, foreground={Form.ActiveForm == viewer}");
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Temperature History failed: " + error);
            historyActivation.Stop();
            historyWindow?.Dispose();
            historyWindow = null;
            UpdateHistoryPollingDemand();
            if (verifyMenuOnly) throw;
            MessageBox.Show("Could not open Temperature History.\r\n" + error.Message,
                "LegionShell", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private IEnumerable<ToolStripMenuItem> MenuCommands =>
        menu.Items.OfType<ToolStripMenuItem>().SelectMany(item =>
            item.DropDownItems.OfType<ToolStripMenuItem>().Prepend(item));

    private static void ShowHardwareWindow()
    {
        try
        {
            // Dismiss the tray menu before activating the requested
            // viewer. Immediate foreground activation while a context menu
            // still owns focus can make the first click appear to do nothing.
            SystemInformationForm.ShowAfterMenu();
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Could not show L2K hardware information: " + error);
            MessageBox.Show("Could not open the hardware information window. " +
                "Check the Open-Shell temperature-monitor log for details.",
                "LegionShell", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    internal bool HasShowWindowMenu =>
        ReferenceEquals(cpuIcon.ContextMenuStrip, menu) &&
        ReferenceEquals(gpuIcon.ContextMenuStrip, menu) &&
        MenuCommands
            .Any(item => item.Text == "Show Window" && item.Enabled);

    internal bool HasSystemInformationMenu =>
        ReferenceEquals(cpuIcon.ContextMenuStrip, menu) &&
        ReferenceEquals(gpuIcon.ContextMenuStrip, menu) &&
        menu.Items.OfType<ToolStripMenuItem>()
            .Any(item => item.Text == "System Information..." && item.Enabled);

    // Exercised in CI on an STA Windows Forms UI thread. The previous test
    // only inspected menu text; it never actually invoked the click handler.
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendTestWindowMessage(IntPtr hwnd, uint message, UIntPtr buttons, IntPtr position);

    internal bool VerifySystemInformationClick()
    {
        if (!menu.Items.Contains(serviceItem) || serviceItem.Text?.Contains("Sensor Service") != true ||
            !HasSystemInformationMenu || !HasShowWindowMenu ||
            !SystemInformationForm.IsUninitialised)
        {
            TemperatureDiagnostics.Log("Tray first-click regression prerequisites: " +
                "showMenu=" + HasShowWindowMenu + ", systemInfoMenu=" +
                HasSystemInformationMenu + ", uninitialised=" +
                SystemInformationForm.IsUninitialised);
            return false;
        }

        var above = new Rectangle(0, -1400, 3440, 1400);
        var left = new Rectangle(-1920, 32, 1920, 1048);
        var childSize = new Size(320, 460);
        if (SubmenuLocation(above, new Rectangle(3160,-380,280,380), -100, childSize, false) != new Point(2841,-460) ||
            SubmenuLocation(left, new Rectangle(-1920,32,280,380), 60, childSize, true) != new Point(-1641,60))
            return false;
        var work = Screen.PrimaryScreen!.WorkingArea;
        menu.Show(new Point(work.Right - 4, work.Bottom - 4));
        Application.DoEvents();
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>().Where(x => x.HasDropDownItems))
        {
            item.ShowDropDown();
            var popup = item.DropDown;
            if (!popup.Visible || !popup.IsHandleCreated) return false;
            // Simulate a late cross-screen move before the queued DPI correction.
            if (!SetWindowPos(popup.Handle, IntPtr.Zero, work.Left, work.Top - popup.Height, 0, 0, 0x15))
                return false;
            Application.DoEvents();
            var expected = Screen.FromHandle(menu.Handle);
            bool inside = popup.Visible && Screen.FromHandle(popup.Handle).DeviceName == expected.DeviceName &&
                expected.WorkingArea.Contains(WindowBounds(popup));
            item.HideDropDown();
            if (!inside) return false;
        }
        menu.Close();
        Application.DoEvents();

        var history = MenuCommands.Single(item => item.Text == "Temperature History...");
        if (CenterHistoryBounds(new Rectangle(0, 0, 3440, 1400), new Size(776, 479)) !=
            new Rectangle(1332, 460, 776, 479)) return false;
        long now = Environment.TickCount64;
        TemperatureHistory.Live.Record(now - 2000, 43, 60, 2000);
        TemperatureHistory.Live.Record(now, 47, 63, 2000);

        void PumpHistoryMessages(int milliseconds)
        {
            var wait = Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                Thread.Sleep(10);
            } while (wait.ElapsedMilliseconds < milliseconds);
        }

        bool HistoryIsReady(string phase)
        {
            var activationWait = Stopwatch.StartNew();
            while (historyActivation.Enabled && activationWait.ElapsedMilliseconds < 2000)
                PumpHistoryMessages(20);
            var window = historyWindow;
            bool ready = !historyActivation.Enabled && !menu.Visible && window is
                { Visible: true, IsDisposed: false, TopMost: false, WindowState: FormWindowState.Normal }
                && (Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position)).WorkingArea.Contains(window.Bounds)
                && IsWindowVisible(window.Handle) && HistoryCloakState(window) <= 0
                && window.ShowIcon && window.Icon != null
                // WM_GETICON / ICON_BIG: verify a native window icon is
                // actually assigned, rather than only a managed property.
                && SendTestWindowMessage(window.Handle, 0x007F, new UIntPtr(1u), IntPtr.Zero) != IntPtr.Zero
                && Application.OpenForms.OfType<TemperatureHistoryForm>().Count() == 1
                && SystemInformationForm.IsUninitialised;
            TemperatureDiagnostics.Log($"Temperature History test {phase}: ready={ready}, " +
                $"menu={menu.Visible}, timer={historyActivation.Enabled}, " +
                $"window={window?.Bounds}, state={window?.WindowState}, topmost={window?.TopMost}, " +
                $"forms={Application.OpenForms.OfType<TemperatureHistoryForm>().Count()}");
            return ready;
        }

        bool OpenHistory(NotifyIcon icon, string phase)
        {
            // Give the real message pump a chance to finish a move, minimise,
            // or prior dismissal before simulating the next tray menu.
            PumpHistoryMessages(150);
            var popup = icon.ContextMenuStrip!;
            popup.Show(new Point(40, 40));
            Application.DoEvents();
            var bounds = history.Bounds;
            var point = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            if (!popup.Visible || popup.GetItemAt(point) != history)
            {
                TemperatureDiagnostics.Log($"Temperature History test {phase}: popup unavailable");
                return false;
            }
            var position = new IntPtr(point.X | (point.Y << 16));
            // Send mouse messages only to this test process's own popup.
            var handle = popup.Handle;
            SendTestWindowMessage(handle, 0x0200, UIntPtr.Zero, position); // WM_MOUSEMOVE
            SendTestWindowMessage(handle, 0x0201, new UIntPtr(1u), position); // WM_LBUTTONDOWN
            SendTestWindowMessage(handle, 0x0202, UIntPtr.Zero, position); // WM_LBUTTONUP
            Application.DoEvents();
            return HistoryIsReady(phase);
        }

        foreach (var icon in new[] { cpuIcon, gpuIcon, cpuIcon })
        {
            if (!OpenHistory(icon, "open") || historyWindow is not { } opened) return false;
            // Separately exercise the same click action with a visible form
            // moved to negative coordinates. The monitor may be virtual in CI.
            opened.Location = new Point(1332, -944);
            PumpHistoryMessages(150);
            history.PerformClick();
            if (!HistoryIsReady("return to primary") || !ReferenceEquals(opened, historyWindow)) return false;
            // Reproduce the user's diagnostic: native HWND hidden while the
            // same WinForms form instance remains alive.
            ShowWindow(opened.Handle, SwHide);
            if (IsWindowVisible(opened.Handle)) return false;
            TemperatureDiagnostics.Log($"Temperature History test native hide: managed={opened.Visible}");
            history.PerformClick();
            if (!HistoryIsReady("native hidden recovery") || !ReferenceEquals(opened, historyWindow)) return false;
            opened.WindowState = FormWindowState.Minimized;
            if (!OpenHistory(icon, "restore minimized") || !ReferenceEquals(opened, historyWindow)) return false;
            opened.Close();
            PumpHistoryMessages(150);
            if (opened.Visible || opened.IsDisposed) return false;
        }
        foreach (var icon in new[] { cpuIcon, gpuIcon })
        {
            OnTemperatureDoubleClick(icon, new MouseEventArgs(MouseButtons.Right, 2, 0, 0, 0));
            if (historyWindow?.Visible == true) return false;
            OnTemperatureDoubleClick(icon, new MouseEventArgs(MouseButtons.Left, 2, 0, 0, 0));
            if (!HistoryIsReady(icon == cpuIcon ? "CPU double-click" : "GPU double-click") ||
                historyWindow is not { Visible: true } chart) return false;
            chart.Close();
            PumpHistoryMessages(150);
            if (chart.Visible || chart.IsDisposed) return false;
        }
        OnTemperatureClick(gpuIcon, new MouseEventArgs(MouseButtons.Middle, 1, 0, 0, 0));
        if (!HistoryIsReady("middle click") || historyWindow is not { Visible: true } restored) return false;
        restored.Close();

        // Exercise both visible user actions on the actual tray menus, not
        // only the existence of their labels in source.
        foreach (string command in new[] { "Show Window", "System Information..." })
        {
            var action = MenuCommands
                .First(item => item.Text == command);
            // Simulate exactly ONE click for each command. The real menu
            // is dismissed before the form is shown (via one-shot UI timer).
            // A second PerformClick must never be needed to make it visible.
            action.PerformClick();
            var timer = Stopwatch.StartNew();
            SystemInformationForm? viewer = null;
            while (timer.Elapsed < TimeSpan.FromSeconds(2))
            {
                Application.DoEvents();
                viewer = Application.OpenForms.Cast<Form>()
                    .OfType<SystemInformationForm>().FirstOrDefault();
                if (viewer != null && viewer.Visible)
                    break;
                Thread.Sleep(20);
            }
            bool opened = viewer != null && viewer.Visible &&
                viewer.Width < 850 && viewer.Height < 570 &&
                viewer.Text.Contains("System Information", StringComparison.Ordinal) &&
                viewer.WindowState != FormWindowState.Minimized &&
                viewer.ShowIcon && viewer.Icon != null &&
                SendTestWindowMessage(viewer.Handle, 0x007F, new UIntPtr(1u), IntPtr.Zero) != IntPtr.Zero &&
                !viewer.TopMost; // Temporary Z-order boost must be removed.
            TemperatureDiagnostics.Log("Single-click " + command +
                ": opened=" + opened + ", delayMs=" + timer.ElapsedMilliseconds +
                ", viewer=" + (viewer == null ? "not-created" :
                    ("visible=" + viewer.Visible + ", size=" +
                     viewer.Width + "x" + viewer.Height + ", topmost=" +
                     viewer.TopMost + ", state=" + viewer.WindowState)));
            viewer?.Close();
            if (!opened)
                return false;
        }
        // Simulate the native Start-button's SetEvent request. This must
        // show a window on the *first* signal, without another helper EXE.
        if (systemInfoShowEvent == null)
        {
            TemperatureDiagnostics.Log("Start-button event missing during tray first-click test.");
            return false;
        }
        // Emulate the native low-privilege Start-menu's OpenEvent + SetEvent
        // path, not the elevated owner's EventWaitHandle.Set convenience call.
        IntPtr signalHandle = OpenSignalEvent(0x0002, false, SystemInfoShowEvent);
        if (signalHandle == IntPtr.Zero)
        {
            TemperatureDiagnostics.Log("Start-button OpenEvent failed: Win32=" +
                Marshal.GetLastWin32Error());
            return false;
        }
        try
        {
            if (!SignalEvent(signalHandle))
            {
                TemperatureDiagnostics.Log("Start-button SetEvent failed: Win32=" +
                    Marshal.GetLastWin32Error());
                return false;
            }
        }
        finally { CloseSignalHandle(signalHandle); }
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Application.DoEvents();
            var viewer = Application.OpenForms.Cast<Form>()
                .OfType<SystemInformationForm>().FirstOrDefault();
            if (viewer != null && viewer.Visible)
            {
                viewer.Close();
                return true;
            }
            Thread.Sleep(20);
        }
        TemperatureDiagnostics.Log("Start-button event was signalled, but the first request " +
            "did not show System Information within 800ms.");
        return false;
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
            // StartMenu.exe already has a normal-privilege hidden control
            // window, OpenShellMenu.CStartHookWindow. Reuse the *same*
            // message path that its own "-settings" command uses instead
            // of creating an elevated StartMenu.exe as a child of the
            // administrator sensor helper.
            //
            // In StartMenu.cpp WM_OPEN = WM_USER + 10; in StartMenuDLL.h
            // MSG_SETTINGS is the fourth enum item (value 3).
            // The StartMenu process forwards this to the normal-privilege
            // Explorer taskbar hook, which opens the native settings UI.
            const uint openSettingsMessage = 0x0400 + 10;
            const uint settingsCommand = 3;
            IntPtr hook = FindWindow(
                "OpenShellMenu.CStartHookWindow", "StartHookWindow");
            if (hook != IntPtr.Zero && PostMessage(hook, openSettingsMessage,
                new UIntPtr(settingsCommand), IntPtr.Zero))
            {
                TemperatureDiagnostics.Log(
                    "Requested Open-Shell Settings through existing StartMenu window.");
                return;
            }

            // If the menu is not running, only a normal-privilege sensor
            // helper may launch Settings directly. Never spawn StartMenu.exe
            // from the elevated sensor process: child privileges would be
            // inherited and that could elevate the whole Start menu.
            if (!IsProcessElevated())
            {
                string path = Path.Combine(
                    AppContext.BaseDirectory, "StartMenu.exe");
                if (File.Exists(path))
                {
                    Process.Start(new ProcessStartInfo(path, "-settings")
                    {
                        UseShellExecute = true
                    });
                    return;
                }
            }

            TemperatureDiagnostics.Log(
                "Open-Shell Settings request failed: normal StartMenu window unavailable.");
            MessageBox.Show(
                "Open-Shell's normal Start menu process is not running. " +
                "Open Settings from the Start button after starting Open-Shell.",
                "LegionShell Settings", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log(
                "Could not open LegionShell Settings: " + error);
            MessageBox.Show(
                "Could not open LegionShell Settings. " + error.Message,
                "LegionShell Settings", MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void SaveSetting(string name, bool value)
    {
        MonitorOptions.Save(name, value ? 1 : 0);
        UpdateDisplay();
    }

    private async Task SynchronizeElevatedStartupAsync()
    {
        if (exiting || startupConfigurationInProgress)
            return;

        startupConfigurationInProgress = true;
        bool desired = settings.ElevatedStartupEnabled;
        bool configured = settings.ElevatedStartupConfigured;
        try
        {
            if (desired == configured)
                return;

            if (desired)
            {
                var consent = MessageBox.Show(
                    "Allow the Open-Shell temperature sensor helper to run " +
                    "with administrator privileges automatically whenever " +
                    "you sign in to Windows?\n\n" +
                    "This creates an elevated Windows Task Scheduler entry. " +
                    "The executable stays inside Program Files; StartMenu " +
                    "and Explorer remain non-elevated. No new program or " +
                    "script is installed.\n\n" +
                    "Windows will request administrator approval now, but " +
                    "not at subsequent sign-ins. This grants the sensor " +
                    "helper elevated access at every sign-in until disabled.",
                    "Open-Shell automatic sensor access",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (consent != DialogResult.Yes)
                {
                    MonitorOptions.Save("TempElevatedStartup", 0);
                    return;
                }
            }

            string sid;
            using (var identity = WindowsIdentity.GetCurrent())
                sid = identity.User?.Value ??
                    throw new InvalidOperationException("Windows account ID is unavailable.");

            string executable = Environment.ProcessPath ??
                Path.Combine(AppContext.BaseDirectory, "NativeSensorHost.exe");
            if (!File.Exists(executable))
                throw new FileNotFoundException("Cannot locate the installed sensor helper.", executable);

            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = "--configure-startup " +
                    (desired ? "enable " : "disable ") + sid,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            }) ?? throw new InvalidOperationException("Windows did not open the administrator task setup.");

            await process.WaitForExitAsync(stop.Token);
            if (process.ExitCode != 0)
                throw new InvalidOperationException(
                    "Windows could not " + (desired ? "register" : "remove") +
                    " the elevated sensor startup task. The Windows sign-in " +
                    "account must have administrator rights.");

            MonitorOptions.Save("TempElevatedStartupConfigured", desired ? 1 : 0);
            if (!exiting)
                MessageBox.Show(
                    desired
                        ? "Automatic elevated sensor startup is enabled. From the next " +
                          "Windows sign-in, the temperature icons will start without " +
                          "a new UAC prompt."
                        : "Automatic elevated sensor startup has been disabled. " +
                          "This change takes effect at your next Windows sign-in.",
                    "LegionShell temperature monitor",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223)
        {
            TemperatureDiagnostics.Log("Automatic elevated startup setup declined.");
            MonitorOptions.Save("TempElevatedStartup", configured ? 1 : 0);
        }
        catch (OperationCanceledException)
        {
            // Closing Open-Shell can cancel pending task configuration.
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Automatic elevated startup setup failed: " + error);
            MonitorOptions.Save("TempElevatedStartup", configured ? 1 : 0);
            if (!exiting)
                MessageBox.Show(
                    "Could not configure automatic administrator access.\n\n" +
                    error.Message + "\n\nThe existing temperature monitor is unchanged.",
                    "LegionShell temperature monitor",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            startupConfigurationInProgress = false;
        }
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
            bool registered = PawnIoDriverSetup.IsCompatibleInstalled();
            if (automatic && registered)
                return;

            string driverStatus = PawnIoDriverSetup.DescribeInstallation();
            TemperatureDiagnostics.Log("PawnIO setup check: " + driverStatus);

            if (!PawnIoDriverSetup.VerifyPackagedInstaller(out string verificationError))
            {
                TemperatureDiagnostics.Log("PawnIO setup unavailable: " + verificationError);
                if (!automatic)
                    MessageBox.Show(verificationError, "LegionShell CPU sensor access",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string explanation = "LegionShell cannot read the CPU temperature sensors.\n\n" +
                driverStatus + "\n\n" +
                (automatic
                    ? "Install the official PawnIO 2.2.0 hardware-access driver bundled with LegionShell?"
                    : "Open the official PawnIO 2.2.0 setup to install or repair the driver?") +
                "\n\nWindows will ask for administrator permission. You can decline and GPU monitoring will continue.";

            var answer = MessageBox.Show(explanation, "LegionShell CPU sensor access",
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
            DriverInstallResult result = await PawnIoDriverSetup.InstallWithConsentAsync(interactive: !automatic);
            TemperatureDiagnostics.Log("PawnIO setup result: " + result.Message);
            if (!exiting)
                MessageBox.Show(result.Message +
                    (result.Success && !result.RebootRequired
                        ? "\n\nIf CPU remains N/A, further sensor permissions may be needed."
                        : ""),
                    "LegionShell CPU sensor access", MessageBoxButtons.OK,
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
                    "LegionShell CPU sensor access",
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
                "CPU temperature is unavailable through the current sensor backend.\n\n" +
                "Run only the temperature monitor as administrator to try direct hardware access? Windows " +
                "will request UAC approval. LegionShell and Explorer remain " +
                "non-administrator processes.\n\n" +
                "You will need to approve this again after signing in. " +
                "Choosing No keeps GPU monitoring running.",
                "LegionShell CPU temperature permissions",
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
                // This is a WinExe. It creates tray icons without showing a
                // form at startup; SW_HIDE can suppress later user-opened forms.
                WindowStyle = ProcessWindowStyle.Normal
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
                    "LegionShell CPU temperature permissions",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            elevationPromptOpen = false;
            if (!exiting)
                elevateReaderItem.Enabled = true;
        }
    }

    private void RefreshServiceMenu()
    {
        serviceItem.Text = SensorServiceSetup.Installed ? "Uninstall Sensor Service..." : "Install Sensor Service...";
        serviceItem.Enabled = !configuringService;
    }

    private async Task ConfigureServiceAsync()
    {
        if (configuringService || exiting) return;
        configuringService = true;
        try
        {
            const string title = "LegionShell Sensor Service";
            if (!SensorServiceSetup.Supported)
            {
                MessageBox.Show("The service requires the default LegionShell installation in Program Files.", title);
                return;
            }
            bool install = !SensorServiceSetup.Installed;
            string prompt = install
                ? "Install the sensor service for all users? It runs as Local System only while monitoring is active. PawnIO setup is separate."
                : "Remove the sensor service for all users? Local monitoring will resume. Some CPU readings may require administrator access.";
            if (MessageBox.Show(prompt, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            using var setup = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = true, Verb = "runas",
                Arguments = install ? "--install-sensor-service" : "--uninstall-sensor-service"
            }) ?? throw new InvalidOperationException("Could not start service setup.");
            await setup.WaitForExitAsync();
            if (setup.ExitCode != 0) throw new InvalidOperationException($"Service setup returned {setup.ExitCode}.");
            if (!exiting)
            {
                Interlocked.Exchange(ref resetBackendRequested, 1);
                settingsChanged.Set();
            }
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223) { }
        catch (Exception error) { MessageBox.Show(error.Message, "LegionShell Sensor Service"); }
        finally
        {
            configuringService = false;
            if (!exiting) RefreshServiceMenu();
        }
    }

    private void ReadSensors()
    {
        Computer? computer = null;
        int activeGroups = 0, previousMask = 0;
        SensorSnapshot raw = SensorSnapshot.Unavailable;
        bool firstPoll = true, firstReading = true;
        var localRetry = new SensorRetry();
        var recovery = new SensorRecovery();
        long nextCpuDiagnostic = 0;
        long nextGpuDiagnostic = 0;
        int cpuNoReadingCount = 0;
        using var service = new SensorServiceClient();
        var source = new SensorSourcePolicy(isElevated);
        bool serviceActive = false;
        var library = typeof(Computer).Assembly;
        var libraryVersion = System.Reflection.CustomAttributeExtensions
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(library)
            ?.InformationalVersion ?? library.GetName().Version?.ToString() ?? "unknown";
        TemperatureDiagnostics.Log($"Hardware sensor library: {libraryVersion}.");
        TemperatureDiagnostics.Log(isElevated
            ? "Sensor selection: elevated direct hardware access first."
            : "Sensor selection: on-demand sensor service first.");
        var polling = new AdaptiveTemperaturePolling();
        var sampler = new IndicatorSampler();
        bool previousGaming = false;
        using var widgets = new WidgetFeed();
        WaitHandle[] waits = { stop.Token.WaitHandle, settingsChanged };

        void CloseLocal()
        {
            if (computer != null)
                try { computer.Close(); } catch { }
            computer = null;
            activeGroups = 0;
        }

        void AllowServiceFallback()
        {
            if (source.DirectFailed())
                TemperatureDiagnostics.Log("Elevated local backend failed; allowing sensor service fallback.");
        }

        try
        {
            while (!stop.IsCancellationRequested)
            {
                var options = settings;
                if (Interlocked.Exchange(ref resetBackendRequested, 0) != 0)
                {
                    service.Reset();
                    source.Reset();
                    serviceActive = false;
                    nextCpuDiagnostic = nextGpuDiagnostic = 0;
                    CloseLocal();
                    raw = SensorSnapshot.Unavailable;
                    previousMask = 0;
                    localRetry.Reset();
                    recovery = new SensorRecovery();
                    polling.Reset();
                    sampler.Reset();
                }

                bool historyDemand = historyPollingDemand;
                bool gaming = options.GamingLowResource && !options.Notify && !historyDemand &&
                    IndicatorSampler.HasGamingMetrics(options.Indicators) && FullscreenActivity.IsActive();
                if (gaming != previousGaming) { sampler.Reset(); previousGaming = gaming; }

                // Eligibility is frozen before doing any driver I/O. If a
                // different deadline passes during a slow read, its next
                // iteration obtains fresh data instead of publishing old data.
                long dueAt = Environment.TickCount64;
                int requestedMask = Indicator.Mask(options.Indicators);
                int requestedGroups = requestedMask & 7;
                if (requestedMask != previousMask)
                {
                    if (requestedGroups == 0)
                    {
                        service.Reset();
                        source.Reset();
                        serviceActive = false;
                        localRetry.Reset();
                    }
                    if (activeGroups != requestedGroups) CloseLocal();
                    // Changing temperature-only/expanded mode does not unload
                    // the same driver groups. Never retain readings for a
                    // newly enabled or disabled sensor across that transition.
                    raw = SensorSnapshot.Unavailable;
                    nextCpuDiagnostic = nextGpuDiagnostic = 0;
                    sampler.Reset();
                    polling.Reset();
                    previousMask = requestedMask;
                }

                int temperatureMask = (options.Indicators[0].Active ? 1 : 0) |
                                      (options.Indicators[1].Active ? 2 : 0);
                bool temperatureDue = sampler.IsDue(0, options.Indicators, dueAt) ||
                                      sampler.IsDue(1, options.Indicators, dueAt);
                int groups = sampler.DueHardware(options.Indicators, dueAt);
                // The existing joint adaptive-temperature policy must see
                // fresh readings from BOTH active temperature channels.
                if (temperatureDue) groups |= temperatureMask;
                if (requestedGroups != 0 && (localRetry.ProbeDue(dueAt) || service.ProbeDue(dueAt)))
                    groups |= requestedGroups;

                if (groups != 0)
                {
                    SensorSnapshot next = SensorSnapshot.Unavailable;
                    bool remote = source.UseService && service.TryRead(requestedMask, stop.Token, out next);
                    if (stop.IsCancellationRequested) break;
                    if (remote)
                    {
                        if (!serviceActive)
                        {
                            serviceActive = true;
                            polling.Reset();
                            nextCpuDiagnostic = nextGpuDiagnostic = 0;
                            TemperatureDiagnostics.Log("Using on-demand sensor service (LegionShellSensors).");
                        }
                        CloseLocal();
                        raw = next;
                        localRetry.Reset();
                        cpuNoReadingCount = options.ShowCpu && !next.Cpu.HasValue
                            ? Math.Min(cpuNoReadingCount + 1, 3) : 0;
                        Volatile.Write(ref missingCpuReadings, cpuNoReadingCount);
                        long sampledAt = Environment.TickCount64;
                        if ((temperatureMask & 1) != 0 && !next.Cpu.HasValue && sampledAt >= nextCpuDiagnostic)
                        {
                            TemperatureDiagnostics.Log("CPU N/A: sensor service returned no temperature. " +
                                $"GPU reading available={next.Gpu.HasValue}, elevated helper={isElevated}.");
                            if (nextCpuDiagnostic == 0)
                                TemperatureDiagnostics.Log(PawnIoDriverSetup.DescribeInstallation());
                            nextCpuDiagnostic = sampledAt + 60000;
                        }
                        if ((temperatureMask & 2) != 0 && !next.Gpu.HasValue && sampledAt >= nextGpuDiagnostic)
                        {
                            TemperatureDiagnostics.Log("GPU N/A: sensor service returned no temperature.");
                            nextGpuDiagnostic = sampledAt + 60000;
                        }
                    }
                    else
                    {
                        if (serviceActive)
                        {
                            serviceActive = false;
                            nextCpuDiagnostic = nextGpuDiagnostic = 0;
                            polling.Reset();
                        }
                        if (computer == null && localRetry.Ready(Environment.TickCount64))
                        {
                            var candidate = new Computer
                            {
                                IsCpuEnabled = (requestedGroups & 1) != 0,
                                IsGpuEnabled = (requestedGroups & 2) != 0,
                                IsStorageEnabled = (requestedGroups & 4) != 0
                            };
                            try
                            {
                                candidate.Open();
                                computer = candidate;
                                activeGroups = requestedGroups;
                                recovery = new SensorRecovery();
                                // A newly opened backend has no valid cache.
                                raw = SensorSnapshot.Unavailable;
                                polling.Reset();
                                groups = requestedGroups;
                                TemperatureDiagnostics.Log(
                                    $"LibreHardwareMonitor sensor backend opened (elevated={isElevated}, groups={requestedGroups}).");
                            }
                            catch (Exception error)
                            {
                                TemperatureDiagnostics.Log("Sensor access unavailable: " + error.GetType().Name);
                                AllowServiceFallback();
                                try { candidate.Close(); } catch { }
                                raw = SensorSnapshot.Unavailable;
                                polling.Reset();
                                localRetry.Failed(Environment.TickCount64);
                            }
                        }

                        if (computer != null)
                        {
                            try
                            {
                                // For the local backend refresh only due groups;
                                // the existing pipe protocol still requests all
                                // configured hardware at each actual remote read.
                                next = recovery.Read(computer, requestedMask >= 128, groups);
                                raw = raw.MergeGroups(next, groups, requestedMask);
                                localRetry.Reset();
                                if ((groups & 1) != 0)
                                {
                                    cpuNoReadingCount = options.ShowCpu && !next.Cpu.HasValue
                                        ? Math.Min(cpuNoReadingCount + 1, 3) : 0;
                                    Volatile.Write(ref missingCpuReadings, cpuNoReadingCount);
                                    if ((temperatureMask & 1) != 0 && !next.Cpu.HasValue &&
                                        Environment.TickCount64 >= nextCpuDiagnostic)
                                    {
                                        TemperatureDiagnostics.Log(
                                            "CPU N/A: " + SensorReader.DescribeMissingCpu(computer));
                                        if (nextCpuDiagnostic == 0)
                                            TemperatureDiagnostics.Log(PawnIoDriverSetup.DescribeInstallation());
                                        nextCpuDiagnostic = Environment.TickCount64 + 60000;
                                    }
                                }
                                if ((groups & temperatureMask & 2) != 0 && !next.Gpu.HasValue &&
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
                                AllowServiceFallback();
                                CloseLocal();
                                raw = SensorSnapshot.Unavailable;
                                polling.Reset();
                                localRetry.Failed(Environment.TickCount64);
                            }
                        }
                        else
                        {
                            // Do not substitute a stale remote sample after
                            // a failed or disconnected sensor backend.
                            raw = SensorSnapshot.Unavailable;
                            polling.Reset();
                        }
                    }

                    if (firstPoll)
                    {
                        ProfileStartup("first-poll");
                        firstPoll = false;
                    }
                    if (firstReading && (raw.Cpu.HasValue || raw.Gpu.HasValue))
                    {
                        ProfileStartup("first-reading");
                        firstReading = false;
                    }
                }
                else if (requestedGroups == 0)
                {
                    cpuNoReadingCount = 0;
                    Volatile.Write(ref missingCpuReadings, 0);
                }

                long now = Environment.TickCount64;
                // Do not count cached temperatures as additional stability
                // samples when only RAM, traffic or another metric is due.
                int adaptiveDelay = temperatureDue
                    ? polling.NextDelay(options.RefreshSeconds, options.AdaptivePolling,
                        historyDemand, temperatureMask, options.WarningThreshold, raw.Cpu, raw.Gpu, now)
                    : Timeout.Infinite;
                var published = sampler.Publish(options, raw, now, adaptiveDelay, out int delay, gaming, dueAt);
                delay = service.LimitDelay(localRetry.LimitDelay(delay, now), now);
                widgets.Publish(options.Indicators, published, now);
                Volatile.Write(ref latest, published);
                QueueDisplayRefresh();
                int wake = WaitHandle.WaitAny(waits, delay);
                if (wake == 0) break;
                if (wake == 1) { polling.Reset(); sampler.Reset(); } // settings, viewer, or driver change
            }
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Sensor worker stopped: " + error);
        }
        finally
        {
            CloseLocal();
        }
    }

    // An explicit recovery command on the still-visible GPU tray icon:
    // re-enable CPU visibility if the user setting became disabled, then
    // re-register both icons. Do not elevate, restart Explorer, or invent a
    // sensor temperature when driver access is unavailable.
    private void RestoreCpuIcon()
    {
        if (exiting) return;
        if (!verifyIconsOnly)
            MonitorOptions.Save("TempShowCpu", 1);
        RefreshTrayIcons();
        TemperatureDiagnostics.Log(
            "Restore CPU icon requested. Actual Windows taskbar placement remains user-controlled.");
    }

    // Re-register icons if the Windows notification area loses one of its
    // records across an Explorer restart or an in-place MSI upgrade. Does
    // not alter the user's CPU/GPU preferences or reset sensor access.
    private void RefreshTrayIcons()
    {
        if (exiting) return;
        cpuIcon.Visible = false;
        gpuIcon.Visible = false;
        foreach (var icon in additional) icon?.Dispose();
        Array.Clear(additional);
        cpuState = gpuState = null;
        cpuTooltip = gpuTooltip = null;
        UpdateDisplay();
        TemperatureDiagnostics.Log(
            $"Manual tray refresh: enabled={settings.Enabled}, CPU requested={settings.ShowCpu}, " +
            $"GPU requested={settings.ShowGpu}, CPU icon visible={cpuIcon.Visible}, " +
            $"GPU icon visible={gpuIcon.Visible}. Windows may still hide icons in overflow.");
    }

    // Runs under an STA thread without hardware drivers or a WinForms message
    // pump. It verifies the app still registers two independent visible icons
    // when both are enabled, including when the CPU value is unavailable.
    internal bool VerifyTrayIconRecovery()
    {
        static int InkHeight(string text, int size)
        {
            using var icon = MakeIcon(text, Color.White, size);
            using var image = icon.ToBitmap();
            int top = image.Height, bottom = -1;
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                {
                    Color pixel = image.GetPixel(x,y);
                    if (pixel.A < 64 || pixel.R < 64) continue;
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            return bottom - top + 1;
        }
        foreach (int size in new[] { 16, 20, 24, 32 })
        {
            int standard = InkHeight("30", size);
            if (standard <= 0) return false;
            foreach (string label in new[] { "3%", "57%", "100%", "285W" })
                if (Math.Abs(InkHeight(label, size) - standard) > 2) return false;
        }
        bool BothVisible() => cpuIcon.Visible && gpuIcon.Visible &&
            cpuState.HasValue && gpuState.HasValue;
        if (!BothVisible() || indicatorMenu.DropDownItems.Count != Indicator.Defaults.Length ||
            additional.Any(x => x != null)) return false;
        for (int i = 2; i < Indicator.Defaults.Length; i++)
        {
            using var extra = new ExtraIcon(menu, Indicator.Defaults[i].Name, () => { });
            var d = Indicator.Defaults[i];
            if (IndicatorText(d, null) != "--" ||
                (i is 2 or 3 or 4 or 5 && IndicatorText(d, 100) != "100%") ||
                (i is 6 or 7 && IndicatorText(d, 285) != "285W")) return false;
            foreach (int pixels in new[] { 16, 20, 24, 32 })
                extra.Paint(d, d.Unit == "W" ? 285 : 100, pixels, true);
            extra.Paint(Indicator.Defaults[i], 57, 16, true);
            if (!extra.Tray.Visible || !extra.Tray.Text.Contains("57")) return false;
            extra.Paint(Indicator.Defaults[i], null, 16, true);
            if (!extra.Tray.Text.Contains("N/A")) return false;
        }
        var command = MenuCommands
            .FirstOrDefault(item => item.Text == "Refresh temperature tray icons");
        var restore = MenuCommands
            .FirstOrDefault(item => item.Text == "Restore missing CPU icon");
        if (command == null || restore == null)
            return false;
        command.PerformClick();
        if (!BothVisible())
            return false;
        restore.PerformClick();
        // The first-visible registration must be separate and stable for
        // Windows Settings -> Personalization -> Taskbar. The later changing
        // hover tooltip must continue to identify the same device.
        return BothVisible() &&
            initialCpuTrayName == CpuTrayName &&
            initialGpuTrayName == GpuTrayName &&
            cpuIcon.Text.StartsWith(CpuTrayName, StringComparison.Ordinal) &&
            gpuIcon.Text.StartsWith(GpuTrayName, StringComparison.Ordinal) &&
            cpuIcon.Text.Contains("N/A", StringComparison.Ordinal) &&
            gpuIcon.Text.Contains("N/A", StringComparison.Ordinal);
    }

    private void UpdateDisplay(bool forceSettings = true)
    {
        if (exiting) return;
        // Publish a complete snapshot before waking the worker, including
        // changes made outside this process while both sensors are disabled.
        var previous = settings;
        if (verifyIconsOnly)
            settings = new MonitorOptions();
        else
        {
            optionsWatcher ??= new MonitorSettingsWatcher(notify: QueueDisplayRefresh);
            if (optionsWatcher.NeedsReload(forceSettings))
                settings = MonitorOptions.Load();
        }
        if (!previous.Indicators.SequenceEqual(settings.Indicators) || previous.Enabled != settings.Enabled || previous.ShowCpu != settings.ShowCpu ||
            previous.ShowGpu != settings.ShowGpu || previous.RefreshSeconds != settings.RefreshSeconds ||
            previous.AdaptivePolling != settings.AdaptivePolling || previous.WarningThreshold != settings.WarningThreshold ||
            previous.GamingLowResource != settings.GamingLowResource || previous.Notify != settings.Notify)
            settingsChanged.Set();
        enabledItem.Text = settings.Enabled ? "Disable Hardware Monitor" : "Enable Hardware Monitor";
        cpuItem.Checked = settings.ShowCpu;
        gpuItem.Checked = settings.ShowGpu;
        adaptiveItem.Checked = settings.AdaptivePolling;
        cpuItem.Enabled = settings.Enabled;
        gpuItem.Enabled = settings.Enabled;
        adaptiveItem.Enabled = settings.Enabled;
        UpdateHistoryPollingDemand();
        pawnIoItem.Enabled = !driverSetupRunning;
        elevateReaderItem.Visible = !isElevated;
        elevateReaderItem.Enabled = !elevationPromptOpen;

        historyWindow?.UpdateOptions(settings);
        var reading = Volatile.Read(ref latest);
        // Sensor access and icon rendering are separate: missing readings
        // display "--", never cause icons to disappear.
        int pixelSize = settings.Indicators.Any(x => x.Enabled) ? GetSmallIconSize() : 16;
        UpdateIcon(cpuIcon, ref ownedCpuIcon, ref cpuState, ref cpuTooltip,
            "CPU", reading.Cpu, reading.CpuName, settings.Enabled && settings.ShowCpu, pixelSize);
        UpdateIcon(gpuIcon, ref ownedGpuIcon, ref gpuState, ref gpuTooltip,
            "GPU", reading.Gpu, reading.GpuName, settings.Enabled && settings.ShowGpu, pixelSize);
        RefreshIndicators(reading, pixelSize);
    }

    private void UpdateIcon(NotifyIcon icon, ref Icon? ownedIcon, ref TrayIconState? previous,
        ref TrayTooltipState? previousTooltip,
        string kind, float? value, string sensorName, bool visible, int pixelSize)
    {
        if (!visible)
        {
            if (icon.Visible) icon.Visible = false;
            return;
        }

        int degrees = value is float temperature && float.IsFinite(temperature) &&
            temperature >= 0 && temperature <= 150
                ? (int)Math.Round(temperature) : -1;

        // Per-device colours apply only to the glyphs; the translucent
        // outline and fully transparent icon background stay unchanged.
        // Critical temperatures still take the existing warning colour.
        var indicator = settings.Indicators[kind == "CPU" ? 0 : 1];
        Color textColor = MonitorOptions.FromColorRef(indicator.Warn(value) ? indicator.Alert : indicator.ColorRef);
        var state = new TrayIconState(degrees, textColor.ToArgb(), pixelSize);
        if (state != previous)
        {
            Icon created;
            try
            {
                created = MakeIcon(degrees < 0 ? "--" : degrees.ToString(), textColor, pixelSize);
            }
            catch (Exception error)
            {
                // A bad font or GDI+ failure must not crash the sensor
                // helper or make both tray icons vanish after an upgrade.
                TemperatureDiagnostics.Log(
                    "Numeric tray icon render failed: " + error);
                created = (Icon)SystemIcons.Application.Clone();
            }

            icon.Icon = created;
            var old = ownedIcon;
            ownedIcon = created;
            previous = state;
            old?.Dispose();
        }

        string stableName = kind == "CPU" ? CpuTrayName : GpuTrayName;
        if (!icon.Visible)
        {
            // NotifyIcon sends NIM_ADD on the first Visible=true transition.
            // Set that ORIGINAL name first, so Windows 11 stores "CPU Temp"
            // and "GPU Temp" in its tray Settings rather than a dynamic
            // reading or an old installer rollback-filename fallback.
            icon.Text = stableName;
            if (kind == "CPU") initialCpuTrayName = icon.Text;
            else initialGpuTrayName = icon.Text;
            icon.Visible = true;
            previousTooltip = null;
        }

        // Only update the hover tooltip AFTER the shell has cached our
        // permanent display names. Keep the name at the start of all tips.
        var tooltip = new TrayTooltipState(degrees, settings.ShowTooltip, sensorName);
        if (tooltip == previousTooltip) return;
        previousTooltip = tooltip;
        var description = degrees < 0 ? "N/A" : degrees + "°C";
        string tip = settings.ShowTooltip
            ? stableName + ": " + description + " (" + sensorName + ")"
            : stableName;
        if (tip.Length > 120) tip = tip[..120];
        if (!string.Equals(icon.Text, tip, StringComparison.Ordinal)) icon.Text = tip;
    }

    private static int GetSmallIconSize()
    {
        // The Windows tray's small-icon pixel size changes with DPI.
        // Drawing at the actual size keeps numerals sharp at 100%-200% DPI.
        try
        {
            int size = GetSystemMetricsForDpi(49, GetDpiForSystem());
            if (size > 0)
                return Math.Clamp(size, 16, 64);
        }
        catch (EntryPointNotFoundException) { }

        int fallback = GetSystemMetrics(49);
        return fallback > 0 ? Math.Clamp(fallback, 16, 64) : 16;
    }

    private static Icon MakeIcon(string digits, Color foreground, int size)
    {
        // GDI+ renders alpha-transparent text only: no square, bezel or
        // background. Stroke the glyphs so aqua/gold remains legible on
        // both light and dark Windows taskbars.
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var font = new Font("Consolas", 24f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        using (var glyphs = new GraphicsPath())
        using (var ink = new SolidBrush(foreground))
        {
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            format.FormatFlags |= StringFormatFlags.NoWrap;

            glyphs.AddString(digits, font.FontFamily, (int)font.Style,
                font.Size, new PointF(0, 0), format);
            RectangleF bounds = glyphs.GetBounds();
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                // Use the same two-digit reference height for temperatures,
                // percentages and watts. Only narrow wider labels horizontally.
                bool unit = digits.EndsWith('%') || digits.EndsWith('W');
                using var reference = new GraphicsPath();
                reference.AddString(unit || digits.Length <= 2 ? "00" : "000",
                    font.FontFamily, (int)font.Style, font.Size,
                    new PointF(0, 0), format);
                RectangleF referenceBounds = reference.GetBounds();

                float padding = Math.Max(0.5f, size * 0.035f);
                float scale = Math.Min(
                    (size - 2 * padding) / Math.Max(bounds.Width, referenceBounds.Width),
                    (size - 2 * padding) / Math.Max(bounds.Height, referenceBounds.Height));
                float scaleY = unit ? Math.Min(
                    (size - 2 * padding) / referenceBounds.Width,
                    (size - 2 * padding) / Math.Max(referenceBounds.Height, bounds.Height)) : scale;
                float x = (size - bounds.Width * scale) / 2f - bounds.X * scale;
                float y = (size - bounds.Height * scaleY) / 2f - bounds.Y * scaleY;

                graphics.TranslateTransform(x, y);
                graphics.ScaleTransform(scale, scaleY);
                using var outline = new Pen(Color.FromArgb(220, 0, 0, 0),
                    0.75f / Math.Max(scale, 0.01f)) { LineJoin = LineJoin.Round };
                graphics.DrawPath(outline, glyphs);
                graphics.FillPath(ink, glyphs);
            }
        }

        IntPtr nativeIcon = bitmap.GetHicon();
        try
        {
            using var handle = Icon.FromHandle(nativeIcon);
            return (Icon)handle.Clone();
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
            optionsWatcher?.Dispose();
            elevationHandoffWait?.Unregister(null);
            parentProcess?.Dispose();
            foreach (var request in widgetRequests)
            {
                request.Wait.Unregister(null);
                request.Signal.Dispose();
            }
            widgetRequests.Clear();
            systemInfoShowWait?.Unregister(null);
            systemInfoShowEvent?.Dispose();
            trayShutdownWait?.Unregister(null);
            trayShutdownEvent?.Dispose();
            systemInfoDispatcher.Dispose();
            historyActivation.Stop();
            historyActivation.Dispose();
            historyWindow?.Dispose();
            historyWindow = null;
            SystemInformationForm.CloseWithTray();
            cpuIcon.Visible = false;
            gpuIcon.Visible = false;
            foreach (var extra in additional) extra?.Dispose();
            cpuIcon.Dispose();
            gpuIcon.Dispose();
            ownedCpuIcon?.Dispose();
            ownedGpuIcon?.Dispose();
            menu.Dispose();
            elevationHandoff?.Dispose();
            // The background worker owns the sensor driver. It is marked
            // background so it cannot hold up shutdown if the driver stalls.
        }
        base.ExitThreadCore();
    }
}
