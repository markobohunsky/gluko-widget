using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace GlukoWidget;

/// <summary>
/// Vestavěný instalátor: stejný exe soubor se při spuštění mimo instalační složku nabídne k instalaci
/// do %LOCALAPPDATA%\Programs\GlukoWidget (bez práv správce), vytvoří zástupce a položku
/// v „Nainstalované aplikace“. Parametrem --uninstall se odinstaluje.
/// </summary>
public static class Installer
{
    public const string AppName = "Gluko Widget";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GlukoWidget";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string InstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GlukoWidget");
    public static string InstalledExe => Path.Combine(InstallDir, "GlukoWidget.exe");
    private static string StartMenuLink =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    private static string DesktopLink =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");

    public static bool IsRunningInstalledCopy =>
        Environment.ProcessPath is { } p &&
        string.Equals(Path.GetFullPath(p), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

    public static bool IsInstalled => File.Exists(InstalledExe);

    public static string Version =>
        typeof(Installer).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";

    // ------------------------------------------------------------------ instalace

    public static void Install(bool desktopShortcut, bool autostart)
    {
        string self = Environment.ProcessPath ?? throw new InvalidOperationException("Nelze zjistit cestu programu.");
        StopRunningInstances();
        Directory.CreateDirectory(InstallDir);

        // kopírování (při aktualizaci může soubor chvíli držet ukončovaný proces)
        for (int i = 0; ; i++)
        {
            try { File.Copy(self, InstalledExe, overwrite: true); break; }
            catch (IOException) when (i < 10) { Thread.Sleep(500); }
        }

        CreateShortcut(StartMenuLink, InstalledExe);
        if (desktopShortcut) CreateShortcut(DesktopLink, InstalledExe);
        else TryDelete(DesktopLink);

        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", AppName);
            k.SetValue("DisplayIcon", InstalledExe + ",0");
            k.SetValue("InstallLocation", InstallDir);
            k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        }

        var s = AppSettings.Load();
        s.StartWithWindows = autostart;
        s.Save();
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
        {
            if (run != null)
            {
                if (autostart) run.SetValue("GlukoWidget", $"\"{InstalledExe}\"");
                else if (run.GetValue("GlukoWidget") != null) run.DeleteValue("GlukoWidget", false);
            }
        }
    }

    // ------------------------------------------------------------------ odinstalace

    public static void Uninstall()
    {
        var answer = MessageBox.Show(
            "Opravdu odinstalovat Gluko Widget?\n\nAno – odinstalovat a smazat i uložené nastavení a heslo\n" +
            "Ne – odinstalovat, ale nastavení a heslo ponechat\nStorno – nic nedělat",
            AppName, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return;

        StopRunningInstances();
        TryDelete(StartMenuLink);
        TryDelete(DesktopLink);
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (run?.GetValue("GlukoWidget") != null) run.DeleteValue("GlukoWidget", false);
        }
        catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

        if (answer == MessageBoxResult.Yes)
        {
            try { CredentialStore.Delete(); } catch { }
            try { Directory.Delete(AppSettings.Dir, true); } catch { }
        }

        MessageBox.Show("Gluko Widget byl odinstalován.", AppName, MessageBoxButton.OK, MessageBoxImage.Information);

        // smazání vlastní složky až po ukončení tohoto procesu
        if (Directory.Exists(InstallDir))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{InstallDir}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath(),
            });
        }
    }

    // ------------------------------------------------------------------ pomocné

    /// <summary>Ukončí jiné běžící kopie widgetu (kromě tohoto procesu).</summary>
    private static void StopRunningInstances()
    {
        int me = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName("GlukoWidget"))
        {
            try
            {
                if (p.Id == me) continue;
                p.CloseMainWindow();
                if (!p.WaitForExit(2000)) { p.Kill(); p.WaitForExit(3000); }
            }
            catch { }
            finally { p.Dispose(); }
        }
    }

    private static void CreateShortcut(string linkPath, string target)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);
            var shellType = Type.GetTypeFromProgID("WScript.Shell")!;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic link = shell.CreateShortcut(linkPath);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = target + ",0";
            link.Description = "Widget glukózy pro FreeStyle Libre (LibreLinkUp)";
            link.Save();
        }
        catch { /* zástupce není kritický */ }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}

