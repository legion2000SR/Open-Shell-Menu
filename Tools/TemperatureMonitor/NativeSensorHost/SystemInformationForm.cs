using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Management;
using System.Windows.Forms;

// On-demand, read-only hardware inventory. Never runs on Explorer/StartMenu
// threads or in the normal temperature polling loop.
internal sealed class SystemInformationForm : Form
{
    private readonly Icon windowIcon;
    private readonly Font detailFont = new("Segoe UI", 10F, FontStyle.Regular);
    private readonly Font emphasisFont = new("Segoe UI", 10F, FontStyle.Bold);
    private static SystemInformationForm? current;
    private static System.Windows.Forms.Timer? deferredShow;
    private static readonly string HelperBuild =
        typeof(SystemInformationForm).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? "unknown-build";
    // Use ordinary managed panels and buttons instead of a native tab HWND.
    // Native tab chrome remains light even with owner-drawn tab labels.
    private readonly Panel pages = new() { Dock = DockStyle.Fill };
    private readonly TableLayoutPanel navigation = new() { Dock = DockStyle.Top, Height = 42, RowCount = 1, ColumnCount = 8, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly List<Panel> sections = new();
    private readonly List<Button> navigationButtons = new();
    private readonly Dictionary<ListView, Panel> darkHeaders = new();
    private Panel? selectedPage;
    private static readonly Color Canvas = Color.FromArgb(18, 19, 23);
    private static readonly Color Surface = Color.FromArgb(29, 31, 36);
    private static readonly Color Ink = Color.FromArgb(239, 241, 245);
    private static readonly Color Muted = Color.FromArgb(178, 184, 195);
    private Color Accent = MonitorOptions.VisibleAccent(MonitorOptions.ReadAccent(), false);
    private Color Selection => MonitorOptions.Mix(Canvas, Accent, 20);

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (!dark || IsDisposed) return;
        var next = MonitorOptions.VisibleAccent(MonitorOptions.ReadAccent(), false);
        if (next == Accent) return;
        Accent = next;
        foreach (Button button in new[] { close, refresh, copy })
            button.FlatAppearance.MouseOverBackColor = Selection;
        for (int i = 0; i < navigationButtons.Count; i++)
        {
            var button = navigationButtons[i];
            button.FlatAppearance.MouseOverBackColor = MonitorOptions.Mix(Canvas, Accent, 12);
            button.FlatAppearance.MouseDownBackColor = Selection;
            button.BackColor = ReferenceEquals(selectedPage, sections[i]) ? Selection : Canvas;
        }
        Invalidate(true);
    }
    private readonly bool dark = !SystemInformation.HighContrast;
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? app, string? id);

    private void SelectSection(int index)
    {
        if (index < 0 || index >= sections.Count) return;
        selectedPage = sections[index];
        for (int i = 0; i < sections.Count; i++)
        {
            bool active = i == index;
            sections[i].Visible = active;
            Button button = navigationButtons[i];
            button.BackColor = dark ? (active ? Selection : Canvas) :
                (active ? SystemColors.Highlight : SystemColors.Control);
            button.ForeColor = dark ? (active ? Color.White : Muted) :
                (active ? SystemColors.HighlightText : SystemColors.ControlText);
            button.AccessibleDescription = active ? "Selected section" : "Select section";
            button.Invalidate();
        }
        selectedPage.BringToFront();
        FitSelectedTab();
    }

    private void ApplyDarkStyle()
    {
        BackColor = Canvas;
        ForeColor = Ink;
        status.ForeColor = Muted;
        navigation.BackColor = Canvas;
        pages.BackColor = Surface;
        HandleCreated += (_, _) =>
        {
            int enabled = 1;
            DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int));
        };
        foreach (Button button in new[] { close, refresh, copy })
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Surface;
            button.ForeColor = Ink;
            button.FlatAppearance.BorderColor = Color.FromArgb(72, 72, 78);
            button.FlatAppearance.MouseOverBackColor = Selection;
        }
    }

    private void StyleList(ListView list)
    {
        list.BackColor = Surface;
        list.ForeColor = Ink;
        list.Font = detailFont;
        list.BorderStyle = BorderStyle.None;
        list.GridLines = false;
        list.OwnerDraw = true;
        list.HeaderStyle = ColumnHeaderStyle.None;
        list.HandleCreated += (_, _) => SetWindowTheme(list.Handle, "DarkMode_Explorer", null);
        list.DrawItem += (_, e) => { if (list.View != View.Details) e.DrawDefault = true; };
        list.DrawSubItem += (_, e) =>
        {
            bool selected = e.Item?.Selected == true;
            // Hardware model rows act as visual section headers, particularly
            // when the graphics tab contains both an iGPU and a discrete GPU.
            bool heading = e.Item?.Tag is true;
            using var brush = new SolidBrush(selected ? MonitorOptions.Mix(Surface, Accent, 25) :
                heading ? MonitorOptions.Mix(Surface, Accent, 14) :
                (e.ItemIndex % 2 == 0 ? Surface : Color.FromArgb(26, 28, 33)));
            e.Graphics.FillRectangle(brush, e.Bounds);
            if (heading && e.ColumnIndex == 0)
            {
                using var marker = new SolidBrush(Accent);
                e.Graphics.FillRectangle(marker, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
            }
            TextRenderer.DrawText(e.Graphics, e.SubItem?.Text ?? "", heading ? emphasisFont : list.Font,
                Rectangle.Inflate(e.Bounds, -9, 0), heading || selected || e.ColumnIndex != 0 ? Ink : Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }
    private readonly Label status = new()
    {
        Dock = DockStyle.Bottom,
        Height = 30,
        TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
        Padding = new Padding(10, 0, 0, 0),
        Text = "Preparing system overview..."
    };
    private readonly Button close = new() { Text = "Close", Width = 92, DialogResult = DialogResult.Cancel };
    private readonly Button refresh = new() { Text = "Refresh", Width = 92 };
    private readonly Button copy = new() { Text = "Copy tab", Width = 115 };
    private CancellationTokenSource? request;
    private bool collecting;
    private bool manuallySized;
    private System.Windows.Forms.Timer? activationRetry;
    private int activationAttempts;

    internal sealed record Entry(string Category, string Property, string Value,
        string? DeviceGroup = null, string? DeviceKey = null);
    private const int ProbeTimeoutSeconds = 4;
    private const int MaxConcurrentProbes = 3;
    private static readonly string[] ProbeCategories =
    {
        "Windows", "Processor", "Graphics", "Motherboard", "Motherboard",
        "Memory", "Storage", "Storage", "Network", "Overview", "Processor", "Graphics", "Graphics", "Graphics", "Memory", "Memory"
    };

    internal SystemInformationForm()
    {
        Text = "System Information - LegionShell";
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true; // Visible and Alt+Tab accessible, like a normal desktop window.
        // Start compact. The selected tab can grow (within screen limits)
        // to fit its rows, but a user's manual resize is always respected.
        MinimumSize = new Size(650, 330);
        Size = new Size(800, 470);
        if (dark) Font = detailFont;
        if (dark) ApplyDarkStyle();

        windowIcon = LegionShellWindowIcon.Create();
        Icon = windowIcon;
        ShowIcon = true;
        ControlBox = true;
        MinimizeBox = true;
        MaximizeBox = true;
        KeyPreview = true;
        CancelButton = close; // Escape closes this window, not the tray monitor.
        ResizeEnd += (_, _) =>
        {
            if (Visible && WindowState == FormWindowState.Normal)
                manuallySized = true;
        };


        var bottom = new FlowLayoutPanel()
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(10, 5, 10, 5)
        };
        if (dark) bottom.BackColor = Canvas;
        foreach (var button in new[] { close, refresh, copy }) button.Height = 32;
        bottom.Controls.Add(close);
        bottom.Controls.Add(refresh);
        bottom.Controls.Add(copy);
        Controls.Add(pages);
        Controls.Add(navigation);
        Controls.Add(status);
        Controls.Add(bottom);
        close.Click += (_, _) => Close();
        refresh.Click += async (_, _) => await ReloadAsync();
        copy.Click += (_, _) => CopySelectedTab();

        foreach (string section in new[]
        {
            "Overview", "Processor", "Graphics", "Memory", "Motherboard",
            "Storage", "Windows", "Network"
        })
        {
            var page = new Panel { Text = section, Dock = DockStyle.Fill, Visible = false, Padding = new Padding(12, 10, 12, 10) };
            var list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                ShowItemToolTips = true
            };
            if (dark) { page.BackColor = Surface; page.ForeColor = Ink; StyleList(list); }
            list.Columns.Add("Property", 175);
            list.Columns.Add("Value", 350);
            page.Controls.Add(list);
            if (dark)
            {
                var header = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = Canvas };
                header.Paint += (_, e) =>
                {
                    int split = list.Columns[0].Width;
                    TextRenderer.DrawText(e.Graphics, "Property", emphasisFont,
                        new Rectangle(9, 0, Math.Max(0, split - 18), header.Height), Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(e.Graphics, "Value", emphasisFont,
                        new Rectangle(split + 9, 0, Math.Max(0, header.Width - split - 18), header.Height), Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                };
                page.Controls.Add(header);
                darkHeaders.Add(list, header);
                list.SizeChanged += (_, _) => FillValueColumn(list);
            }
            int index = sections.Count;
            sections.Add(page);
            pages.Controls.Add(page);
            var tab = new Button
            {
                Text = section, Dock = DockStyle.Fill, Margin = Padding.Empty,
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                AutoEllipsis = false, AccessibleName = section,
                TextAlign = ContentAlignment.MiddleCenter, Padding = Padding.Empty
            };
            tab.FlatAppearance.BorderSize = 0;
            if (dark)
            {
                tab.FlatAppearance.MouseOverBackColor = MonitorOptions.Mix(Canvas, Accent, 12);
                tab.FlatAppearance.MouseDownBackColor = Selection;
                tab.Paint += (_, e) =>
                {
                    if (ReferenceEquals(selectedPage, page))
                    {
                        using var marker = new SolidBrush(Accent);
                        e.Graphics.FillRectangle(marker, 0, tab.Height - 3, tab.Width, 3);
                    }
                };
            }
            tab.Click += (_, _) => SelectSection(index);
            navigationButtons.Add(tab);
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, TextRenderer.MeasureText(section, tab.Font).Width + 12));
            navigation.Controls.Add(tab, index, 0);
        }
        navigation.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        int minWidth = navigation.ColumnStyles.Cast<ColumnStyle>().Sum(style => (int)style.Width);
        MinimumSize = new Size(Math.Max(MinimumSize.Width, minWidth + Width - ClientSize.Width), MinimumSize.Height);
        SelectSection(0);
        // First-show activation must happen AFTER the context menu closes.
        // Merely posting BeginInvoke can run before the shell/notify menu has
        // finished restoring focus, leaving the new form behind Explorer.
        // This is an extra visibility guard for the standalone shortcut too.
        Shown += (_, _) => BeginInvoke((Action)(() =>
        {
            if (IsDisposed || !Visible)
                return;
            ActivateForUserRequest();
            ScheduleActivationRetry();
        }));
        Shown += async (_, _) =>
        {
            FitSelectedTab();
            await ReloadAsync();
        };
        FormClosed += (_, _) =>
        {
            activationRetry?.Stop();
            activationRetry?.Dispose();
            activationRetry = null;
            request?.Cancel();
            request?.Dispose();
            request = null;
            if (ReferenceEquals(current, this))
                current = null;
        };
    }

    protected override void Dispose(bool disposing)
    {
        try { base.Dispose(disposing); }
        finally { if (disposing) { windowIcon?.Dispose(); emphasisFont.Dispose(); detailFont.Dispose(); } }
    }

    // Construct the viewer only for an explicit request. The first visible
    // Show starts the bounded hardware scan.
    private static void EnsureViewer()
    {
        if (current != null && !current.IsDisposed)
            return;

        var viewer = new SystemInformationForm();
        viewer.RenderEntries(CollectBaseline());
        _ = viewer.Handle; // Allow asynchronous UI dispatch before first Show.
        current = viewer;
        TemperatureDiagnostics.Log("Created System Information window on demand.");
    }

    // ToolStrip item clicks happen while its context menu can still own
    // foreground activation. BeginInvoke alone is NOT enough: it can run
    // before WM_EXITMENULOOP. Use a short, one-shot UI-thread timer instead.
    // Repeated clicks coalesce into one real opening, not two windows.
    internal static void ShowAfterMenu()
    {
        EnsureViewer();
        deferredShow ??= new System.Windows.Forms.Timer { Interval = 100 };
        deferredShow.Tick -= DeferredShowTick;
        deferredShow.Tick += DeferredShowTick;
        deferredShow.Stop();
        deferredShow.Start();
    }

    private static void DeferredShowTick(object? sender, EventArgs e)
    {
        deferredShow?.Stop();
        ShowWindow();
    }

    internal static bool IsUninitialised => current == null;

    internal static void CloseWithTray()
    {
        deferredShow?.Stop();
        deferredShow?.Dispose();
        deferredShow = null;
        if (current != null && !current.IsDisposed)
            current.Close();
        current = null;
    }

    internal static void ShowWindow()
    {
        EnsureViewer();
        if (current == null || current.IsDisposed)
            return;

        // Show a real, independently visible top-level window. Restore it
        // before showing/focusing it, as TrayTemps does with its main form.
        // Keep the window on the taskbar instead of only showing a tray icon.
        current.WindowState = FormWindowState.Normal;
        if (!current.Visible)
            current.Show();
        current.FitSelectedTab();
        current.ActivateForUserRequest();
        current.ScheduleActivationRetry();
    }

    // On Windows 11 the first request can arrive from Explorer/StartMenu or
    // from a tray ContextMenuStrip that *just* owned foreground focus.
    // Activate alone is advisory and may leave the window behind the menu.
    // Briefly raise it to the topmost Z-order and immediately restore normal
    // Z-order. It does not remain always-on-top and does not steal focus in
    // the background: this method is only called by explicit user actions.
    private void ActivateForUserRequest()
    {
        if (IsDisposed || !Visible)
            return;
        bool wasTopMost = TopMost;
        if (!wasTopMost)
            TopMost = true;
        try
        {
            BringToFront();
            Activate();
        }
        finally
        {
            if (!wasTopMost && !IsDisposed)
                TopMost = false;
        }
        TemperatureDiagnostics.Log("System Information activation: visible=" +
            Visible + ", focused=" + ContainsFocus + ", foreground=" +
            (Form.ActiveForm == this) + ", executable=" + Environment.ProcessPath);
    }

    // A context-menu owner can restore focus after our first Show/Activate.
    // Retry briefly only for an explicit open request, never during polling.
    private void ScheduleActivationRetry()
    {
        activationRetry ??= new System.Windows.Forms.Timer { Interval = 150 };
        activationRetry.Tick -= RetryActivation;
        activationRetry.Tick += RetryActivation;
        activationAttempts = 0;
        activationRetry.Stop();
        activationRetry.Start();
    }

    private void RetryActivation(object? sender, EventArgs e)
    {
        if (IsDisposed || !Visible || WindowState == FormWindowState.Minimized ||
            ContainsFocus || ++activationAttempts > 3)
        {
            activationRetry?.Stop();
            return;
        }
        ActivateForUserRequest();
    }

    // The selected tab determines a modest content-fitting size. Long paths
    // and hardware names are capped and remain available in row tooltips.
    // Do not silently undo a size the user has chosen by dragging the frame.
    private void FillValueColumn(ListView list)
    {
        if (list.Columns.Count < 2 || list.ClientSize.Width < 1) return;
        int width = Math.Max(1, list.ClientSize.Width - list.Columns[0].Width);
        if (list.Columns[1].Width != width) list.Columns[1].Width = width;
        if (darkHeaders.TryGetValue(list, out var header)) header.Invalidate();
    }

    private void FitSelectedTab()
    {
        var page = selectedPage;
        if (IsDisposed || page == null || page.Controls.Count == 0)
            return;
        if (page.Controls[0] is not ListView list || list.Columns.Count < 2)
            return;

        static int Measure(string text, System.Drawing.Font font) =>
            TextRenderer.MeasureText(text, font,
                new System.Drawing.Size(16384, 16384),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 22;
        int propertyWidth = Measure("Property", list.Font);
        int valueWidth = Measure("Value", list.Font);
        foreach (ListViewItem item in list.Items)
        {
            var font = dark && item.Tag is true ? emphasisFont : list.Font;
            propertyWidth = Math.Max(propertyWidth, Measure(item.Text, font));
            if (item.SubItems.Count > 1)
                valueWidth = Math.Max(valueWidth,
                    Measure(item.SubItems[1].Text, font));
        }
        propertyWidth = Math.Clamp(propertyWidth, 155, 290);
        valueWidth = Math.Clamp(valueWidth, 190, 510);
        list.Columns[0].Width = propertyWidth;
        if (dark) FillValueColumn(list);
        else list.Columns[1].Width = Math.Max(valueWidth, list.ClientSize.Width - propertyWidth);

        if (!Visible || !IsHandleCreated || manuallySized || collecting ||
            WindowState != FormWindowState.Normal ||
            list.ClientSize.Width < 100 || list.ClientSize.Height < 100)
            return;
        var screen = Screen.FromControl(this).WorkingArea;
        int chromeWidth = Math.Max(45, Width - list.ClientSize.Width);
        int chromeHeight = Math.Max(110, Height - list.ClientSize.Height);
        int desiredWidth = Math.Clamp(propertyWidth + valueWidth + chromeWidth + 18,
            MinimumSize.Width, Math.Max(MinimumSize.Width, Math.Min(920, screen.Width - 32)));
        int rows = Math.Clamp(list.Items.Count, 5, 15);
        int desiredHeight = Math.Clamp(rows * Math.Max(21, list.Font.Height + 6) +
            chromeHeight + 14, MinimumSize.Height,
            Math.Max(MinimumSize.Height, Math.Min(630, screen.Height - 32)));
        if (Math.Abs(Width - desiredWidth) > 8 ||
            Math.Abs(Height - desiredHeight) > 8)
            Size = new System.Drawing.Size(desiredWidth, desiredHeight);
        // Fit the entire compact window within the current monitor.
        Location = new System.Drawing.Point(
            Math.Clamp(Left, screen.Left, Math.Max(screen.Left, screen.Right - Width)),
            Math.Clamp(Top, screen.Top, Math.Max(screen.Top, screen.Bottom - Height)));
    }

    // Windows Management Instrumentation providers can block indefinitely in
    // ManagementObjectSearcher.Get(). A single Task.Run around the entire
    // inventory only hides the UI freeze; its awaited result never arrives.
    // Each WMI query now executes in a short-lived, independently killable
    // helper process, with a per-query deadline and concurrency limit.
    private async Task ReloadAsync()
    {
        if (collecting || IsDisposed)
            return;

        collecting = true;
        refresh.Enabled = false;
        request?.Cancel();
        request?.Dispose();
        request = new CancellationTokenSource();
        var token = request.Token;

        // Show useful information instantly, without waiting for WMI.
        var entries = CollectBaseline();
        entries.AddRange(HardwareReadings.Upgrade());
        RenderEntries(entries);
        status.Text = "System overview ready. Reading hardware details...";
        try
        {
            // The form may close while probe tasks are still unwinding. Do
            // not dispose this semaphore until those tasks have released it.
            var concurrency = new SemaphoreSlim(MaxConcurrentProbes);
            // Native CPU and DXGI inventory is usually quick. Prioritise
            // detailed processor/graphics information while other isolated
            // providers complete independently.
            var remaining = new[] { 10, 11, 1, 2, 12, 9, 13, 3, 4, 5, 15, 14, 0, 6, 7, 8 }
                .Select(index => ProbeWithLimitAsync(index, concurrency, token))
                .ToList();

            int completed = 0;
            while (remaining.Count > 0 && !token.IsCancellationRequested)
            {
                var completedTask = await Task.WhenAny(remaining);
                remaining.Remove(completedTask);
                var incoming = await completedTask;
                if (token.IsCancellationRequested || IsDisposed)
                    return;
                entries.AddRange(incoming);
                completed++;
                RenderEntries(entries);
                status.Text = $"Reading hardware: {completed}/{ProbeCategories.Length} sections checked...";
            }

            if (token.IsCancellationRequested || IsDisposed)
                return;

            int unavailable = entries.Count(e =>
                e.Property == "Information" &&
                (e.Value.StartsWith("Timed out", StringComparison.OrdinalIgnoreCase) ||
                 e.Value.StartsWith("Unavailable", StringComparison.OrdinalIgnoreCase)));
            status.Text = unavailable == 0
                ? "Hardware details loaded locally. No data is uploaded."
                : $"Finished. {unavailable} hardware queries unavailable/timed out; other details are shown.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("System information collection failed: " + error);
            if (!IsDisposed)
                status.Text = "Some hardware details could not be read. Available information is shown.";
        }
        finally
        {
            collecting = false;
            if (!IsDisposed)
            {
                refresh.Enabled = true;
                FitSelectedTab();
            }
        }
    }

    private static List<Entry> CollectBaseline() => new()
    {
        new("Overview", "Operating system", Environment.OSVersion.VersionString),
        new("Overview", "Architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()),
        new("Overview", "Logical processors", Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture)),
        new("Overview", "Installed .NET runtime", Environment.Version.ToString()),
        new("Overview", "L2K helper build", HelperBuild),
        new("Overview", "Running executable", Environment.ProcessPath ?? "unknown"),
        new("Windows", "OS version", Environment.OSVersion.VersionString),
        new("Windows", "Architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString())
    };

    // DXGI reports 64-bit VRAM and PCI IDs; WMI reports driver/display
    // settings. Join only unique PCI tuples (or unique identical names when
    // a tuple is missing), never pair devices by their enumeration order.
    private static List<Entry> MergeGraphicsEntries(IReadOnlyList<Entry> entries)
    {
        var output = entries.Where(e => e.Category != "Graphics" || e.DeviceGroup == null).ToList();
        var groups = entries.Where(e => e.Category == "Graphics" && e.DeviceGroup != null)
            .GroupBy(e => e.DeviceGroup!).Select(g => g.ToList()).ToList();
        var native = groups.Where(g => g[0].DeviceGroup!.StartsWith("DXGI:", StringComparison.Ordinal)).ToList();
        var windows = groups.Where(g => g[0].DeviceGroup!.StartsWith("WMI:", StringComparison.Ordinal)).ToList();
        var nvidia = groups.Where(g => g[0].DeviceGroup!.StartsWith("NVAPI:", StringComparison.Ordinal)).ToList();
        var nvidiaDetails = groups.Where(g => g[0].DeviceGroup!.StartsWith("NVDETAIL:", StringComparison.Ordinal)).ToList();
        // DXGI may have only a Basic Render Driver in an isolated session.
        // Keep that fallback separate when WMI has actual adapter records.
        if (windows.Count != 0)
            foreach (var renderer in native.Where(g => g.Any(e => e.Property == "Adapter type (DXGI)" &&
                e.Value == "Software renderer")).ToArray())
            {
                native.Remove(renderer);
                foreach (var row in renderer)
                    output.Add(new Entry("Graphics", row.Property == "Graphics adapter" ?
                        "Software renderer (DXGI)" : row.Property + " (software renderer)", row.Value));
            }
        var consumed = new HashSet<string>(StringComparer.Ordinal);

        static string? Name(List<Entry> group) => group.FirstOrDefault(e => e.Property == "Graphics adapter")?.Value;
        static bool Matches(List<Entry> a, List<Entry> b)
        {
            string? ka = a[0].DeviceKey, kb = b[0].DeviceKey;
            if (ka != null && kb != null) return string.Equals(ka, kb, StringComparison.OrdinalIgnoreCase);
            string? na = Name(a), nb = Name(b);
            return !string.IsNullOrWhiteSpace(na) && string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        int device = output.Count(e => e.Category == "Graphics" && e.Property == "Graphics adapter");
        void Append(List<Entry> group, List<Entry>? extra = null)
        {
            string suffix = ++device > 1 ? " (" + device + ")" : "";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            // Preserve the OS count for diagnosis if the independently
            // reported physical framebuffer is different.
            var nativeRows = group.ToList();
            string? groupId = group[0].DeviceGroup;
            string? luid = groupId != null && groupId.StartsWith("DXGI:", StringComparison.Ordinal) &&
                group[0].DeviceKey?.StartsWith("VEN_10DE&", StringComparison.OrdinalIgnoreCase) == true &&
                groupId.Length == "DXGI:".Length + 16 ? groupId.Substring("DXGI:".Length) : null;
            var physical = luid != null
                ? nvidia.Where(g => g[0].DeviceGroup == "NVAPI:" + luid)
                    .SelectMany(g => g).Where(e => e.Property == "Physical framebuffer (NVAPI)").ToList()
                : new List<Entry>();
            var vendorDetails = luid != null
                ? nvidiaDetails.Where(g => g[0].DeviceGroup == "NVDETAIL:" + luid)
                    .SelectMany(g => g).ToList() : new List<Entry>();
            int memoryIndex = nativeRows.FindIndex(e => e.Property == "Dedicated video memory");
            if (physical.Count == 1 && memoryIndex >= 0)
            {
                var prior = nativeRows[memoryIndex];
                nativeRows[memoryIndex] = prior with { Value = physical[0].Value };
                int sourceIndex = nativeRows.FindIndex(e => e.Property == "VRAM source");
                string priorSource = sourceIndex >= 0 ? nativeRows[sourceIndex].Value : "DXGI";
                var source = prior with { Property = "VRAM source", Value = "NVIDIA NVAPI (physical framebuffer)" };
                if (sourceIndex >= 0) nativeRows[sourceIndex] = source;
                else nativeRows.Insert(memoryIndex + 1, source);
                if (prior.Value != physical[0].Value)
                    nativeRows.Insert(memoryIndex + 2, prior with {
                        Property = priorSource.StartsWith("DXCore", StringComparison.Ordinal) ?
                            "Dedicated video memory (DXCore)" : "Dedicated video memory (DXGI)" });
            }
            if (memoryIndex < 0)
                nativeRows.Insert(Math.Min(1, nativeRows.Count),
                    new Entry("Graphics", "Dedicated video memory", "Unavailable (no matching native adapter)"));
            // Never borrow vendor metrics from an identical model or another
            // adapter. The LUID and vendor had to match above. Put static
            // specifications and the OS bus link near the top of each GPU.
            var all = nativeRows.Concat(vendorDetails).Concat(extra ?? new List<Entry>()).ToList();
            if (!all.Any(row => row.Property == "Video memory technology (WMI)"))
                all.Add(new Entry("Graphics", "Video memory technology (WMI)", "Not reported"));
            static int Order(string property) => property switch
            {
                "Graphics adapter" => 0, "GPU type" => 1, "GPU architecture (NVAPI)" => 2,
                "Dedicated video memory" => 3, "VRAM source" => 4,
                "Dedicated video memory (DXGI)" or "Dedicated video memory (DXCore)" => 5,
                "Video memory technology (WMI)" => 6, "Video memory bus width (NVAPI)" => 7,
                "GPU cores (NVAPI)" => 8, "GPU bus interface (NVAPI)" => 9,
                "PCIe link (current, Windows)" => 10, "PCIe link (device maximum, Windows)" => 11,
                "PCIe lanes (NVAPI snapshot)" => 12,
                "GPU clock (snapshot)" => 13, "GPU base clock (driver)" => 14, "GPU boost clock (driver)" => 15,
                "Video memory clock (snapshot, driver)" => 16, "Video engine clock (snapshot)" => 17,
                "Dedicated system memory" => 18, "Shared system memory limit" => 19, _ => 20
            };
            foreach (var row in all.OrderBy(row => Order(row.Property)))
                if (seen.Add(row.Property))
                    output.Add(new Entry("Graphics", row.Property + suffix, row.Value));
        }

        foreach (var adapter in native)
        {
            var candidates = windows.Where(w => Matches(adapter, w)).ToList();
            List<Entry>? matched = null;
            if (candidates.Count == 1 && native.Count(n => Matches(n, candidates[0])) == 1)
            {
                matched = candidates[0];
                consumed.Add(matched[0].DeviceGroup!);
            }
            Append(adapter, matched);
        }

        int uncertain = 0;
        foreach (var adapter in windows)
        {
            if (consumed.Contains(adapter[0].DeviceGroup!)) continue;
            if (!native.Any(n => Matches(n, adapter)))
            {
                // WMI may expose an additional adapter not visible to DXGI.
                Append(adapter);
                continue;
            }
            // Identical adapters can share PCI IDs and model names. Preserve
            // all Windows records without falsely attributing their details
            // or duplicating these physical GPUs in Overview.
            string suffix = " (Windows record " + (++uncertain) + ")";
            foreach (var row in adapter)
                output.Add(new Entry("Graphics",
                    (row.Property == "Graphics adapter" ? "Unmatched Windows adapter" : row.Property) + suffix, row.Value));
        }
        if (uncertain != 0)
            output.Add(new Entry("Graphics", "Driver attribution",
                "Identical or ambiguous adapters: Windows records are listed separately."));
        return output;
    }

    private static void AddFirmwareMemory(List<Entry> rows)
    {
        int index = 0;
        foreach (var device in new LibreHardwareMonitor.Hardware.SMBios().MemoryDevices ?? [])
        {
            if (index == 256) break;
            if (device.Size == 0) continue;
            ++index;
            string suffix = index == 1 ? "" : $" ({index})";
            void Add(string label, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    rows.Add(new("Memory", label + suffix, value.Trim(), "DMI:" + index));
            }
            Add("Slot", device.DeviceLocator);
            Add("Bank", device.BankLocator);
            Add("Manufacturer", device.ManufacturerName);
            Add("Module", device.PartNumber);
            // LibreHardwareMonitor has already expanded Type 17's extended
            // size. A modern 32 GiB module is reported as 32768 MiB.
            Add("Capacity", device.Size == 0xffff ? "Unknown" : FormatBytes((ulong)device.Size << 20));
            Add("Memory technology", MemoryType((uint)device.Type));
            Add("Rated speed (MT/s, reported)", Positive(device.Speed));
            Add("Configured speed (MT/s, reported)", Positive(device.ConfiguredSpeed));
            Add("Configured voltage", Voltage(device.ConfiguredVoltage));
        }
    }

    // Keep one complete list. Slot labels, repeated part numbers and bus
    // discovery order cannot reliably pair records across different providers.
    private static void ChooseMemoryInventory(List<Entry> rows)
    {
        int Count(string prefix) => rows.Where(e => e.Category == "Memory" &&
            e.DeviceGroup?.StartsWith(prefix, StringComparison.Ordinal) == true)
            .Select(e => e.DeviceGroup).Distinct().Count();
        int windows = Count("RAM:"), firmware = Count("DMI:");
        if (windows + firmware == 0) return;
        bool useFirmware = firmware > windows;
        string hide = useFirmware ? "RAM:" : "DMI:";
        rows.RemoveAll(e => e.Category == "Memory" && e.DeviceGroup?.StartsWith(hide, StringComparison.Ordinal) == true);
        rows.Insert(rows.FindIndex(e => e.Category == "Memory"), new("Memory", "Installed modules",
            useFirmware ? $"{firmware} (firmware)" : $"{windows} (Windows)"));
    }

    private static bool VerifyMemoryInventory()
    {
        var rows = new List<Entry>
        {
            new("Memory", "Module", "Same model", "RAM:1"),
            new("Memory", "Module", "Same model", "DMI:1"),
            new("Memory", "Module (2)", "Same model", "DMI:2"),
            new("Memory", "SPD timings", "Unavailable")
        };
        var fallback = BuildDisplayedEntries(rows);
        rows.Add(new("Memory", "Module (2)", "Same model", "RAM:2"));
        var complete = BuildDisplayedEntries(rows);
        rows.Add(new("Memory", "Active CL", "32 cycles", ActiveMemoryTimings.Group));
        var withTimings = BuildDisplayedEntries(rows);
        return ActiveMemoryTimings.Verify() && withTimings.Count == 5 &&
            withTimings[0].Property == "Active CL" && withTimings[1].Property == "Installed modules" &&
            withTimings.Any(e => e.Property == "SPD timings") &&
            fallback.Count == 4 && fallback[0].Value == "2 (firmware)" &&
            complete.Count == 4 && complete[0].Value == "2 (Windows)" &&
            complete.Any(e => e.Property == "SPD timings") && !complete.Any(e => e.DeviceGroup == "DMI:1");
    }

    private static void FormatProcessorEntries(List<Entry> rows)
    {
        bool hasModel = rows.Any(e => e.Category == "Processor" && e.Property == "Model" &&
            !string.IsNullOrWhiteSpace(e.Value));
        rows.RemoveAll(e => e.Category == "Processor" &&
            ((e.Property == "Processor specification" && hasModel) ||
             (e.Property == "Model" && !hasModel)));

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Category != "Processor") continue;
            string label = row.Property == "Processor specification" ? "Model" : row.Property;
            if (label == "Model" || label.StartsWith("Model (", StringComparison.Ordinal))
            {
                string name = row.Value.Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
                    .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
                    .Replace("®", "").Replace("™", "");
                rows[i] = row with { Property = label, Value = string.Join(" ",
                    name.Split(' ', StringSplitOptions.RemoveEmptyEntries)) };
            }
            else if (label == "Manufacturer" || label.StartsWith("Manufacturer (", StringComparison.Ordinal))
            {
                rows[i] = row with { Value = row.Value switch
                {
                    "GenuineIntel" => "Intel",
                    "AuthenticAMD" => "AMD",
                    _ => row.Value
                }};
            }
        }
    }

    private static List<Entry> BuildDisplayedEntries(IReadOnlyList<Entry> entries)
    {
        var displayed = MergeGraphicsEntries(entries);
        FormatProcessorEntries(displayed);
        ChooseMemoryInventory(displayed);
        // Probes finish in arbitrary order. Keep the live cycle values above
        // the module list and SPD specifications on every refresh.
        var active = displayed.FindAll(e => e.Category == "Memory" && e.DeviceGroup == ActiveMemoryTimings.Group);
        if (active.Count != 0)
        {
            int first = displayed.FindIndex(e => e.Category == "Memory");
            displayed.RemoveAll(e => e.Category == "Memory" && e.DeviceGroup == ActiveMemoryTimings.Group);
            displayed.InsertRange(first, active);
        }
        foreach (var mapping in new[]
        {
            ("Processor", "Model", "Processor"),
            ("Motherboard", "Model", "Motherboard")
        })
        {
            string? value = displayed.FirstOrDefault(e =>
                e.Category == mapping.Item1 && e.Property == mapping.Item2)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
                displayed.Add(new Entry("Overview", mapping.Item3, value));
        }

        foreach (var adapter in displayed.Where(e =>
            e.Category == "Graphics" &&
            (e.Property == "Graphics adapter" ||
             (e.Property.StartsWith("Graphics adapter (", StringComparison.Ordinal) &&
              e.Property.EndsWith(")", StringComparison.Ordinal))) &&
            !string.IsNullOrWhiteSpace(e.Value)).ToArray())
            displayed.Add(new Entry("Overview", adapter.Property, adapter.Value));
        return displayed;
    }

    // Deterministic CI regression without WMI: every adapter must appear in
    // Overview, even when several devices share the same model name.
    internal static bool VerifyOverviewGraphicsAdapters()
    {
        var sample = new List<Entry>
        {
            new("Overview", "Operating system", "Windows 11"),
            new("Processor", "Model", "Test processor"),
            new("Graphics", "Graphics adapter", "Intel integrated GPU"),
            new("Graphics", "Driver version", "1.0"),
            new("Graphics", "Graphics adapter (2)", "NVIDIA discrete GPU"),
            new("Graphics", "Graphics adapter (3)", "NVIDIA discrete GPU"),
            new("Motherboard", "Model", "Test motherboard")
        };
        var overview = BuildDisplayedEntries(sample)
            .Where(e => e.Category == "Overview").ToList();
        var graphics = overview
            .Where(e => e.Property.StartsWith("Graphics adapter", StringComparison.Ordinal))
            .ToList();
        return graphics.Count == 3 &&
            graphics[0] == new Entry("Overview", "Graphics adapter", "Intel integrated GPU") &&
            graphics[1] == new Entry("Overview", "Graphics adapter (2)", "NVIDIA discrete GPU") &&
            graphics[2] == new Entry("Overview", "Graphics adapter (3)", "NVIDIA discrete GPU") &&
            overview.Count(e => e.Property == "Processor") == 1 &&
            overview.Count(e => e.Property == "Motherboard") == 1 &&
            !overview.Any(e => e.Property == "Driver version") &&
            BuildDisplayedEntries(sample).Count == sample.Count + 5 &&
            HardwareReadings.Verify() && VerifyMemoryInventory() && VerifyProcessorDisplay() && VerifyDetailedGraphics() && HardwareInformationNative.Verify();
    }

    private static bool VerifyProcessorDisplay()
    {
        const string model = "Intel Core Ultra 9 285K";
        var rows = BuildDisplayedEntries(new Entry[]
        {
            new("Processor", "Processor specification", "Intel(R) Core(TM) Ultra 9 285K"),
            new("Processor", "Model", "Intel(R) Core(TM)  Ultra 9 285K"),
            new("Processor", "Manufacturer", "GenuineIntel"),
            new("Processor", "CPUID vendor", "GenuineIntel"),
            new("Motherboard", "Manufacturer", "Other")
        });
        var fallback = BuildDisplayedEntries(new Entry[]
        {
            new("Processor", "Processor specification", "AMD Ryzen™"),
            new("Processor", "Manufacturer", "AuthenticAMD")
        });
        return rows.Count == 5 && rows.Contains(new Entry("Processor", "Model", model)) &&
            rows.Contains(new Entry("Overview", "Processor", model)) &&
            rows.Contains(new Entry("Processor", "Manufacturer", "Intel")) &&
            rows.Contains(new Entry("Processor", "CPUID vendor", "GenuineIntel")) &&
            rows.Contains(new Entry("Motherboard", "Manufacturer", "Other")) &&
            fallback.Contains(new Entry("Processor", "Model", "AMD Ryzen")) &&
            fallback.Contains(new Entry("Overview", "Processor", "AMD Ryzen")) &&
            fallback.Contains(new Entry("Processor", "Manufacturer", "AMD"));
    }

    private static bool VerifyDetailedGraphics()
    {
        if (MemoryType((uint)34) != "DDR5" || MemoryType((uint)26) != "DDR4" ||
            MemoryFormFactor((ushort)12) != "SO-DIMM" || Voltage((uint)1350) != "1.35 V" ||
            Positive((uint)0) != null || VideoMemoryTechnology((ushort)2) != null ||
            VideoMemoryTechnology((ushort)3) != "VRAM (generic)") return false;
        var sample = new List<Entry>
        {
            new("Graphics", "Graphics adapter", "Integrated GPU", "WMI:1", "key-i"),
            new("Graphics", "Driver version", "1.0", "WMI:1", "key-i"),
            new("Graphics", "Graphics adapter", "Discrete GPU", "WMI:2", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "Driver version", "2.0", "WMI:2", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "Graphics adapter", "Discrete GPU", "DXGI:0000000000000001", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "Dedicated video memory", "128 MiB", "DXGI:0000000000000001", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "VRAM source", "DXCore (matching adapter LUID)", "DXGI:0000000000000001", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "Shared system memory limit", "32 GiB", "DXGI:0000000000000001", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1"),
            new("Graphics", "Graphics adapter", "Integrated GPU", "DXGI:0000000000000002", "key-i"),
            new("Graphics", "Dedicated video memory", "128 MiB", "DXGI:0000000000000002", "key-i"),
            new("Graphics", "Shared system memory limit", "32 GiB", "DXGI:0000000000000002", "key-i"),
            new("Graphics", "Physical framebuffer (NVAPI)", "16 GiB", "NVAPI:0000000000000001"),
            new("Graphics", "Physical framebuffer (NVAPI)", "24 GiB", "NVAPI:0000000000000002"),
            new("Graphics", "Physical framebuffer (NVAPI)", "48 GiB", "NVAPI:0000000000000003"),
            new("Graphics", "Video memory bus width (NVAPI)", "256 bits", "NVDETAIL:0000000000000001"),
            new("Graphics", "GPU architecture (NVAPI)", "Blackwell", "NVDETAIL:0000000000000001"),
            new("Graphics", "Video memory bus width (NVAPI)", "512 bits", "NVDETAIL:0000000000000002"),
            new("Graphics", "GPU architecture (NVAPI)", "Wrong chip", "NVDETAIL:0000000000000003"),
            new("Graphics", "PCIe link (current, Windows)", "PCIe 4.0 ×16 (16 GT/s)", "WMI:2", "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1")
        };
        var combined = BuildDisplayedEntries(sample);
        if (combined.Count(e => e.Category == "Overview") != 2 ||
            !combined.Contains(new Entry("Graphics", "Driver version", "2.0")) ||
            !combined.Contains(new Entry("Graphics", "Driver version (2)", "1.0")) ||
            !combined.Contains(new Entry("Graphics", "Dedicated video memory", "16 GiB")) ||
            !combined.Contains(new Entry("Graphics", "Dedicated video memory (DXCore)", "128 MiB")) ||
            !combined.Contains(new Entry("Graphics", "Dedicated video memory (2)", "128 MiB")) ||
            !combined.Contains(new Entry("Graphics", "Shared system memory limit", "32 GiB")) ||
            !combined.Contains(new Entry("Graphics", "Shared system memory limit (2)", "32 GiB")) ||
            !combined.Contains(new Entry("Graphics", "VRAM source", "NVIDIA NVAPI (physical framebuffer)")) ||
            !combined.Contains(new Entry("Graphics", "Video memory bus width (NVAPI)", "256 bits")) ||
            !combined.Contains(new Entry("Graphics", "GPU architecture (NVAPI)", "Blackwell")) ||
            !combined.Contains(new Entry("Graphics", "PCIe link (current, Windows)", "PCIe 4.0 ×16 (16 GT/s)")) ||
            combined.Any(e => e.Value is "24 GiB" or "48 GiB" or "512 bits" or "Wrong chip")) return false;
        // Unavailable vendor API must leave the OS-reported adapter intact.
        var withoutVendor = BuildDisplayedEntries(sample.Where(e => e.DeviceGroup?.StartsWith("NVAPI:") != true).ToArray());
        if (!withoutVendor.Contains(new Entry("Graphics", "Dedicated video memory", "128 MiB")) ||
            withoutVendor.Any(e => e.Value == "16 GiB")) return false;
        var fallback = BuildDisplayedEntries(new List<Entry>
        {
            new("Graphics", "Graphics adapter", "GPU A", "DXGI:1"),
            new("Graphics", "Graphics adapter", "GPU A", "WMI:1", "key-a"),
            new("Graphics", "Driver version", "3.0", "WMI:1", "key-a"),
            new("Graphics", "Graphics adapter", "Basic Render Driver", "DXGI:2"),
            new("Graphics", "Adapter type (DXGI)", "Software renderer", "DXGI:2")
        });
        if (fallback.Count(e => e.Category == "Overview") != 1 ||
            !fallback.Contains(new Entry("Graphics", "Driver version", "3.0")) ||
            !fallback.Contains(new Entry("Graphics", "Software renderer (DXGI)", "Basic Render Driver"))) return false;
        // Identical genuine adapters must stay distinct. Do not guess which
        // driver record belongs to which device, even when PCI IDs match.
        sample = new List<Entry>
        {
            new("Graphics", "Graphics adapter", "Twin GPU", "DXGI:1", "same"),
            new("Graphics", "Graphics adapter", "Twin GPU", "DXGI:2", "same"),
            new("Graphics", "Graphics adapter", "Twin GPU", "WMI:1", "same"),
            new("Graphics", "Driver version", "A", "WMI:1", "same"),
            new("Graphics", "Graphics adapter", "Twin GPU", "WMI:2", "same"),
            new("Graphics", "Driver version", "B", "WMI:2", "same")
        };
        combined = BuildDisplayedEntries(sample);
        return BuildDisplayedEntries(new[] { new Entry("Processor", "Processor specification", "Native CPU") })
                .Contains(new Entry("Overview", "Processor", "Native CPU")) &&
            combined.Count(e => e.Category == "Overview") == 2 &&
            combined.Count(e => e.Property.StartsWith("Unmatched Windows adapter", StringComparison.Ordinal)) == 2 &&
            !combined.Any(e => e.Property == "Driver version") &&
            combined.Any(e => e.Property == "Driver attribution");
    }

    private void RenderEntries(List<Entry> entries)
    {
        if (IsDisposed)
            return;

        var displayed = BuildDisplayedEntries(entries);
        foreach (Panel page in sections)
        {
            if (page.Controls.Count == 0 || page.Controls[0] is not ListView list)
                continue;
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                var visible = displayed.Where(e => e.Category == page.Text);
                if (page.Text == "Overview")
                    visible = visible.OrderBy(e =>
                        e.Property == "Operating system" ? 0 :
                        e.Property == "Processor" ? 1 :
                        e.Property.StartsWith("Graphics adapter", StringComparison.Ordinal) ? 2 :
                        e.Property == "Installed memory" ? 3 :
                        e.Property == "Motherboard" ? 4 :
                        e.Property == "Logical processors" ? 5 :
                        e.Property == "Architecture" ? 6 : 7);
                if (page.Text == "Processor")
                    visible = visible.OrderBy(e => e.Property switch
                    {
                        "Model" => 0, "Manufacturer" => 1, "Processor specification" => 2,
                        "Socket" => 3, "Cores" or "Physical cores (system)" => 4,
                        "Threads" or "Logical threads (OS topology)" => 5,
                        "Hybrid CPU architecture (CPUID)" => 6,
                        var label when label.StartsWith("Core class ", StringComparison.Ordinal) => 7,
                        var label when label.Contains("clock", StringComparison.OrdinalIgnoreCase) => 8,
                        _ => 9
                    });
                foreach (var entry in visible)
                    list.Items.Add(new ListViewItem(new[] { entry.Property, entry.Value })
                    {
                        Tag = entry.Property == "Model" || entry.Property == "Processor specification" ||
                            (entry.Category == "Overview" && (entry.Property is "Processor" or "Installed memory" or "Motherboard")) ||
                            entry.Property == "Graphics adapter" || entry.Property.StartsWith("Graphics adapter (", StringComparison.Ordinal),
                        ToolTipText = entry.Property + ": " + entry.Value
                    });
                if (list.Items.Count == 0)
                    list.Items.Add(new ListViewItem(new[] { "Information", "Checking..." }));
            }
            finally { list.EndUpdate(); }
        }
        FitSelectedTab();
    }

    private static async Task<List<Entry>> ProbeWithLimitAsync(
        int index, SemaphoreSlim concurrency, CancellationToken token)
    {
        bool entered = false;
        try
        {
            await concurrency.WaitAsync(token).ConfigureAwait(false);
            entered = true;
            return await ProbeChildAsync(index, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new List<Entry>();
        }
        finally
        {
            if (entered)
                concurrency.Release();
        }
    }

    private static Entry ProbeUnavailable(int index, string reason) =>
        new(index < 0 ? "Overview" : ProbeCategories[index], "Information", reason);

    private static async Task<List<Entry>> ProbeChildAsync(int index, CancellationToken token)
    {
        string outputPath = Path.Combine(Path.GetTempPath(),
            "L2K-system-info-" + Guid.NewGuid().ToString("N") + ".json");
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath ?? Application.ExecutablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        process.StartInfo.ArgumentList.Add("--system-info-probe");
        process.StartInfo.ArgumentList.Add(index.ToString(CultureInfo.InvariantCulture));
        process.StartInfo.ArgumentList.Add(outputPath);

        try
        {
            if (!process.Start())
                return new() { ProbeUnavailable(index, "Unavailable (could not launch WMI worker)") };

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            int deadlineSeconds = index == 14 ? 8 : ProbeTimeoutSeconds;
            timeout.CancelAfter(TimeSpan.FromSeconds(deadlineSeconds));
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                TemperatureDiagnostics.Log($"System information probe {index} exceeded {deadlineSeconds}s; stopping worker.");
                return new() { ProbeUnavailable(index, $"Timed out after {deadlineSeconds}s") };
            }

            token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || !File.Exists(outputPath))
                return new() { ProbeUnavailable(index, "Unavailable (hardware query failed)") };

            string json = await File.ReadAllTextAsync(outputPath, token).ConfigureAwait(false);
            var parsed = JsonSerializer.Deserialize<List<Entry>>(json);
            // NVIDIA is optional. The memory worker always reports availability.
            return parsed is { Count: > 0 } || ((index is 12 or 13) && parsed != null)
                ? parsed!
                : new() { ProbeUnavailable(index, "Unavailable (no hardware data reported)") };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log($"System information probe {index} failed: {error}");
            return new() { ProbeUnavailable(index, "Unavailable (" + error.GetType().Name + ")") };
        }
        finally
        {
            // A blocked WMI provider cannot be reliably interrupted in-process.
            // Terminating only this separate child keeps the real tray alive
            // and prevents abandoned background WMI threads on Refresh.
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) { }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log("Could not stop WMI worker: " + error.GetType().Name);
            }

            try { File.Delete(outputPath); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // This runs only in the dedicated, non-UI child process. The index is
    // whitelisted; arbitrary WMI queries from command-line input are rejected.
    internal static int WriteProbeResult(int index, string destination)
    {
        if (index == -1) // CI simulation of an indefinitely unresponsive WMI provider.
        {
            Thread.Sleep(TimeSpan.FromSeconds(25));
            return 1;
        }
        if (index == -2) // CI checks the actual worker-process JSON round trip.
        {
            File.WriteAllText(destination, JsonSerializer.Serialize(
                new List<Entry> { new("Overview", "Worker probe", "Ready") }));
            return 0;
        }

        if (index < 0 || index >= ProbeCategories.Length)
            return 2;
        try
        {
            File.WriteAllText(destination, JsonSerializer.Serialize(CollectProbe(index)));
            return 0;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log($"WMI worker {index} failed: {error}");
            return 1;
        }
    }

    // A deterministic regression check: an intentionally sleeping child must
    // be terminated by the deadline, not leave the UI waiting indefinitely.
    internal static async Task<bool> VerifyTimeoutAsync()
    {
        var timer = Stopwatch.StartNew();
        var result = await ProbeChildAsync(-1, CancellationToken.None);
        bool bounded = timer.Elapsed < TimeSpan.FromSeconds(ProbeTimeoutSeconds + 4) &&
            result.Any(e => e.Value.StartsWith("Timed out", StringComparison.OrdinalIgnoreCase));
        if (!bounded)
            return false;

        // Confirm that a successful child result also reaches the parent
        // intact; otherwise every category could misleadingly be "Unavailable".
        var roundTrip = await ProbeChildAsync(-2, CancellationToken.None);
        if (!roundTrip.Any(e => e.Property == "Worker probe" && e.Value == "Ready")) return false;
        // Exercise real worker/interop paths, not just synthetic row data.
        // The Windows runner can be headless, so DXGI may report no adapters.
        var processor = await ProbeChildAsync(10, CancellationToken.None);
        if (!processor.Any(e => e.Category == "Processor" && e.Property == "CPUID signature"))
            return false;
        var graphics = await ProbeChildAsync(11, CancellationToken.None);
        if (!graphics.Any(e => e.Category == "Graphics" && e.Property == "Graphics adapter") &&
            !graphics.Any(e => e.Value == "Unavailable (no hardware data reported)")) return false;
        // Missing NVIDIA driver is expected on many machines, but the
        // optional worker must produce a valid JSON result without crashing.
        var vendor = await ProbeChildAsync(12, CancellationToken.None);
        if (vendor.Count != 0 && !vendor.All(e => e.Property == "Physical framebuffer (NVAPI)" &&
            e.DeviceGroup?.StartsWith("NVAPI:", StringComparison.Ordinal) == true)) return false;
        // A VM may have no Type 17 records or live timing source, but the
        // worker must still return an explicit availability row.
        var firmware = await ProbeChildAsync(15, CancellationToken.None);
        if (!firmware.Any(e => e.DeviceGroup == ActiveMemoryTimings.Group && e.Property == "Active timings") ||
            !firmware.All(e => e.Category == "Memory" && (e.DeviceGroup == ActiveMemoryTimings.Group ||
                e.DeviceGroup?.StartsWith("DMI:", StringComparison.Ordinal) == true))) return false;
        // Separate detailed worker must also survive a missing driver.
        var details = await ProbeChildAsync(13, CancellationToken.None);
        return details.Count == 0 || details.All(e => e.DeviceGroup?.StartsWith("NVDETAIL:", StringComparison.Ordinal) == true);
    }

    private static string FormatTab(Panel page)
    {
        var lines = new List<string> { "LegionShell - System Information", "[" + page.Text + "]" };
        if (page.Controls.Count > 0 && page.Controls[0] is ListView list)
            foreach (ListViewItem item in list.Items)
                if (item.SubItems.Count > 1)
                    lines.Add(item.Text + ": " + item.SubItems[1].Text);
        return string.Join(Environment.NewLine, lines);
    }

    private void CopySelectedTab()
    {
        if (selectedPage is not Panel page)
            return;
        try
        {
            Clipboard.SetText(FormatTab(page));
            status.Text = page.Text + " copied. Review hardware details before sharing.";
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Could not copy system information tab: " + error.GetType().Name);
            status.Text = "Clipboard unavailable.";
        }
    }

    internal static bool VerifySelectedTabCopy()
    {
        using var viewer = new SystemInformationForm();
        viewer.RenderEntries(new List<Entry>
        {
            new("Overview", "Operating system", "Test Windows"),
            new("Processor", "Model", "Test CPU"),
            new("Graphics", "Graphics adapter", "Test GPU"),
            new("Graphics", "Driver version", "1.2.3")
        });
        viewer.SelectSection(viewer.sections.FindIndex(p => p.Text == "Graphics"));
        string copied = FormatTab(viewer.selectedPage!);
        return copied.Contains("[Graphics]") &&
            copied.Contains("Graphics adapter: Test GPU") &&
            copied.Contains("Driver version: 1.2.3") &&
            !copied.Contains("[Overview]") && !copied.Contains("Test CPU") &&
            !copied.Contains("Test Windows");
    }

    private static List<Entry> CollectProbe(int index)
    {
        var rows = new List<Entry>();
        void Add(string category, string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                rows.Add(new Entry(category, label, value.Trim()));
        }

        // Each invocation runs one WMI query or native inventory probe in
        // an isolated process. A blocked provider cannot delay other sections.
        switch (index)
        {
            case 0:
                Query("Win32_OperatingSystem", "Windows",
                    new[] { ("Caption", "Edition"), ("Version", "Version"),
                            ("BuildNumber", "Build"), ("OSArchitecture", "Architecture"),
                            ("LastBootUpTime", "Last boot (WMI)") }, Add, CancellationToken.None);
                break;
            case 1:
                QueryDetails("Win32_Processor", "Processor", new Field[]
                {
                    new("Name", "Model"), new("Manufacturer", "Manufacturer"),
                    new("SocketDesignation", "Socket"), new("NumberOfCores", "Cores", Positive),
                    new("NumberOfEnabledCore", "Enabled cores", Positive),
                    new("NumberOfLogicalProcessors", "Threads", Positive),
                    new("CurrentClockSpeed", "Reported clock (MHz)", Positive),
                    new("MaxClockSpeed", "Reported maximum clock (MHz)", Positive),
                    new("ExtClock", "Reported reference clock (MHz)", Positive),
                    new("AddressWidth", "Address width (bits)", Positive),
                    new("DataWidth", "Data width (bits)", Positive),
                    new("VMMonitorModeExtensions", "Virtualisation extensions", YesNo),
                    new("VirtualizationFirmwareEnabled", "Virtualisation in firmware", YesNo),
                    new("SecondLevelAddressTranslationExtensions", "Second-level address translation", YesNo)
                }, rows);
                break;
            case 2:
                QueryDetails("Win32_VideoController", "Graphics", new Field[]
                {
                    new("Name", "Graphics adapter"), new("AdapterCompatibility", "Adapter vendor"),
                    new("VideoProcessor", "Video processor"),
                    new("VideoMemoryType", "Video memory technology (WMI)", VideoMemoryTechnology),
                    new("DriverVersion", "Driver version"),
                    new("DriverDate", "Driver date", WmiDate),
                    new("VideoModeDescription", "Display mode"),
                    new("CurrentRefreshRate", "Current refresh rate (Hz)", Positive),
                    new("CurrentBitsPerPixel", "Display colour depth (bits)", Positive),
                    new("Status", "Device status")
                }, rows, graphics: true);
                break;
            case 3:
                Query("Win32_BaseBoard", "Motherboard",
                    new[] { ("Manufacturer", "Manufacturer"), ("Product", "Model"),
                            ("Version", "Revision") }, Add, CancellationToken.None);
                break;
            case 4:
                QueryDetails("Win32_BIOS", "Motherboard", new Field[]
                {
                    new("Manufacturer", "BIOS vendor"), new("SMBIOSBIOSVersion", "BIOS version"),
                    new("ReleaseDate", "BIOS release date", WmiDate),
                    new("SMBIOSMajorVersion", "SMBIOS major version", Positive),
                    new("SMBIOSMinorVersion", "SMBIOS minor version")
                }, rows);
                break;
            case 5:
                QueryDetails("Win32_PhysicalMemory", "Memory", new Field[]
                {
                    new("DeviceLocator", "Slot"), new("BankLabel", "Bank"), new("Manufacturer", "Manufacturer"),
                    new("PartNumber", "Module"), new("Capacity", "Capacity", FormatBytes),
                    new("SMBIOSMemoryType", "Memory technology", MemoryType),
                    new("FormFactor", "Form factor", MemoryFormFactor),
                    new("Speed", "Rated speed (MT/s, reported)", Positive),
                    new("ConfiguredClockSpeed", "Configured speed (MT/s, reported)", Positive),
                    new("DataWidth", "Data width (bits)", Positive),
                    new("TotalWidth", "Total width (bits)", Positive),
                    new("ConfiguredVoltage", "Configured voltage", Voltage)
                }, rows);
                break;
            case 6:
                Query("Win32_DiskDrive", "Storage",
                    new[] { ("Model", "Disk", false), ("Size", "Capacity", true),
                            ("InterfaceType", "Interface", false), ("MediaType", "Media", false) },
                    Add, CancellationToken.None);
                break;
            case 7:
                Query("Win32_LogicalDisk WHERE DriveType=3", "Storage",
                    new[] { ("DeviceID", "Volume", false), ("Size", "Volume capacity", true),
                            ("FreeSpace", "Available space", true) }, Add, CancellationToken.None);
                break;
            case 8:
                Query("Win32_NetworkAdapter WHERE PhysicalAdapter=True", "Network",
                    new[] { ("Name", "Adapter"), ("NetEnabled", "Enabled"), ("Speed", "Speed (bps)") },
                    Add, CancellationToken.None);
                break;
            case 9:
                Query("Win32_ComputerSystem", "Overview",
                    new[] { ("TotalPhysicalMemory", "Installed memory", true) },
                    Add, CancellationToken.None);
                break;
            case 10:
                rows.AddRange(HardwareInformationNative.CollectProcessor());
                break;
            case 11:
                rows.AddRange(HardwareInformationNative.CollectGraphics());
                break;
            case 12:
                rows.AddRange(HardwareInformationNative.CollectNvidiaGraphicsMemory());
                break;
            case 15:
                // Independent of WMI, the optional sensor service and the SPD bus.
                AddFirmwareMemory(rows);
                rows.AddRange(ActiveMemoryTimings.Snapshot());
                break;
            case 14:
                rows.AddRange(HardwareReadings.Snapshot());
                break;
            case 13:
                rows.AddRange(HardwareInformationNative.CollectNvidiaGraphicsMemory(detailed: true));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(index));
        }
        return rows;
    }

    private sealed record Field(string Property, string Label, Func<object, string?>? Format = null);

    private static object? ReadProperty(ManagementBaseObject item, string property)
    {
        try { return item[property]; }
        catch (ManagementException) { return null; } // provider may omit a field
        catch (ArgumentException) { return null; }
    }

    private static string? Positive(object value)
    {
        string? text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) &&
            n > 0 && n != ushort.MaxValue && n != uint.MaxValue && n != ulong.MaxValue ? n.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? YesNo(object value) => value is bool b ? (b ? "Yes" : "No") : null;
    private static string? WmiDate(object value)
    {
        try
        {
            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(text) ? null : ManagementDateTimeConverter.ToDateTime(text)
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException) { return null; }
    }

    // CIM_VideoController only specifies legacy memory categories, not
    // GDDR6/GDDR7. Never translate generic VRAM into a guessed generation.
    private static string? VideoMemoryTechnology(object value) =>
        ushort.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort code) ? code switch
        {
            3 => "VRAM (generic)", 4 => "DRAM (generic)", 5 => "SRAM", 6 => "WRAM",
            7 => "EDO RAM", 8 => "Burst synchronous DRAM", 9 => "Pipelined burst SRAM",
            10 => "CDRAM", 11 => "3DRAM", 12 => "SDRAM", 13 => "SGRAM", _ => null
        } : null;

    private static string? Voltage(object value) =>
        uint.TryParse(Positive(value), out uint mv) && mv <= 5000 ?
            (mv / 1000.0).ToString("0.###", CultureInfo.InvariantCulture) + " V" : null;

    // SMBIOS memory type and Win32_PhysicalMemory.FormFactor are different
    // enumerations. Unknown codes are exposed as codes, never guessed.
    private static string? MemoryType(object value) =>
        uint.TryParse(Positive(value), out uint code) ? code switch
        {
            18 => "DDR", 19 => "DDR2", 20 => "DDR2 FB-DIMM", 24 => "DDR3",
            26 => "DDR4", 27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3",
            30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5",
            _ => "SMBIOS type " + code
        } : null;

    private static string? MemoryFormFactor(object value) =>
        uint.TryParse(Positive(value), out uint code) ? code switch
        {
            7 => "SIMM", 8 => "DIMM", 11 => "RIMM", 12 => "SO-DIMM",
            21 => "BGA", 23 => "LGA", _ => "Form factor code " + code
        } : null;

    private static void QueryDetails(string win32Class, string category, Field[] fields,
        List<Entry> rows, bool graphics = false)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM " + win32Class);
            searcher.Options.Timeout = TimeSpan.FromSeconds(ProbeTimeoutSeconds);
            using var results = searcher.Get();
            int device = 0;
            foreach (ManagementBaseObject item in results)
            {
                using (item)
                {
                    if (++device > (category == "Memory" ? 256 : 32)) break;
                    string? group = graphics ? "WMI:" + device : category == "Memory" ? "RAM:" + device : null;
                    string? instance = graphics ? Convert.ToString(ReadProperty(item, "PNPDeviceID"), CultureInfo.InvariantCulture) : null;
                    string? key = graphics ? HardwareInformationNative.PciKey(instance) : null;
                    string suffix = !graphics && device > 1 ? " (" + device + ")" : "";
                    foreach (var field in fields)
                    {
                        object? value = ReadProperty(item, field.Property);
                        if (value == null || value == DBNull.Value) continue;
                        string? formatted = field.Format == null
                            ? Convert.ToString(value, CultureInfo.InvariantCulture)
                            : field.Format(value);
                        if (!string.IsNullOrWhiteSpace(formatted))
                            rows.Add(new Entry(category, field.Label + suffix, formatted.Trim(), group, key));
                    }
                    if (key != null)
                    {
                        rows.Add(new Entry(category, "PCI hardware ID", key, group, key));
                        var link = HardwareInformationNative.ReadPciLink(instance);
                        if (link.Current != null)
                            rows.Add(new Entry(category, "PCIe link (current, Windows)", link.Current, group, key));
                        if (link.Maximum != null)
                            rows.Add(new Entry(category, "PCIe link (device maximum, Windows)", link.Maximum, group, key));
                    }
                }
            }
        }
        catch (Exception error) when (error is ManagementException or UnauthorizedAccessException or
            System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            rows.Add(new Entry(category, "Information", "Unavailable (" + error.GetType().Name + ")"));
        }
    }

    private static void Query(string win32Class, string category,
        (string Field, string Label)[] fields,
        Action<string, string, string?> add, CancellationToken token)
    {
        Query(win32Class, category,
            fields.Select(f => (f.Field, f.Label, false)).ToArray(), add, token);
    }

    private static void Query(string win32Class, string category,
        (string Field, string Label, bool Bytes)[] fields,
        Action<string, string, string?> add, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\CIMV2", "SELECT * FROM " + win32Class);
            // Cooperative timeout inside the worker as well. The parent
            // process deadline is authoritative if the provider ignores it.
            searcher.Options.Timeout = TimeSpan.FromSeconds(ProbeTimeoutSeconds);
            using var results = searcher.Get();
            int device = 0;
            foreach (ManagementBaseObject item in results)
            {
                using (item)
                {
                    token.ThrowIfCancellationRequested();
                    if (++device > 32) break; // bounded hardware enumeration
                    foreach (var field in fields)
                    {
                        object? value = ReadProperty(item, field.Field);
                        if (value == null)
                            continue;
                        string output = field.Bytes ? FormatBytes(value) : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                        add(category, device > 1 ? field.Label + " (" + device + ")" : field.Label, output);
                    }
                }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error) when (error is ManagementException
            or UnauthorizedAccessException or System.Runtime.InteropServices.COMException
            or InvalidOperationException)
        {
            add(category, "Information", "Unavailable (" + error.GetType().Name + ")");
        }
    }

    private static string FormatBytes(object value)
    {
        if (!double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double bytes))
            return "Unavailable";
        return (bytes / (1024 * 1024 * 1024)).ToString("0.##", CultureInfo.InvariantCulture) + " GiB";
    }
}
