using System.Runtime.InteropServices;

// Called from the existing sensor worker, not a new timer or process.
internal static class FullscreenActivity
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { internal uint Size; internal Rect Monitor, Work; internal uint Flags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    // GWL_STYLE is a 32-bit value even on x64.
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int count);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    internal static bool Covers(int left, int top, int right, int bottom, int ml, int mt, int mr, int mb) =>
        mr > ml && mb > mt && right > left && bottom > top && left <= ml && top <= mt && right >= mr && bottom >= mb;

    internal static bool IsActive()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetDesktopWindow() || window == GetShellWindow() ||
            !IsWindowVisible(window) || IsIconic(window)) return false;
        GetWindowThreadProcessId(window, out uint pid);
        GetWindowThreadProcessId(GetShellWindow(), out uint shellPid);
        if (pid == 0 || pid == (uint)Environment.ProcessId || pid == shellPid) return false;
        if (IsZoomed(window) && (GetWindowLong(window, -16) & 0x00C00000) == 0x00C00000) return false;
        var name = new System.Text.StringBuilder(64);
        if (GetClassName(window, name, name.Capacity) == 0 ||
            name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        if (!GetClientRect(window, out var rect)) return false;
        var first = new Point { X = rect.Left, Y = rect.Top };
        var last = new Point { X = rect.Right, Y = rect.Bottom };
        if (!ClientToScreen(window, ref first) || !ClientToScreen(window, ref last)) return false;
        var monitor = MonitorFromWindow(window, 0);
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return false;
        var m = info.Monitor;
        return Covers(first.X, first.Y, last.X, last.Y, m.Left, m.Top, m.Right, m.Bottom);
    }
}
