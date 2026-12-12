namespace Cockpit.Host;

/// <summary>One app instance per user session; a second launch asks the first to show its window.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Cockpit.SingleInstance";
    private const string EventName = @"Local\Cockpit.Activate";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly CancellationTokenSource _cts = new();

    public bool IsFirst { get; }

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var created);
        IsFirst = created;
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public void SignalFirst() => _activate.Set();

    public void ListenForActivation(Action onActivate)
    {
        var thread = new Thread(() =>
        {
            var handles = new[] { _activate, _cts.Token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0) onActivate();
        }) { IsBackground = true, Name = "SingleInstanceListener" };
        thread.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (IsFirst) _mutex.ReleaseMutex();
        _mutex.Dispose();
        _activate.Dispose();
    }
}
