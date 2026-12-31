using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Dinamik;

public partial class App : Application
{
    // Also named in the installer, which uses it to notice a running copy.
    const string InstanceName = "Dinamik.SingleInstance";

    Mutex? _instance;
    EventWaitHandle? _openSettings;
    IslandWindow? _island;
    SettingsWindow? _settings;
    TrayIcon? _tray;

    public App()
    {
        if (Environment.GetCommandLineArgs().Contains("--restore-banners")) // run by the uninstaller
        {
            WindowsBanners.Restore();
            Environment.Exit(0);
        }
        InitializeComponent();
        UnhandledException += (_, e) => Log.Write(e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Settings");
        _instance = new Mutex(true, InstanceName, out bool first);
        if (!first)
        {
            _openSettings.Set(); // starting the app again opens settings in the running copy
            Environment.Exit(0);
        }
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        Settings.Load();
        _island = new IslandWindow();
        _island.SettingsRequested += OpenSettings;
        _island.Closed += (_, _) => Quit(); // the installer or Windows asked us to close
        _tray = new TrayIcon(_island, OpenSettings, Quit);
        _island.ShowIsland();
        var ui = DispatcherQueue.GetForCurrentThread();
        ThreadPool.RegisterWaitForSingleObject(_openSettings, (_, _) => ui.TryEnqueue(OpenSettings), null, -1, false);
    }

    void OpenSettings()
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow(_island!.Calendar, _island.Extensions, _island.Updater);
            _settings.Closed += (_, _) => _settings = null;
        }
        _settings.Activate();
        Native.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(_settings));
    }

    void Quit()
    {
        WindowsBanners.Restore(); // without the island, Windows should show them again
        _tray?.Dispose();
        Environment.Exit(0);
    }
}
