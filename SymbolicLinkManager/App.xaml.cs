using System.Threading;
using System.Windows;

namespace SymbolicLinkManager;

public partial class App : Application
{
    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(initiallyOwned: true, "Global\\SymbolicLinkManager_SingleInstance", out bool createdNew);

        if (!createdNew)
        {
            MessageBox.Show(
                "Symbolic Link Manager is already running.",
                "Already Running",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            _mutex.Dispose();
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}

