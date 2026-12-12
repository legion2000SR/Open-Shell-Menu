using System.Globalization;
using System.Management;
using System.Windows.Forms;

// On-demand, read-only hardware inventory. Never runs on Explorer/StartMenu
// threads or in the normal temperature polling loop.
internal sealed class SystemInformationForm : Form
{
    private static SystemInformationForm? current;
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly Label status = new()
    {
        Dock = DockStyle.Bottom,
        Height = 28,
        TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
        Padding = new Padding(10, 0, 0, 0),
        Text = "Collecting hardware details..."
    };
    private readonly Button refresh = new() { Text = "Refresh", Width = 92 };
    private readonly Button copy = new() { Text = "Copy summary", Width = 115 };
    private CancellationTokenSource? request;
    private bool collecting;

    private sealed record Entry(string Category, string Property, string Value);

    internal SystemInformationForm()
    {
        Text = "System Information - Open-Shell L2K Fork";
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true; // Visible and Alt+Tab accessible, like a normal desktop window.
        MinimumSize = new System.Drawing.Size(670, 420);
        Size = new System.Drawing.Size(850, 570);
        ShowIcon = false;

        var bottom = new FlowLayoutPanel()
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8, 4, 8, 4)
        };
        bottom.Controls.Add(refresh);
        bottom.Controls.Add(copy);
        Controls.Add(tabs);
        Controls.Add(status);
        Controls.Add(bottom);
        refresh.Click += async (_, _) => await ReloadAsync();
        copy.Click += (_, _) => CopySummary();

        foreach (string section in new[]
        {
            "Overview", "Processor", "Graphics", "Memory", "Motherboard",
            "Storage", "Windows", "Network"
        })
        {
            var page = new TabPage(section);
            var list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false
            };
            list.Columns.Add("Property", 215);
            list.Columns.Add("Value", 570);
            page.Controls.Add(list);
            tabs.TabPages.Add(page);
        }
        Shown += async (_, _) => await ReloadAsync();
        FormClosed += (_, _) =>
        {
            request?.Cancel();
            request?.Dispose();
            request = null;
            if (ReferenceEquals(current, this))
                current = null;
        };
    }

    internal static void ShowWindow()
    {
        if (current == null || current.IsDisposed)
            current = new SystemInformationForm();

        // Show a real, independently visible top-level window. Restore it
        // before showing/focusing it, as TrayTemps does with its main form.
        // Keep the window on the taskbar instead of only showing a tray icon.
        current.WindowState = FormWindowState.Normal;
        if (!current.Visible)
            current.Show();
        current.BringToFront();
        current.Activate();
    }

    private async Task ReloadAsync()
    {
        if (collecting || IsDisposed)
            return;
        collecting = true;
        refresh.Enabled = false;
        status.Text = "Reading hardware information locally...";
        request?.Dispose();
        request = new CancellationTokenSource();
        var token = request.Token;
        try
        {
            var entries = await Task.Run(() => Collect(token), token);
            if (IsDisposed || token.IsCancellationRequested)
                return;
            foreach (TabPage page in tabs.TabPages)
            {
                var list = (ListView)page.Controls[0];
                list.BeginUpdate();
                try
                {
                    list.Items.Clear();
                    foreach (var row in entries.Where(e => e.Category == page.Text))
                        list.Items.Add(new ListViewItem(new[] { row.Property, row.Value }));
                    if (list.Items.Count == 0)
                        list.Items.Add(new ListViewItem(new[] { "Information", "Unavailable" }));
                }
                finally { list.EndUpdate(); }
            }
            status.Text = "Hardware information is shown locally. No data is uploaded.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            if (!IsDisposed)
                status.Text = "Could not read hardware inventory: " + error.Message;
            TemperatureDiagnostics.Log("System information collection failed: " + error);
        }
        finally
        {
            if (!IsDisposed)
            {
                collecting = false;
                refresh.Enabled = true;
            }
        }
    }

    private void CopySummary()
    {
        var lines = new List<string> { "Open-Shell L2K Fork - System Information" };
        foreach (TabPage page in tabs.TabPages)
        {
            lines.Add("");
            lines.Add("[" + page.Text + "]");
            var list = (ListView)page.Controls[0];
            foreach (ListViewItem item in list.Items)
                lines.Add(item.Text + ": " + item.SubItems[1].Text);
        }
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
            status.Text = "Summary copied. Review hardware details before sharing.";
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Could not copy system summary: " + error.GetType().Name);
            status.Text = "Clipboard unavailable.";
        }
    }

    private static List<Entry> Collect(CancellationToken token)
    {
        var rows = new List<Entry>();
        void Add(string category, string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                rows.Add(new Entry(category, label, value.Trim()));
        }

        Add("Overview", "Operating system", Environment.OSVersion.VersionString);
        Add("Overview", "Architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString());
        Add("Overview", "Logical processors", Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture));
        Add("Overview", "Installed .NET runtime", Environment.Version.ToString());
        Add("Windows", "OS version", Environment.OSVersion.VersionString);
        Add("Windows", "OS architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString());

        // Windows Management Instrumentation is queried only when this form
        // opens or the user clicks Refresh. Missing classes and access-denied
        // queries report Unavailable without breaking other categories.
        Query("Win32_OperatingSystem", "Windows",
            new[] { ("Caption", "Edition"), ("Version", "Version"), ("BuildNumber", "Build"),
                    ("OSArchitecture", "Architecture"), ("LastBootUpTime", "Last boot (WMI)") },
            Add, token);
        Query("Win32_Processor", "Processor",
            new[] { ("Name", "Model"), ("Manufacturer", "Manufacturer"),
                    ("NumberOfCores", "Cores"), ("NumberOfLogicalProcessors", "Threads"),
                    ("MaxClockSpeed", "Maximum clock (MHz)") }, Add, token);
        Query("Win32_VideoController", "Graphics",
            new[] { ("Name", "Graphics adapter"), ("DriverVersion", "Driver version"),
                    ("VideoProcessor", "Processor") }, Add, token);
        Query("Win32_BaseBoard", "Motherboard",
            new[] { ("Manufacturer", "Manufacturer"), ("Product", "Model"), ("Version", "Revision") },
            Add, token);
        Query("Win32_BIOS", "Motherboard",
            new[] { ("Manufacturer", "BIOS vendor"), ("SMBIOSBIOSVersion", "BIOS version") },
            Add, token);
        Query("Win32_PhysicalMemory", "Memory",
            new[] { ("BankLabel", "Slot", false), ("Manufacturer", "Manufacturer", false),
                    ("PartNumber", "Module", false), ("Capacity", "Capacity", true),
                    ("Speed", "Rated speed (MT/s)", false), ("ConfiguredClockSpeed", "Configured speed (MT/s)", false) },
            Add, token);
        Query("Win32_DiskDrive", "Storage",
            new[] { ("Model", "Disk", false), ("Size", "Capacity", true),
                    ("InterfaceType", "Interface", false), ("MediaType", "Media", false) },
            Add, token);
        Query("Win32_LogicalDisk WHERE DriveType=3", "Storage",
            new[] { ("DeviceID", "Volume", false), ("Size", "Volume capacity", true),
                    ("FreeSpace", "Available space", true) },
            Add, token);
        Query("Win32_NetworkAdapter WHERE PhysicalAdapter=True", "Network",
            new[] { ("Name", "Adapter"), ("NetEnabled", "Enabled"), ("Speed", "Speed (bps)") },
            Add, token);

        // Overview stays concise and avoids machine-unique identifiers.
        string? firstCpu = rows.FirstOrDefault(r => r.Category == "Processor" && r.Property == "Model")?.Value;
        string? firstGpu = rows.FirstOrDefault(r => r.Category == "Graphics" && r.Property == "Graphics adapter")?.Value;
        string? board = rows.FirstOrDefault(r => r.Category == "Motherboard" && r.Property == "Model")?.Value;
        Add("Overview", "Processor", firstCpu);
        Add("Overview", "Graphics adapter", firstGpu);
        Add("Overview", "Motherboard", board);
        Query("Win32_ComputerSystem", "Overview",
            new[] { ("TotalPhysicalMemory", "Installed memory", true) }, Add, token);
        return rows;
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
                        object? value = item[field.Field];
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
