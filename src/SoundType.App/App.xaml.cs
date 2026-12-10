using System.Windows;

namespace SoundType.App;

public partial class App : System.Windows.Application
{
    private readonly SoundType.Core.Services.ErrorLog _errorLog = new();
    private Mutex? _instanceMutex;
    private EventWaitHandle? _restoreSignal;
    private RegisteredWaitHandle? _restoreListener;
    private bool _ownsInstanceMutex;
    internal bool RestoreRequested { get; private set; }
    internal SoundType.Core.Services.ErrorLog ErrorLog => _errorLog;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Share one audio engine/keyboard hook per Windows session. A second launch restores it.
        _restoreSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SoundType.Restore");
        _instanceMutex = new Mutex(false, @"Local\SoundType.Instance");
        try
        {
            _ownsInstanceMutex = _instanceMutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            _ownsInstanceMutex = true;
        }

        if (!_ownsInstanceMutex)
        {
            _restoreSignal.Set();
            Shutdown();
            return;
        }

        _restoreListener = ThreadPool.RegisterWaitForSingleObject(_restoreSignal, (_, _) =>
        {
            if (Dispatcher.HasShutdownStarted) return;
            _ = Dispatcher.InvokeAsync(() =>
            {
                RestoreRequested = true;
                if (MainWindow is MainWindow window) window.RestoreForLaunch();
            });
        }, null, Timeout.Infinite, executeOnlyOnce: false);
        RegisterErrorHandlers();
        base.OnStartup(e);
    }

    private void RegisterErrorHandlers()
    {
        // SoundType is a background tray utility: one failed UI handler must not take the
        // keyboard hook and audio engine down with it. Log locally and keep running.
        DispatcherUnhandledException += (_, args) =>
        {
            _errorLog.TryWrite("Unhandled UI exception", args.Exception);
            args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _errorLog.TryWrite("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
            {
                _errorLog.TryWrite("Fatal exception", exception);
            }
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _restoreListener?.Unregister(null);
        _restoreSignal?.Dispose();
        if (_ownsInstanceMutex) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
