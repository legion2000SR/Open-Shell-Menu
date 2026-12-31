using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32.SafeHandles;

internal sealed class SensorServiceClient : IDisposable
{
    // Avoid GENERIC_WRITE, which also grants FILE_CREATE_PIPE_INSTANCE.
    internal const PipeAccessRights Access = PipeAccessRights.ReadData | PipeAccessRights.WriteData |
        PipeAccessRights.ReadAttributes | PipeAccessRights.ReadPermissions | PipeAccessRights.Synchronize;
    private NamedPipeClientStream? pipe;
    private readonly SensorRetry retry = new();
    private long checkInstallation;
    internal int LimitDelay(int normal, long now) => retry.LimitDelay(normal, now);
    internal bool ProbeDue(long now) => retry.ProbeDue(now);
    private readonly byte[] request = new byte[1], response = new byte[Indicator.Defaults.Length * 4];

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateFile(string path, PipeAccessRights access,
        int share, IntPtr security, int disposition, int flags, IntPtr template);

    private static NamedPipeClientStream Connect(CancellationToken stop, bool start = true)
    {
        using var service = new ServiceController(SensorServiceSetup.Name);
        int lastError = 0;
        long until = Environment.TickCount64 + 8000;
        while (Environment.TickCount64 < until)
        {
            stop.ThrowIfCancellationRequested();
            service.Refresh();
            if (service.Status == ServiceControllerStatus.Stopped)
            {
                if (!start) throw new IOException("No active hardware session.");
                try { service.Start(); }
                catch (InvalidOperationException) when (AlreadyStarting(service)) { }
            }
            // OPEN_EXISTING, FILE_FLAG_OVERLAPPED, SECURITY_SQOS_PRESENT |
            // SECURITY_ANONYMOUS. A pipe server cannot impersonate the tray.
            var handle = CreateFile(@"\\.\pipe\" + SensorServiceSetup.Pipe, Access, 0,
                IntPtr.Zero, 3, 0x40100000, IntPtr.Zero);
            if (!handle.IsInvalid)
            {
                var client = new NamedPipeClientStream(PipeDirection.InOut, true, true, handle);
                try
                {
                    var owner = (SecurityIdentifier?)client.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
                    if (owner?.IsWellKnown(WellKnownSidType.LocalSystemSid) != true)
                        throw new UnauthorizedAccessException("Unexpected sensor pipe owner.");
                    return client;
                }
                catch { client.Dispose(); throw; }
            }
            lastError = Marshal.GetLastWin32Error();
            handle.Dispose();
            stop.WaitHandle.WaitOne(100);
        }
        throw new IOException($"Sensor service {service.Status}, pipe error {lastError}: " +
            new System.ComponentModel.Win32Exception(lastError).Message);
    }

    private static bool AlreadyStarting(ServiceController service)
    {
        service.Refresh();
        return service.Status is ServiceControllerStatus.StartPending or ServiceControllerStatus.Running;
    }

    internal static List<SystemInformationForm.Entry> ReadInventory()
    {
        using var timeout = new CancellationTokenSource(6500);
        using var channel = Connect(timeout.Token, start: false);
        channel.WriteAsync(new byte[] { HardwareReadings.Request }, timeout.Token).AsTask().GetAwaiter().GetResult();
        var length = new byte[4];
        channel.ReadExactlyAsync(length, timeout.Token).AsTask().GetAwaiter().GetResult();
        int size = BitConverter.ToInt32(length);
        if (size is < 2 or > HardwareReadings.MaxBytes) throw new InvalidDataException();
        var data = new byte[size];
        channel.ReadExactlyAsync(data, timeout.Token).AsTask().GetAwaiter().GetResult();
        return HardwareReadings.Decode(data);
    }

    internal bool TryRead(int mask, CancellationToken stop, out SensorSnapshot sample)
    {
        sample = SensorSnapshot.Unavailable;
        if (mask == 0) { Reset(); return false; }
        long now = Environment.TickCount64;
        if (now < checkInstallation || !retry.Ready(now)) return false;
        try
        {
            if (pipe == null)
            {
                if (!SensorServiceSetup.Installed)
                {
                    retry.Reset();
                    checkInstallation = Environment.TickCount64 + 30000;
                    return false;
                }
                pipe = Connect(stop);
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(12000);
            request[0] = (byte)mask;
            pipe.WriteAsync(request, timeout.Token).AsTask().GetAwaiter().GetResult();
            pipe.ReadExactlyAsync(response.AsMemory(0, mask >= 128 ? response.Length : 8), timeout.Token).AsTask().GetAwaiter().GetResult();
            retry.Reset();
            sample = Indicator.Decode(response, mask);
            return true;
        }
        catch (Exception error)
        {
            Dispose();
            retry.Failed(Environment.TickCount64);
            if (!stop.IsCancellationRequested)
                TemperatureDiagnostics.Log("Sensor service unavailable, using local sensors: " + error.Message);
            return false;
        }
    }

    internal void Reset()
    {
        Dispose();
        retry.Reset();
        checkInstallation = 0;
    }

    public void Dispose()
    {
        pipe?.Dispose();
        pipe = null;
    }

    internal static bool Verify()
    {
        using var client = new SensorServiceClient();
        if (!SensorRetry.Verify() || !SensorRecovery.Verify() || !SensorSourcePolicy.Verify() ||
            client.TryRead(0, default, out _)) return false;
        using var service = new ServiceController(SensorServiceSetup.Name);
        if (service.Status != ServiceControllerStatus.Stopped) return false;
        // Inventory must not start the service by itself, even on an elevated runner.
        try { ReadInventory(); return false; }
        catch (IOException) { }
        service.Refresh();
        if (service.Status != ServiceControllerStatus.Stopped) return false;
        // Break a live connection and keep the same client through fallback
        // and demand restart. This command runs on an isolated Windows runner.
        if (!client.TryRead(1, default, out _) || !client.TryRead(129, default, out var expanded) ||
            expanded.Metrics?.Length != Indicator.Defaults.Length) return false;
        // Allow an empty snapshot on virtual machines. The verified service
        // must respond on its second pipe and keep the first channel usable.
        var snapshot = ReadInventory();
        var cached = ReadInventory();
        if (!cached.SequenceEqual(snapshot) || !client.TryRead(129, default, out var resumed) ||
            resumed.Metrics?.Length != Indicator.Defaults.Length) return false;
        service.Refresh();
        service.Stop();
        service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
        if (client.TryRead(1, default, out _)) return false;
        int delay = client.LimitDelay(30000, Environment.TickCount64);
        if (delay < 1 || delay > 1000) return false;
        Thread.Sleep(delay + 50);
        for (int pass = 0; pass < 2; pass++)
        {
            if (!client.TryRead(1, default, out _) || client.TryRead(0, default, out _)) return false;
            service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(12));
        }
        return true;
    }
}