/// <summary>Okno instalátoru.</summary>
public class InstallWindow : Window
{
    private readonly CheckBox _desktop = new() { Content = "Vytvořit zástupce na ploše", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
    private readonly CheckBox _autostart = new() { Content = "Spouštět automaticky po startu Windows", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
    private readonly CheckBox _launch = new() { Content = "Po dokončení widget spustit", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };

    /// <summary>true = uživatel chce widget spustit jen přenosně (bez instalace).</summary>
    public bool RunPortable { get; private set; }

    public InstallWindow()
    {
        Title = "Gluko Widget – instalace";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };

        Icon = AppIcon;
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        if (AppIcon is { } ic)
            head.Children.Add(new Image { Source = ic, Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 0) });
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Gluko Widget", FontSize = 22, FontWeight = FontWeights.SemiBold });
        titles.Children.Add(new TextBlock { Text = "verze " + Installer.Version, Foreground = Brushes.Gray });
        head.Children.Add(titles);
        root.Children.Add(head);

        root.Children.Add(new TextBlock
        {
            Text = "Widget na plochu zobrazující aktuální glukózu ze senzoru FreeStyle Libre přes účet LibreLinkUp.\n\n" +
                   "Program se nainstaluje jen pro aktuálního uživatele (nejsou potřeba práva správce). " +
                   "Vše potřebné včetně .NET je součástí instalace.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 16, 0, 8),
        });
        root.Children.Add(new TextBlock
        {
            Text = "Složka: " + Installer.InstallDir,
            FontSize = 11.5, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        });
        if (Installer.IsInstalled)
            root.Children.Add(new TextBlock
            {
                Text = "Gluko Widget už je nainstalovaný – instalace ho aktualizuje. Nastavení zůstane zachované.",
                Foreground = Brushes.DarkGoldenrod, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
            });

        root.Children.Add(_desktop);
        root.Children.Add(_autostart);
        root.Children.Add(_launch);

        root.Children.Add(new TextBlock
        {
            Text = "Upozornění: Widget slouží jen pro informaci a není zdravotnickým prostředkem. " +
                   "Léčebná rozhodnutí dělejte podle čtečky nebo aplikace Libre.",
            FontSize = 11.5, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0),
        });

        var buttons = new DockPanel { Margin = new Thickness(0, 18, 0, 0), LastChildFill = false };
        var portable = new Button { Content = "Spustit bez instalace", Padding = new Thickness(10, 4, 10, 4) };
        portable.Click += (_, _) => { RunPortable = true; DialogResult = false; };
        DockPanel.SetDock(portable, Dock.Left);
        buttons.Children.Add(portable);

        var cancel = new Button { Content = "Zrušit", Width = 90, Height = 30, IsCancel = true };
        var install = new Button
        {
            Content = Installer.IsInstalled ? "Aktualizovat" : "Nainstalovat",
            Width = 110, Height = 30, IsDefault = true, Margin = new Thickness(10, 0, 0, 0),
        };
        install.Click += (_, _) => DoInstall(install);
        DockPanel.SetDock(install, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        buttons.Children.Add(install);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
    }

    public static ImageSource? AppIcon
    {
        get
        {
            try { return BitmapFrame.Create(new Uri("pack://application:,,,/app.ico")); }
            catch { return null; }
        }
    }

    private void DoInstall(Button btn)
    {
        btn.IsEnabled = false;
        Cursor = System.Windows.Input.Cursors.Wait;
        try
        {
            Installer.Install(_desktop.IsChecked == true, _autostart.IsChecked == true);
            if (_launch.IsChecked == true)
                Process.Start(new ProcessStartInfo(Installer.InstalledExe) { UseShellExecute = true, WorkingDirectory = Installer.InstallDir });
            else
                MessageBox.Show(this, "Instalace dokončena. Widget najdete v nabídce Start jako „Gluko Widget“.",
                    Title, MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Cursor = null;
            btn.IsEnabled = true;
            MessageBox.Show(this, "Instalace se nezdařila:\n" + ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
