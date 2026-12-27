using System.IO.Compression;
using System.Reflection.PortableExecutable;
using BlackSharp.Driver.Devices;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.KernelDriver;

// All hardware sessions, including the service and legacy diagnostic modes,
// select HAWK explicitly. Computer.Close releases the upstream driver on
// the last local session; its default lifecycle stops/deletes the driver
// when no clients remain. No driver is opened for inventory or RAM/network.
internal static class HawkSensorBackend
{
    internal static void Open(Computer computer)
    {
        HardwareDriver.Kind = HardwareDriverKind.Hawk;
        computer.Open();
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
