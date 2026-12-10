using System.Diagnostics;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

// Publishes readings to Open-Shell's native Win32 child in Explorer.
// The managed sensor library never runs inside explorer.exe.
internal static class NativeTaskbarPublisher
{
    private const int PacketMagic = 0x4F53544D; // OSTM, matches NativeTemperatureTaskbar.cpp
    private const uint WmCopyData = 0x004A;
    private const uint SmtoAbortIfHung = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct TemperaturePacket
    {
        public int Magic;
        public int CpuCelsius;
        public int GpuCelsius;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyDataStruct
    {
        public nint DataId;
        public int Length;
        public nint Data;
    }

    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string? caption);

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint childAfter, string className, string? caption);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    private static extern nint SendMessageTimeout(
        nint hwnd, uint message, nint wParam, ref CopyDataStruct data,
        uint flags, uint timeoutMs, out nuint result);

    internal static void Run(Computer? computer, int parentPid)
    {
        while (ParentAlive(parentPid))
        {
            MonitorOptions options = MonitorOptions.Load();
            int seconds = Math.Clamp(options.RefreshSeconds, 1, 30);
            if (options.Enabled)
            {
                SensorSnapshot snapshot = SensorSnapshot.Unavailable;
                if (computer != null)
                {
                    try { snapshot = SensorReader.Read(computer); }
                    catch (Exception) { /* Treat unavailable hardware as N/A. */ }
                }
                var packet = new TemperaturePacket
                {
                    Magic = PacketMagic,
                    CpuCelsius = ToInteger(snapshot.Cpu),
                    GpuCelsius = ToInteger(snapshot.Gpu)
                };
                Publish(packet);
            }
            for (int elapsed = 0; elapsed < seconds * 2 && ParentAlive(parentPid); elapsed++)
                Thread.Sleep(500);
        }
    }

    private static int ToInteger(float? value)
    {
        if (value is not float v || !float.IsFinite(v) || v < 0 || v >= 150)
            return -1;
        return Math.Min((int)Math.Round(v), 149);
    }

    private static bool ParentAlive(int parentPid)
    {
        if (parentPid <= 0) return true; // Standalone diagnostic mode.
        try
        {
            using var process = Process.GetProcessById(parentPid);
            return !process.HasExited;
        }
        catch { return false; }
    }

    private static void Publish(TemperaturePacket packet)
    {
        nint taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == 0) return;
        nint target = FindWindowEx(taskbar, 0, "OpenShell.NativeTemperature", null);
        if (target == 0) return; // Explorer may be rebuilding the taskbar.
        if (GetWindowThreadProcessId(target, out uint processId) == 0 || processId == 0)
            return;
        try
        {
            using var process = Process.GetProcessById(checked((int)processId));
            if (!process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                return;
        }
        catch { return; }

        nint data = Marshal.AllocHGlobal(Marshal.SizeOf<TemperaturePacket>());
        try
        {
            Marshal.StructureToPtr(packet, data, false);
            var message = new CopyDataStruct
            {
                DataId = PacketMagic,
                Length = Marshal.SizeOf<TemperaturePacket>(),
                Data = data
            };
            // Abort promptly if Explorer is busy; never freeze the sensor host.
            SendMessageTimeout(target, WmCopyData, 0, ref message,
                SmtoAbortIfHung, 150, out _);
        }
        finally { Marshal.FreeHGlobal(data); }
    }
}
