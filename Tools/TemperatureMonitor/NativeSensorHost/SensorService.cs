using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using LibreHardwareMonitor.Hardware;

// Session 0 has no UI and never reads the SYSTEM profile's tray settings.
// Connected trays supply demand. Only a one-byte sensor mask is accepted.
internal sealed class SensorService : ServiceBase
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly object hardware = new();
    private Computer? computer;
    private int activeMask;
    private readonly SensorRecovery recovery = new();
    private Task? listener;

    public SensorService()
    {
        ServiceName = SensorServiceSetup.Name;
        AutoLog = false;
    }

    protected override void OnStart(string[] args)
    {
        listener = Task.Run(ListenAsync);
        _ = listener.ContinueWith(_ =>
        {
            if (!lifetime.IsCancellationRequested) Stop();
        }, TaskScheduler.Default);
    }

    protected override void OnStop()
    {
        lifetime.Cancel();
        listener?.Wait(TimeSpan.FromSeconds(5));
    }

    private static NamedPipeServerStream CreatePipe()
    {
        var acl = new PipeSecurity();
        acl.SetOwner(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null));
        void Grant(WellKnownSidType sid, PipeAccessRights rights, AccessControlType type) =>
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(sid, null), rights, type));
        Grant(WellKnownSidType.NetworkSid, PipeAccessRights.FullControl, AccessControlType.Deny);
        Grant(WellKnownSidType.LocalSystemSid, PipeAccessRights.FullControl, AccessControlType.Allow);
        foreach (var sid in new[] { WellKnownSidType.InteractiveSid, WellKnownSidType.BuiltinAdministratorsSid })
            Grant(sid, SensorServiceClient.Access, AccessControlType.Allow);
        return NamedPipeServerStreamAcl.Create(SensorServiceSetup.Pipe, PipeDirection.InOut,
            8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 128, 128, acl);
    }

    private async Task ListenAsync()
    {
        using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var sessions = new List<Task>();
        using var slots = new SemaphoreSlim(8);
        try
        {
            int clients = 0;
            object gate = new();
            // Bound an orphaned StartService call. A live pipe cancels this deadline.
            shutdown.CancelAfter(10000);
            while (!shutdown.IsCancellationRequested)
            {
                await slots.WaitAsync(shutdown.Token);
                var pipe = CreatePipe();
                try { await pipe.WaitForConnectionAsync(shutdown.Token); }
                catch { pipe.Dispose(); throw; }
                lock (gate)
                {
                    ++clients;
                    shutdown.CancelAfter(Timeout.Infinite);
                }
                sessions.RemoveAll(t => t.IsCompleted);
                sessions.Add(ServeAsync(pipe, shutdown.Token).ContinueWith(_ =>
                {
                    lock (gate)
                        if (--clients == 0) shutdown.CancelAfter(1000);
                    slots.Release();
                }, TaskScheduler.Default));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            ExitCode = error.HResult;
            System.Diagnostics.Trace.WriteLine(error);
        }
        finally
        {
            shutdown.Cancel();
            await Task.WhenAll(sessions);
            lock (hardware) CloseComputer();
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        using (pipe)
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            var request = new byte[1];
            var response = new byte[Indicator.Defaults.Length * 4];
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    // The slowest tray refresh is 30 seconds. A disconnected
                    // tray ends the read immediately, even on process death.
                    deadline.CancelAfter(45000);
                    if (await pipe.ReadAsync(request, deadline.Token) != 1 || !Indicator.ValidRequest(request[0]))
                        return;
                    SensorSnapshot sample;
                    lock (hardware)
                    {
                        stop.ThrowIfCancellationRequested();
                        sample = Sample(request[0]);
                    }
                    int length = Indicator.Encode(sample, response, request[0]);
                    await pipe.WriteAsync(response.AsMemory(0, length), deadline.Token);
                    await Task.Delay(500, stop);
                }
            }
            catch (Exception error) { System.Diagnostics.Trace.WriteLine(error); }
        }
    }

    private SensorSnapshot Sample(int mask)
    {
        try
        {
            if (computer == null || activeMask != mask)
            {
                CloseComputer();
                computer = new Computer { IsCpuEnabled = (mask & 1) != 0, IsGpuEnabled = (mask & 2) != 0, IsStorageEnabled = (mask & 4) != 0 };
                computer.Open();
                activeMask = mask;
            }
            return recovery.Read(computer, mask >= 128);
        }
        catch { CloseComputer(); throw; }
    }

    private void CloseComputer()
    {
        try { computer?.Close(); } catch { }
        computer = null;
        activeMask = 0;
    }
}
