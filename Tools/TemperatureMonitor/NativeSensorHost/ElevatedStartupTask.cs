using System.Runtime.InteropServices;
using System.Security.Principal;

// Native Task Scheduler COM integration. No script, password, third-party
// launcher or additional installed program is required. This entry point is
// only reachable after Windows has granted administrator privileges through
// UAC, and it operates on the currently elevated user's account only.
internal static class ElevatedStartupTask
{
    private const string TaskPrefix = "OpenShell-TemperatureTray-";

    internal static string HandoffEventName =>
        @"Local\OpenShellTemperatureTrayHandoff";

    internal static bool Configure(bool enabled, string expectedUserSid)
    {
        object? schedulerObject = null;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string actualSid = identity.User?.Value ?? "";
            if (string.IsNullOrEmpty(actualSid) ||
                !actualSid.Equals(expectedUserSid, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Windows approved a different administrator account. " +
                    "The Windows sign-in account must itself have administrator rights.");

            if (!new WindowsPrincipal(identity)
                .IsInRole(WindowsBuiltInRole.Administrator))
                throw new UnauthorizedAccessException(
                    "Administrator permission is required to configure elevated sensor startup.");

            string executable = Path.GetFullPath(Environment.ProcessPath ??
                Path.Combine(AppContext.BaseDirectory, "NativeSensorHost.exe"));
            if (enabled && (!File.Exists(executable) ||
                !IsProtectedInstallLocation(executable)))
                throw new InvalidOperationException(
                    "The sensor helper must be installed under the protected " +
                    "Program Files directory for elevated automatic startup.");

            Type comType = Type.GetTypeFromProgID("Schedule.Service") ??
                throw new InvalidOperationException("Windows Task Scheduler is unavailable.");
            schedulerObject = Activator.CreateInstance(comType) ??
                throw new InvalidOperationException("Windows Task Scheduler could not start.");

            // Task Scheduler 2.0 (Windows built-in IDispatch API).
            // Using COM rather than schtasks.exe avoids password prompts and
            // ensures that the helper runs in the actual interactive session.
            dynamic scheduler = schedulerObject;
            scheduler.Connect();
            dynamic root = scheduler.GetFolder("\\");
            string taskName = TaskPrefix + actualSid;

            if (enabled)
            {
                dynamic task = scheduler.NewTask(0);
                task.RegistrationInfo.Description =
                    "Open-Shell bundled CPU/GPU sensor tray, elevated for PawnIO access.";

                // TASK_LOGON_INTERACTIVE_TOKEN=3; TASK_RUNLEVEL_HIGHEST=1.
                // No credential or password is stored.
                task.Principal.UserId = actualSid;
                task.Principal.LogonType = 3;
                task.Principal.RunLevel = 1;

                task.Settings.Enabled = true;
                task.Settings.Hidden = false;
                task.Settings.StartWhenAvailable = true;
                task.Settings.DisallowStartIfOnBatteries = false;
                task.Settings.StopIfGoingOnBatteries = false;
                task.Settings.ExecutionTimeLimit = "PT0S";
                task.Settings.MultipleInstances = 2; // Ignore new instances.

                // TASK_TRIGGER_LOGON=9, constrained to this Windows user.
                dynamic trigger = task.Triggers.Create(9);
                trigger.UserId = actualSid;
                trigger.Enabled = true;

                // TASK_ACTION_EXEC=0; fixed executable and arguments.
                dynamic action = task.Actions.Create(0);
                action.Path = executable;
                action.Arguments = "--tray --scheduled";
                action.WorkingDirectory = Path.GetDirectoryName(executable);

                // TASK_CREATE_OR_UPDATE=6; interactive-token task = 3.
                // Register only this task, never a generic elevated command.
                root.RegisterTaskDefinition(
                    taskName, task, 6, actualSid, null, 3, null);
            }
            else
            {
                try
                {
                    root.DeleteTask(taskName, 0);
                }
                catch (COMException error) when (
                    error.HResult == unchecked((int)0x80070002) ||
                    error.HResult == unchecked((int)0x8004130F))
                {
                    // Already absent; disabling is idempotent.
                }
            }

            TemperatureDiagnostics.Log(enabled
                ? "Registered interactive elevated sensor startup task for current user."
                : "Removed interactive elevated sensor startup task for current user.");
            return true;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Elevated sensor startup configuration failed: " + error);
            return false;
        }
        finally
        {
            if (schedulerObject != null && Marshal.IsComObject(schedulerObject))
            {
                try { Marshal.FinalReleaseComObject(schedulerObject); }
                catch { /* The helper is exiting. */ }
            }
        }
    }

    private static bool IsProtectedInstallLocation(string executable)
    {
        // A persistent elevated task must never point into an ordinary
        // user-writable Downloads/Desktop/AppData folder.
        foreach (string? location in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetEnvironmentVariable("ProgramW6432")
        })
        {
            if (string.IsNullOrWhiteSpace(location))
                continue;

            string root = Path.GetFullPath(location)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (executable.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
