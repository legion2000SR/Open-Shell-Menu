using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
using var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
computer.Open();
try
{
    if (args.Contains("--widget", StringComparer.OrdinalIgnoreCase))
    {
        Application.Run(new TemperatureWidget(computer));
    }
    else
    {
        while (Console.ReadLine() is { } request)
        {
            if (request != "read") { Console.WriteLine("{}"); continue; }
            var (cpu, gpu) = SensorReader.ReadSensors(computer);
            Console.WriteLine(JsonSerializer.Serialize(new { cpuCelsius = cpu, gpuCelsius = gpu }));
        }
    }
}
finally { computer.Close(); }

static class SensorReader
{
public static (float? cpu, float? gpu) ReadSensors(Computer computer)
{
    float? cpu = null, gpu = null;
    foreach (var hardware in computer.Hardware)
    {
        hardware.Update();
        foreach (var sub in hardware.SubHardware) sub.Update();
        if (hardware.HardwareType == HardwareType.Cpu)
            cpu ??= SelectTemperature(hardware, "CPU Package", "CPU (Tctl/Tdie)", "Core (Tctl/Tdie)", "CPU Tctl/Tdie");
        else if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            gpu ??= SelectTemperature(hardware, "GPU Core", "GPU Temperature");
    }
    return (cpu, gpu);
}

private static float? SelectTemperature(IHardware hardware, params string[] names)
{
    foreach (var name in names)
        foreach (var sensor in hardware.Sensors)
            if (sensor.SensorType == SensorType.Temperature &&
                sensor.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                sensor.Value is float value && float.IsFinite(value) &&
                value >= -20 && value <= 150)
                return value;
    return null;
}

}

sealed class TemperatureWidget : Form
{
    private readonly Computer computer;
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2000 };
    private readonly Label display = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(245, 245, 245), BackColor = Color.FromArgb(25, 25, 29)
    };
    private readonly ContextMenuStrip menu = new();
    private bool showCpu = true, showGpu = true;
    private int warningThreshold = 85;

    public TemperatureWidget(Computer computer)
    {
        this.computer = computer;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(25, 25, 29);
        Size = new Size(196, 32);
        Controls.Add(display);
        var cpuItem = new ToolStripMenuItem("Show CPU") { Checked = true, CheckOnClick = true };
        cpuItem.CheckedChanged += (_, _) => { showCpu = cpuItem.Checked; RefreshTemperatures(); };
        var gpuItem = new ToolStripMenuItem("Show GPU") { Checked = true, CheckOnClick = true };
        gpuItem.CheckedChanged += (_, _) => { showGpu = gpuItem.Checked; RefreshTemperatures(); };
        menu.Items.Add(cpuItem);
        menu.Items.Add(gpuItem);
        var interval = new ToolStripMenuItem("Refresh interval");
        foreach (var seconds in new[] { 1, 2, 5 })
        {
            var item = new ToolStripMenuItem($"{seconds} seconds");
            item.Click += (_, _) => refreshTimer.Interval = seconds * 1000;
            interval.DropDownItems.Add(item);
        }
        menu.Items.Add(interval);
        var threshold = new ToolStripMenuItem("Warning threshold");
        foreach (var degrees in new[] { 75, 85, 95 })
        {
            var item = new ToolStripMenuItem($"{degrees} °C");
            item.Click += (_, _) => { warningThreshold = degrees; RefreshTemperatures(); };
            threshold.DropDownItems.Add(item);
        }
        menu.Items.Add(threshold);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Close());
        display.ContextMenuStrip = menu;
        ContextMenuStrip = menu;
        refreshTimer.Tick += (_, _) => RefreshTemperatures();
        Shown += (_, _) => { Reposition(); RefreshTemperatures(); refreshTimer.Start(); };
        SystemEventsHook();
    }

    private void SystemEventsHook()
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        FormClosed += (_, _) =>
        {
            refreshTimer.Stop();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        };
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Reposition();

    private void Reposition()
    {
        var screen = Screen.FromPoint(Cursor.Position);
        var area = screen.WorkingArea;
        // Taskbar-adjacent floating window; not an embedded Windows 11 taskbar control.
        Location = new Point(area.Right - Width - 8, area.Bottom - Height - 4);
    }

    private void RefreshTemperatures()
    {
        try
        {
            var (cpu, gpu) = SensorReader.ReadSensors(computer);
            var parts = new List<string>();
            if (showCpu) parts.Add($"CPU {Format(cpu)}");
            if (showGpu) parts.Add($"GPU {Format(gpu)}");
            display.Text = parts.Count > 0 ? string.Join("   ", parts) : "Sensors hidden";
            display.ForeColor = (showCpu && cpu >= warningThreshold) ||
                                (showGpu && gpu >= warningThreshold)
                ? Color.FromArgb(255, 91, 91) : Color.White;
        }
        catch { display.Text = "CPU N/A   GPU N/A"; display.ForeColor = Color.White; }
    }

    private static string Format(float? value) => value.HasValue
        ? $"{Math.Round(value.Value):0}°C" : "N/A";
}
