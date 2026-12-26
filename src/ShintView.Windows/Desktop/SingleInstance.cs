using Windows.Win32;

namespace ShintView.Windows.Desktop;

public sealed class SingleInstance : IDisposable
{
    private const string Name = @"Local\VortexLabs-Arts.ShintView";
    private const uint AnyProcess = uint.MaxValue;

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private RegisteredWaitHandle? _listening;

    private SingleInstance(Mutex mutex, EventWaitHandle signal)
    {
        _mutex = mutex;
        _signal = signal;
    }

    public static SingleInstance? TryStart()
    {
        var mutex = new Mutex(initiallyOwned: false, Name, out var isFirst);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, $"{Name}.Open");
        if (isFirst)
        {
            return new SingleInstance(mutex, signal);
        }

        PInvoke.AllowSetForegroundWindow(AnyProcess);
        signal.Set();
        signal.Dispose();
        mutex.Dispose();
        return null;
    }

    public void WhenStartedAgain(Action open) => _listening = ThreadPool.RegisterWaitForSingleObject(
        _signal, (_, _) => open(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _listening?.Unregister(null);
        _signal.Dispose();
        _mutex.Dispose();
    }
}
