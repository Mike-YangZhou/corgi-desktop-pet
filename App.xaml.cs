using System.Threading;
using System.Windows;

namespace CorgiDesktopPet;

public partial class App : System.Windows.Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _wakeEvent;
    private CancellationTokenSource? _listenerCancellation;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        const string mutexName = "Local\\CorgiDesktopPet_31D28CE4";
        const string eventName = "Local\\CorgiDesktopPet_Wake_31D28CE4";
        _mutex = new Mutex(true, mutexName, out var isFirst);
        if (!isFirst)
        {
            try { EventWaitHandle.OpenExisting(eventName).Set(); } catch { }
            Shutdown();
            return;
        }

        _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
        _listenerCancellation = new CancellationTokenSource();
        var window = new PetWindow();
        MainWindow = window;
        window.Show();

        var token = _listenerCancellation.Token;
        Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                if (_wakeEvent.WaitOne(500))
                    Dispatcher.BeginInvoke(() => window.WakeAndShow());
            }
        }, token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _listenerCancellation?.Cancel();
        _wakeEvent?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
