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
    private long nextAttempt;
    private readonly byte[] request = new byte[1], response = new byte[8];

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateFile(string path, PipeAccessRights access,
        int share, IntPtr security, int disposition, int flags, IntPtr template);

    private static NamedPipeClientStream Connect(CancellationToken stop)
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

    internal bool TryRead(int mask, CancellationToken stop, out SensorSnapshot sample)
    {
        sample = SensorSnapshot.Unavailable;
        if (mask == 0) { Reset(); return false; }
        if (Environment.TickCount64 < nextAttempt) return false;
        try
        {
            if (pipe == null)
            {
                if (!SensorServiceSetup.Installed)
                {
                    nextAttempt = Environment.TickCount64 + 30000;
                    return false;
                }
                pipe = Connect(stop);
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(12000);
            request[0] = (byte)mask;
            pipe.WriteAsync(request, timeout.Token).AsTask().GetAwaiter().GetResult();
            pipe.ReadExactlyAsync(response, timeout.Token).AsTask().GetAwaiter().GetResult();
            float? Value(int offset)
            {
                float value = BitConverter.ToSingle(response, offset);
                return float.IsFinite(value) ? value : null;
            }
            sample = new SensorSnapshot(Value(0), Value(4), "CPU", "GPU");
            return true;
        }
        catch (Exception error)
        {
            Reset();
            nextAttempt = Environment.TickCount64 + 5000;
            if (!stop.IsCancellationRequested)
                TemperatureDiagnostics.Log("Sensor service unavailable, using local sensors: " + error.Message);
            return false;
        }
    }

    internal void Reset()
    {
        Dispose();
        nextAttempt = 0;
    }

    public void Dispose()
    {
        pipe?.Dispose();
        pipe = null;
    }

    internal static bool Verify()
    {
        using var client = new SensorServiceClient();
        if (client.TryRead(0, default, out _)) return false;
        using var service = new ServiceController(SensorServiceSetup.Name);
        if (service.Status != ServiceControllerStatus.Stopped) return false;
        for (int pass = 0; pass < 2; pass++)
        {
            if (!client.TryRead(1, default, out _) || client.TryRead(0, default, out _)) return false;
            service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(12));
        }
        return true;
    }
}
