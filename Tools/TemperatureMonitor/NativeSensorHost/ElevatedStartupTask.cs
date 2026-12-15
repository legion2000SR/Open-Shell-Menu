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
                    "LegionShell CPU/GPU sensor tray, elevated for PawnIO access.";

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

    // Only retarget existing, enabled, product-owned interactive tasks.
    // This installer entry point runs as SYSTEM after a successful MSI upgrade.
    internal static bool MigrateLegacyTasks()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!identity.IsSystem)
                return false;
            string executable = Path.GetFullPath(Environment.ProcessPath!);
            string directory = Path.GetDirectoryName(executable)!;
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!directory.Equals(Path.Combine(programFiles, "LegionShell"),
                    StringComparison.OrdinalIgnoreCase) || !File.Exists(executable))
                return false;
            string legacy = Path.Combine(programFiles, "Open-Shell", "NativeSensorHost.exe");
            Type comType = Type.GetTypeFromProgID("Schedule.Service")!;
            dynamic scheduler = Activator.CreateInstance(comType)!;
            scheduler.Connect();
            dynamic root = scheduler.GetFolder("\\");
            dynamic tasks = root.GetTasks(1);
            bool success = true;
            for (int i = 1; i <= (int)tasks.Count; i++)
            {
                try
                {
                    dynamic task = tasks.Item(i);
                    string name = task.Name;
                    if (!name.StartsWith(TaskPrefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string sid = new SecurityIdentifier(name.Substring(TaskPrefix.Length)).Value;
                    dynamic definition = task.Definition;
                    if ((int)definition.Principal.LogonType != 3 ||
                        (int)definition.Principal.RunLevel != 1 ||
                        (int)definition.Actions.Count != 1 ||
                        (int)definition.Triggers.Count != 1)
                        continue;
                    string principal = definition.Principal.UserId;
                    string principalSid = principal.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase)
                        ? new SecurityIdentifier(principal).Value
                        : ((SecurityIdentifier)new NTAccount(principal).Translate(typeof(SecurityIdentifier))).Value;
                    if (!sid.Equals(principalSid, StringComparison.OrdinalIgnoreCase))
                        continue;
                    dynamic action = definition.Actions.Item(1);
                    dynamic trigger = definition.Triggers.Item(1);
                    if ((int)action.Type != 0 || (int)trigger.Type != 9 ||
                        !string.Equals((string)action.Path, legacy, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals((string)action.Arguments, "--tray --scheduled", StringComparison.Ordinal))
                        continue;
                    string triggerUser = trigger.UserId;
                    if (string.IsNullOrWhiteSpace(triggerUser))
                        continue;
                    string triggerSid = triggerUser.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase)
                        ? new SecurityIdentifier(triggerUser).Value
                        : ((SecurityIdentifier)new NTAccount(triggerUser).Translate(typeof(SecurityIdentifier))).Value;
                    if (!sid.Equals(triggerSid, StringComparison.OrdinalIgnoreCase))
                        continue;
                    // Retain existing task definition, enabled state, principal and ACL.
                    string sddl = task.GetSecurityDescriptor(7);
                    action.Path = executable;
                    action.WorkingDirectory = directory;
                    // UPDATE | DONT_ADD_PRINCIPAL_ACE; no new task or credential.
                    root.RegisterTaskDefinition(name, definition, 20, sid, null, 3, sddl);
                }
                catch (Exception error)
                {
                    success = false;
                    TemperatureDiagnostics.Log("Legacy sensor task migration failed: " + error);
                }
            }
            return success;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Sensor startup migration failed: " + error);
            return false;
        }
    }

    // MSI removes its own files. Retire the old directory without following
    // junctions or recursively deleting files that may belong to the user.
    // Unowned remnants are preserved in a protected sibling backup, never
    // loaded into the new application directory.
    internal static bool RetireLegacyDirectory()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!identity.IsSystem)
                return false;
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string directory = Path.GetDirectoryName(Path.GetFullPath(Environment.ProcessPath!))!;
            if (!directory.Equals(Path.Combine(programFiles, "LegionShell"), StringComparison.OrdinalIgnoreCase))
                return false;
            string legacy = Path.Combine(programFiles, "Open-Shell");
            if (!Directory.Exists(legacy))
                return true;
            if ((File.GetAttributes(legacy) & FileAttributes.ReparsePoint) != 0)
                return false;
            // Only delete known empty directories, never recurse.
            string skins = Path.Combine(legacy, "Skins");
            if (Directory.Exists(skins) &&
                (File.GetAttributes(skins) & FileAttributes.ReparsePoint) == 0 &&
                !Directory.EnumerateFileSystemEntries(skins).Any())
                Directory.Delete(skins, false);
            if (!Directory.EnumerateFileSystemEntries(legacy).Any())
            {
                Directory.Delete(legacy, false);
                return true;
            }
            // If MSI left custom skins or other unowned files, retain them
            // in an isolated sibling directory rather than delete user data.
            string backup = Path.Combine(programFiles, "LegionShell-legacy-backup-" + Guid.NewGuid().ToString("N"));
            Directory.Move(legacy, backup);
            TemperatureDiagnostics.Log("Preserved old Open-Shell remnants at " + backup);
            return true;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("Legacy installation directory retirement failed: " + error);
            return false;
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
