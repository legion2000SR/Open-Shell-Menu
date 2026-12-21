using System.Diagnostics;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32;

internal static class SensorServiceSetup
{
    internal const string Name = "LegionShellSensors";
    internal const string Pipe = "LegionShellSensors.v1";

    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LegionShell");
    private static readonly string Executable = Path.Combine(Folder, "NativeSensorHost.exe");
    private static readonly string Command = "\"" + Executable + "\" --sensor-service";

    internal static bool Installed
    {
        get
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name);
                return string.Equals(key?.GetValue("ImagePath") as string, Command,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }

    internal static bool MonitorInstalled =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\OpenShell\OpenShell", "TemperatureMonitorInstalled", 0) is 1;

    internal static bool Supported =>
        string.Equals(Environment.ProcessPath, Executable, StringComparison.OrdinalIgnoreCase) &&
        (File.GetAttributes(Folder) & FileAttributes.ReparsePoint) == 0 &&
        (File.GetAttributes(Executable) & FileAttributes.ReparsePoint) == 0;

    // Fixed system tool, service name, executable and arguments. Never take a
    // binary path, service account or permissions from the caller or HKCU.
    private static bool Sc(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"))
        {
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = false, CreateNoWindow = true
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        using var child = Process.Start(start);
        return child != null && child.WaitForExit(15000) && child.ExitCode == 0;
    }

    internal static int Configure(bool install)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!Supported || !new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                return 5;
            if (!install)
            {
                if (!Installed) return 1060;
                using (var service = new ServiceController(Name))
                {
                    if (service.Status == ServiceControllerStatus.Running) service.Stop();
                    service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                }
                return Sc("delete", Name) ? 0 : 1;
            }
            if (!MonitorInstalled) return 2;
            if (Installed) return 0;
            if (!Sc("create", Name, "binPath=", Command, "start=", "demand",
                "DisplayName=", "LegionShell Sensor Service")) return 1;
            // Interactive users may query status and start. Stop, reconfigure
            // and delete remain restricted to administrators and SYSTEM.
            if (Sc("sdset", Name, "D:(A;;GA;;;SY)(A;;GA;;;BA)(A;;LCRP;;;IU)")) return 0;
            Sc("delete", Name);
        }
        catch (Exception error) { Trace.WriteLine(error); }
        return 1;
    }
}
