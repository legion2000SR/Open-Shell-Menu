using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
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

    internal static bool IsCompatibleInstalled()
    {
        try
        {
            // The 64-bit uninstall key is used by LibreHardwareMonitor's
            // existing PawnIO integration. Do not assume an installation
            // exists merely because a driver binary is lying on disk.
            using var machine = RegistryKey.OpenBaseKey(
                RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            string? versionText = key?.GetValue("DisplayVersion") as string;
            return Version.TryParse(versionText, out var installed) &&
                installed >= MinimumVersion;
        }
        catch (Exception)
        {
            return false;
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

    internal static async Task<DriverInstallResult> InstallWithConsentAsync()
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
                Arguments = "-install -silent",
                UseShellExecute = true,
                Verb = "runas"
            });
            if (process == null)
                return new(false, false, "Windows did not start the PawnIO driver installer.");

            await process.WaitForExitAsync();
            return process.ExitCode switch
            {
                0 when IsCompatibleInstalled() =>
                    new(true, false, "PawnIO was installed. LegionShell will retry CPU sensing."),
                0 =>
                    new(false, false, "PawnIO setup finished, but the installed driver could not be verified."),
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
