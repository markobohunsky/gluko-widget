using System.Windows;

namespace GlukoWidget;

public partial class App : Application
{
    private Mutex? _mutex;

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
                Shutdown();
                return;
            }
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(L.T("UnexpectedError") + "\n" + ex.Exception.Message, "Gluko Widget",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            ex.Handled = true;
        };

        int demoPeople = int.TryParse(ArgValue(e.Args, "--demo-people"), out var dp) ? dp : 1;
        var w = new MainWindow(demo, snapshot, demoMg, demoPeople);
        MainWindow = w;
        w.Show();
    }

    private static string? ArgValue(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
