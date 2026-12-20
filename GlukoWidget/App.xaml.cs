using System.Windows;

namespace GlukoWidget;

public partial class App : Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _activate;
    private const string ActivateEventName = "GlukoWidget_Activate_v1";
    private readonly HashSet<string> _shownErrors = new();
    private bool _errorDialogOpen;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool demo = e.Args.Contains("--demo");
        L.Set(demo && ArgValue(e.Args, "--lang") is { } demoLang ? demoLang : AppSettings.Load().Language);
        string? snapshot = ArgValue(e.Args, "--snapshot");
        double? demoMg = double.TryParse(ArgValue(e.Args, "--demo-mg"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;

        if (e.Args.Contains("--uninstall"))
        {
            Installer.Uninstall();
            Shutdown();
            return;
        }

        // Spuštěno mimo instalační složku (např. stažený GlukoWidget-Setup.exe) -> nabídnout instalaci.
        if (!demo && !e.Args.Contains("--portable") && !Installer.IsRunningInstalledCopy)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var inst = new InstallWindow();
            inst.ShowDialog();
            if (!inst.RunPortable)
            {
                Shutdown();
                return;
            }
            ShutdownMode = ShutdownMode.OnMainWindowClose;
        }

        if (!demo)
        {
            _mutex = new Mutex(true, "GlukoWidget_SingleInstance_v1", out bool created);
            if (!created)
            {
                // už běží – dát mu vědět, ať se ukáže
                try { if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var ev)) using (ev) ev.Set(); }
                catch { }
                Shutdown();
                return;
            }
            ListenForSecondInstance();
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Error("Neošetřená chyba (UI)", ex.Exception);
            ex.Handled = true;
            ShowErrorOnce(ex.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
        {
            if (ex.ExceptionObject is Exception x) Log.Error("Neošetřená chyba (proces)", x);
        };
        TaskScheduler.UnobservedTaskException += (_, ex) =>
        {
            Log.Error("Nesledovaná chyba úlohy", ex.Exception);
            ex.SetObserved();
        };
        Log.Info($"Start {typeof(App).Assembly.GetName().Version}{(demo ? " (demo)" : "")}");

        int demoPeople = int.TryParse(ArgValue(e.Args, "--demo-people"), out var dp) ? dp : 1;
        var w = new MainWindow(demo, snapshot, demoMg, demoPeople);
        MainWindow = w;
        w.Show();
    }

    /// <summary>Stejná chyba se ukáže nejvýš jednou a nikdy víc oken najednou (opakující se chyba z časovače).</summary>
    private void ShowErrorOnce(Exception ex)
    {
        string key = ex.GetType().FullName + "|" + ex.Message;
        if (_errorDialogOpen || !_shownErrors.Add(key)) return;
        _errorDialogOpen = true;
        try
        {
            MessageBox.Show(L.T("UnexpectedError") + "\n" + ex.Message + "\n\n" + L.F("ErrSeeLog", Log.FilePath), "Gluko Widget",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _errorDialogOpen = false; }
    }

    private void ListenForSecondInstance()
    {
        try
        {
            _activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            var t = new Thread(() =>
            {
                while (true)
                {
                    try { _activate.WaitOne(); } catch { return; }
                    Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.OnSecondInstance());
                }
            }) { IsBackground = true, Name = "GlukoWidget.Activate" };
            t.Start();
        }
        catch (Exception ex) { Log.Error("Signál druhého spuštění", ex); }
    }

    private static string? ArgValue(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
