using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace SkyBadge.Services;

/// <summary>
/// 只允许一个实例。第二个进程启动时把已有窗口叫到前面，然后自己退出。
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\SkyBadge.Single";
    private const string SignalName = @"Local\SkyBadge.SingleSignal";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly CancellationTokenSource _cancel = new();
    private Thread? _listener;

    private SingleInstanceGuard(Mutex mutex, EventWaitHandle signal)
    {
        _mutex = mutex;
        _signal = signal;
    }

    public event Action? Activated;

    public static bool TryAcquire(out SingleInstanceGuard? guard)
    {
        guard = null;
        var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            if (EventWaitHandle.TryOpenExisting(SignalName, out var existing))
            {
                try
                {
                    existing.Set();
                }
                finally
                {
                    existing.Dispose();
                }
            }

            return false;
        }

        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName);
        guard = new SingleInstanceGuard(mutex, signal);
        guard.StartListening();
        return true;
    }

    private void StartListening()
    {
        _listener = new Thread(() =>
        {
            var handles = new WaitHandle[] { _signal, _cancel.Token.WaitHandle };
            while (!_cancel.IsCancellationRequested)
            {
                var index = WaitHandle.WaitAny(handles);
                if (index != 0) return;
                Activated?.Invoke();
            }
        })
        {
            IsBackground = true,
            Name = "SkyBadge.SingleInstance",
        };
        _listener.Start();
    }

    public void Dispose()
    {
        _cancel.Cancel();
        _signal.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
        }

        _mutex.Dispose();
        _cancel.Dispose();
    }
}
