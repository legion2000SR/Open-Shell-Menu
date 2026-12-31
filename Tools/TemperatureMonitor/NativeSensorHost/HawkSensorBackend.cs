using System.IO.Compression;
using System.Reflection;
using System.Reflection.PortableExecutable;
using BlackSharp.Hardware.Memory.Access;
using BlackSharp.Driver.Devices;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.KernelDriver;

// All hardware sessions, including the service and legacy diagnostic modes,
// select HAWK explicitly. Computer.Close releases the upstream driver on
// the last local session; its default lifecycle stops/deletes the driver
// when no clients remain. Basic inventory and RAM/network utilisation need no driver.
internal static class HawkSensorBackend
{
    internal static void Open(Computer computer)
    {
        HardwareDriver.Kind = HardwareDriverKind.Hawk;
        computer.Open();
    }

    // The pinned LHM package keeps the session factory internal. Bind its
    // existing memory transport only. Never open a second driver or switch
    // providers if the factory is absent or the session has closed.
    private static readonly PropertyInfo? Session = typeof(HardwareDriver).GetProperty(
        "Instance", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo? MemoryFactory = Session?.PropertyType.GetMethod("CreateMemory", Type.EmptyTypes);
    internal static bool MemoryBindingAvailable => MemoryFactory?.ReturnType == typeof(IMemoryHardwareAccess);

    internal static IMemorySMBusTransport? MemoryBus(Computer computer)
    {
        if (!computer.IsOpen || !computer.IsMemoryEnabled || HardwareDriver.Kind != HardwareDriverKind.Hawk ||
            !MemoryBindingAvailable || Session?.GetValue(null) is not { } driver) return null;
        return (MemoryFactory!.Invoke(driver, null) as IMemoryHardwareAccess)?.SMBus;
    }

    // Exercise the published host's actual session path without requiring
    // physical temperature sensors on virtual CI machines. Check CPU-only,
    // GPU-only, and the combined path that the ordinary tray opens.
    internal static bool VerifySession()
    {
        foreach (int groups in new[] { 1, 2, 3 })
        {
            var computer = new Computer
            {
                IsCpuEnabled = (groups & 1) != 0,
                IsGpuEnabled = (groups & 2) != 0
            };
            try
            {
                Open(computer);
                var sample = SensorReader.Read(computer, true, groups);
                TemperatureDiagnostics.Log($"HAWK session check groups={groups}; CPU available={sample.Cpu.HasValue}; GPU available={sample.Gpu.HasValue}.");
            }
            catch (Exception error)
            {
                TemperatureDiagnostics.Log($"HAWK session check failed for groups={groups}: {error}");
                return false;
            }
            finally
            {
                computer.Close();
            }
            if (computer.IsOpen) return false;
        }
        return true;
    }

    // Non-invasive single-file packaging check: no elevated device opens,
    // driver/service registration or hardware reads on CI. The build also
    // checks the Authenticode signature of the same pinned package resource.
    internal static bool Verify()
    {
        try
        {
            HardwareDriver.Kind = HardwareDriverKind.Hawk;
            if (HardwareDriver.Kind != HardwareDriverKind.Hawk) return false;
            using var compressed = typeof(DriverDevice).Assembly.GetManifestResourceStream("HAWK.sys.gz");
            if (compressed == null) return false;
            using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            using var image = new MemoryStream();
            gzip.CopyTo(image);
            image.Position = 0;
            using var pe = new PEReader(image);
            return pe.PEHeaders.CoffHeader.Machine == Machine.Amd64 &&
                pe.PEHeaders.PEHeader is { } header &&
                header.CertificateTableDirectory.Size > 0;
        }
        catch (Exception error)
        {
            TemperatureDiagnostics.Log("HAWK payload verification failed: " + error);
            return false;
        }
    }
}
