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

    internal static void Run(int parentPid)
    {
        Computer? computer = null;
        long retrySensorOpenAt = 0;
        try
        {
            while (ParentAlive(parentPid))
            {
                MonitorOptions options = MonitorOptions.Load();
                int seconds = Math.Clamp(options.RefreshSeconds, 1, 30);
                if (options.Enabled && (options.ShowCpu || options.ShowGpu))
                {
                    // Do not load hardware drivers or poll sensors when disabled.
                    if (computer == null && Environment.TickCount64 >= retrySensorOpenAt)
                    {
                        computer = TryOpenComputer();
                        retrySensorOpenAt = computer == null
                            ? Environment.TickCount64 + 30000
                            : 0;
                    }
                    SensorSnapshot snapshot = SensorSnapshot.Unavailable;
                    if (computer != null)
                    {
                        try { snapshot = SensorReader.Read(computer); }
                        catch
                        {
                            // The sensor backend can fail across sleep/resume or device removal.
                            CloseComputer(ref computer);
                            retrySensorOpenAt = Environment.TickCount64 + 30000;
                        }
                    }
                    Publish(new TemperaturePacket
                    {
                        Magic = PacketMagic,
                        CpuCelsius = ToInteger(snapshot.Cpu),
                        GpuCelsius = ToInteger(snapshot.Gpu)
                    });
                }
                else
                {
                    CloseComputer(ref computer);
                    retrySensorOpenAt = 0;
                }

                for (int elapsed = 0; elapsed < seconds * 2 && ParentAlive(parentPid); elapsed++)
                    Thread.Sleep(500);
            }
        }
        finally
        {
            CloseComputer(ref computer);
        }
    }

    private static Computer? TryOpenComputer()
    {
        var candidate = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
        try
        {
            HawkSensorBackend.Open(candidate);
            return candidate;
        }
        catch
        {
            try { candidate.Close(); } catch { }
            return null;
        }
    }

    private static void CloseComputer(ref Computer? computer)
    {
        Computer? previous = computer;
        computer = null;
        if (previous == null) return;
        try { previous.Close(); } catch { }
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
