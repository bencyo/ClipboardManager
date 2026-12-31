namespace ClipboardManager.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    public bool IsOwner { get; private set; }
    public SingleInstanceGuard(string name)
    {
        _mutex = new Mutex(false, name);
        try { IsOwner = _mutex.WaitOne(0); }
        catch (AbandonedMutexException) { IsOwner = true; }
    }
    public void Dispose()
    {
        if (IsOwner) { _mutex.ReleaseMutex(); IsOwner = false; }
        _mutex.Dispose();
    }
}
