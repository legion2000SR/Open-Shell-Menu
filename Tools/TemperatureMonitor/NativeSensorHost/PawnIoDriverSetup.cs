using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.ServiceProcess;
using Microsoft.Win32;

// PawnIO is a *driver dependency*, not another monitoring application.
// The signed official setup is staged beside NativeSensorHost.exe by the
// LegionShell installer. It is never executed without user permission and UAC.
internal static class PawnIoDriverSetup
{
    private const string InstallerName = "PawnIO_setup.exe";
    private const long ExpectedLength = 3410960;
    private const string ExpectedSha256 =
        "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
    private static readonly Version MinimumVersion = new(2, 0);

    internal static string InstallerPath =>
        Path.Combine(AppContext.BaseDirectory, InstallerName);

    // The uninstall registration is only package metadata. Confirm that
    // Windows actually has a configured kernel-driver service and its binary.
    // Keep this check cheap: the tray calls it only when CPU readings are missing.
    internal static bool IsCompatibleInstalled() => CheckRegistration(out _);

    private static bool CheckRegistration(out string detail)
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(
                RegistryHive.LocalMachine, RegistryView.Registry64);
            using var package = machine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            string? versionText = package?.GetValue("DisplayVersion") as string;
            if (!Version.TryParse(versionText, out var installed) || installed < MinimumVersion)
            {
                detail = "PawnIO package version is missing or incompatible.";
                return false;
            }

            using var service = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            if (service == null)
            {
                detail = $"PawnIO {installed} is registered as installed, but its driver service is missing.";
                return false;
            }

            int type = Convert.ToInt32(service.GetValue("Type") ?? 0);
            int start = Convert.ToInt32(service.GetValue("Start") ?? 4);
            if (type != 1 || start is < 0 or >= 4)
            {
                detail = $"PawnIO {installed} has an invalid or disabled kernel-driver service.";
                return false;
            }

