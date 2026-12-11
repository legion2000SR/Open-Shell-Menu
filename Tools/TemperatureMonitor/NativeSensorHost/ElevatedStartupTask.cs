using System.Diagnostics;
using System.Security.Principal;

// Windows Task Scheduler is part of Windows; this installs no extra service
// or monitor application. Task creation/removal only runs after UAC approval.
internal static class ElevatedStartupTask
{
    private const string TaskPrefix = "OpenShell-TemperatureTray-";

    internal static string HandoffEventName =>
        @"Local\OpenShellTemperatureTrayHandoff";

    // --configure-startup is intentionally not a generic task creation API.
    // Only our installed helper, the current interactive account and a fixed
    // command can be configured. A different UAC administrator identity is
    // rejected; this prevents silent startup under the wrong Windows user.
    internal static bool Configure(bool enabled, string expectedUserSid)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string actualSid = identity.User?.Value ?? "";
            if (string.IsNullOrEmpty(actualSid) ||
                !actualSid.Equals(expectedUserSid, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Windows elevated the helper using a different user account. " +
                    "Automatic sensor startup requires the Windows sign-in account " +
                    "to have administrator rights.");

            if (!new WindowsPrincipal(identity)
                .IsInRole(WindowsBuiltInRole.Administrator))
                throw new UnauthorizedAccessException(
                    "Administrator approval is required to configure sensor startup.");

            string taskName = TaskPrefix + actualSid;
            string helper = Path.GetFullPath(Environment.ProcessPath ??
                Path.Combine(AppContext.BaseDirectory, "NativeSensorHost.exe"));
            if (enabled && (!File.Exists(helper) || !IsProtectedInstallLocation(helper)))
                throw new InvalidOperationException(
                    "Automatic elevated startup requires Open-Shell to be installed " +
                    "under the protected Program Files directory.");

            string taskTool = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "schtasks.exe");
            if (!File.Exists(taskTool))
                throw new FileNotFoundException("Windows Task Scheduler could not be found.", taskTool);

            var start = new ProcessStartInfo
            {
                FileName = taskTool,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            if (enabled)
            {
                // /IT = interactive logon token (visible notification icons).
                // /RL HIGHEST = full admin token for current admin user.
                // The path and flags are fixed, not user-supplied commands.
                foreach (string option in new[]
                {
                    "/Create", "/F",
                    "/TN", taskName,
                    "/TR", "\"" + helper + "\" --tray --scheduled",
                    "/SC", "ONLOGON",
                    "/RU", identity.Name,
                    "/IT", "/RL", "HIGHEST"
                })
                    start.ArgumentList.Add(option);
            }
            else
            {
                foreach (string option in new[] { "/Delete", "/TN", taskName, "/F" })
                    start.ArgumentList.Add(option);
            }

            using var process = Process.Start(start) ??
                throw new InvalidOperationException("Windows did not start Task Scheduler.");
            string standardOutput = process.StandardOutput.ReadToEnd();
            string standardError = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("Windows Task Scheduler did not respond.");
            }

            if (process.ExitCode != 0)
                throw new InvalidOperationException(
                    "Task Scheduler returned " + process.ExitCode + ": " +
                    (standardError.Trim().Length > 0
                        ? standardError.Trim() : standardOutput.Trim()));

            TemperatureDiagnostics.Log(enabled
                ? "Registered elevated interactive sensor task for the current user."
                : "Removed elevated interactive sensor task for the current user.");
            return true;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Elevated sensor startup configuration failed: " + error);
            return false;
        }
    }

    private static bool IsProtectedInstallLocation(string executable)
    {
        // A persistent elevated task must not run an executable from a
        // user-writable downloads, desktop or application-data directory.
        foreach (var folder in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetEnvironmentVariable("ProgramW6432")
        })
        {
            if (string.IsNullOrWhiteSpace(folder))
                continue;
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (executable.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