            string? driver = ResolveDriverPath(service.GetValue("ImagePath") as string,
                Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (driver == null || !File.Exists(driver))
            {
                detail = $"PawnIO {installed} is registered, but its configured driver file could not be found.";
                return false;
            }

            detail = $"PawnIO {installed}: kernel-driver registration and file are present.";
            return true;
        }
        catch (Exception error)
        {
            detail = "Could not verify PawnIO registration: " + error.GetType().Name;
            return false;
        }
    }

    // Resolve only the Windows service ImagePath variants needed to inspect
    // a driver file. Never execute or load a path taken from the registry.
    private static string? ResolveDriverPath(string? imagePath, string windows)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || string.IsNullOrWhiteSpace(windows))
            return null;
        string path = Environment.ExpandEnvironmentVariables(imagePath.Trim().Trim('"'));
        const string systemRoot = @"\SystemRoot\";
        const string ntPrefix = @"\??\";
        if (path.StartsWith(systemRoot, StringComparison.OrdinalIgnoreCase))
            path = Path.Combine(windows, path[systemRoot.Length..]);
        else if (path.StartsWith(ntPrefix, StringComparison.Ordinal))
            path = path[ntPrefix.Length..];
        else if (path.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase))
            path = Path.Combine(windows, path);
        // Do not inspect network paths or device namespaces.
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            path = path[4..];
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' ||
            path[2] != '\\' || !Path.IsPathFullyQualified(path) ||
            !string.Equals(Path.GetFileName(path), "PawnIO.sys", StringComparison.OrdinalIgnoreCase))
            return null;
        return path;
    }

    internal static bool VerifyRegistrationPaths()
    {
        const string windows = @"C:\Windows";
        const string expected = @"C:\Windows\System32\drivers\PawnIO.sys";
        return ResolveDriverPath(@"\SystemRoot\System32\drivers\PawnIO.sys", windows) == expected &&
            ResolveDriverPath(@"System32\drivers\PawnIO.sys", windows) == expected &&
            ResolveDriverPath(@"\??\C:\Windows\System32\drivers\PawnIO.sys", windows) == expected &&
            ResolveDriverPath(expected, windows) == expected &&
            ResolveDriverPath(@"D:\Windows\System32\DriverStore\FileRepository\pawnio.inf_amd64_test\PawnIO.sys", windows) != null &&
            ResolveDriverPath(@"C:\Windows\System32\drivers\other.sys", windows) == null &&
            ResolveDriverPath(@"\\server\share\PawnIO.sys", windows) == null &&
            ResolveDriverPath(null, windows) == null;
    }

    // Check SCM separately on demand; a valid registration does not prove
    // the driver is running or that its sensor modules can be accessed.
    internal static string DescribeInstallation()
    {
        CheckRegistration(out string detail);
        try
        {
            using var service = new ServiceController("PawnIO");
            return detail + $" Driver service state: {service.Status}.";
        }
        catch (Exception error)
        {
            return detail + " Driver service state unavailable: " +
                (error.InnerException?.Message ?? error.Message);
        }
    }

    private static DriverInstallResult VerifyAfterSetup()
    {
        bool registered = CheckRegistration(out string detail);
        if (!registered)
            return new(false, false, "PawnIO setup exited, but Windows has not verified the driver. " + detail +
                " Try the interactive setup and restart Windows.");

        try
        {
            using var service = new ServiceController("PawnIO");
            if (service.Status == ServiceControllerStatus.Running)
                return new(true, false, detail + " The driver is running. LegionShell will retry CPU sensing.");

            return new(true, true, detail + $" Service state: {service.Status}. Restart Windows and check CPU sensing again.");
        }
        catch (Exception error)
        {
            return new(false, false, detail + " Could not confirm that the driver is running: " +
                (error.InnerException?.Message ?? error.Message) + ". Check the interactive installer and restart Windows.");
        }
    }

    internal static bool VerifyPackagedInstaller(out string error)
    {
        try
        {
            var installer = new FileInfo(InstallerPath);
            if (!installer.Exists)
            {
                error = "The LegionShell setup did not include the PawnIO driver installer.";
                return false;
            }
            if (installer.Length != ExpectedLength)
            {
                error = "The bundled PawnIO installer has an unexpected file size.";
                return false;
            }

            using var input = installer.OpenRead();
            string hash = Convert.ToHexString(SHA256.HashData(input));
            if (!hash.Equals(ExpectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                error = "The bundled PawnIO installer failed its SHA-256 integrity check.";
                return false;
            }

            error = "";
            return true;
        }
        catch (Exception exception)
        {
            error = "Cannot verify the bundled PawnIO installer: " + exception.Message;
            return false;
        }
    }

    internal static async Task<DriverInstallResult> InstallWithConsentAsync(bool interactive = false)
    {
        // Call only following a positive LegionShell consent dialog. The
        // Windows UAC dialog is a second, independent permission check.
        if (!VerifyPackagedInstaller(out string error))
            return new(false, false, error);

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = InstallerPath,
                WorkingDirectory = AppContext.BaseDirectory,
                Arguments = interactive ? "" : "-install -silent",
                UseShellExecute = true,
                Verb = "runas"
            });
            if (process == null)
                return new(false, false, "Windows did not start the PawnIO driver installer.");

            await process.WaitForExitAsync();
            return process.ExitCode switch
            {
                0 => VerifyAfterSetup(),
                3010 =>
                    new(true, true, "PawnIO requires a Windows restart before CPU sensing can be retried."),
                1641 =>
                    new(true, true, "PawnIO requested a Windows restart."),
                1223 or 1602 =>
                    new(false, false, "The PawnIO driver installation was cancelled."),
                var code =>
                    new(false, false, "PawnIO installation failed (exit code " + code + ").")
            };
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return new(false, false, "Windows administrator approval was cancelled.");
        }
        catch (Exception exception)
        {
            return new(false, false, "Could not install PawnIO: " + exception.Message);
        }
    }
}

internal sealed record DriverInstallResult(bool Success, bool RebootRequired, string Message);
