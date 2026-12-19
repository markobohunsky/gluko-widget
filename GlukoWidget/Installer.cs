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

    public static void Install(bool desktopShortcut, bool autostart, string language)
    {
        string self = Environment.ProcessPath ?? throw new InvalidOperationException("Nelze zjistit cestu programu.");
        StopRunningInstances();
        TaskbarPanel.ResetTaskbarBand();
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
        s.Language = language;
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
        L.Set(AppSettings.Load().Language);
        if (MessageBox.Show(L.T("UninstallAsk"), AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        bool deleteData = MessageBox.Show(L.T("UninstallDeleteData"), AppName, MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

        StopRunningInstances();
        TaskbarPanel.ResetTaskbarBand();
        TryDelete(StartMenuLink);
        TryDelete(DesktopLink);
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (run?.GetValue("GlukoWidget") != null) run.DeleteValue("GlukoWidget", false);
        }
        catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

        if (deleteData)
        {
            try { CredentialStore.Delete(); } catch { }
            try { Directory.Delete(AppSettings.Dir, true); } catch { }
        }

        MessageBox.Show(L.T("Uninstalled"), AppName, MessageBoxButton.OK, MessageBoxImage.Information);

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
            link.Description = L.T("ShortcutDesc");
            link.Save();
        }
        catch { /* zástupce není kritický */ }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}

/// <summary>Okno instalátoru (s výběrem jazyka nahoře).</summary>
public class InstallWindow : Window
{
    private bool _desktop = true, _autostart = true, _launch = true;

    /// <summary>true = uživatel chce widget spustit jen přenosně (bez instalace).</summary>
    public bool RunPortable { get; private set; }

    public InstallWindow()
    {
        Width = 500;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        Icon = AppIcon;

        // při instalaci je výchozí čeština, při aktualizaci jazyk z dosavadního nastavení
        L.Set(Installer.IsInstalled ? AppSettings.Load().Language : L.Default);
        BuildUi();
    }

    private void BuildUi()
    {
        Title = L.T("InstTitle");
        var root = new StackPanel { Margin = new Thickness(24, 16, 24, 18) };

        // ---------- jazyk
        var langRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var langLabel = new TextBlock { Text = L.LanguageLabel, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        var lang = new ComboBox { MinWidth = 170, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var l in L.Languages)
            lang.Items.Add(new ComboBoxItem { Content = l.Native, Tag = l.Code });
        lang.SelectedIndex = Array.FindIndex(L.Languages, l => l.Code == L.Current);
        lang.SelectionChanged += (_, _) =>
        {
            if ((lang.SelectedItem as ComboBoxItem)?.Tag is string code && code != L.Current)
            {
                L.Set(code);
                BuildUi();
            }
        };
        DockPanel.SetDock(langLabel, Dock.Left);
        langRow.Children.Add(langLabel);
        langRow.Children.Add(lang);
        root.Children.Add(langRow);

        // ---------- hlavička
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        if (AppIcon is { } ic)
            head.Children.Add(new Image { Source = ic, Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 0) });
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Gluko Widget", FontSize = 22, FontWeight = FontWeights.SemiBold });
        titles.Children.Add(new TextBlock { Text = L.F("Version", Installer.Version), Foreground = Brushes.Gray });
        head.Children.Add(titles);
        root.Children.Add(head);

        root.Children.Add(new TextBlock { Text = L.T("InstIntro"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 8) });
        root.Children.Add(new TextBlock
        {
            Text = L.F("InstFolder", Installer.InstallDir),
            FontSize = 11.5, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        });
        if (Installer.IsInstalled)
            root.Children.Add(new TextBlock
            {
                Text = L.T("InstAlready"), Foreground = Brushes.DarkGoldenrod, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
            });

        CheckBox Option(string key, bool value, Action<bool> set)
        {
            var cb = new CheckBox { Content = L.T(key), IsChecked = value, Margin = new Thickness(0, 6, 0, 0) };
            cb.Click += (_, _) => set(cb.IsChecked == true);
            root.Children.Add(cb);
            return cb;
        }
        Option("InstDesktop", _desktop, v => _desktop = v);
        Option("InstAutostart", _autostart, v => _autostart = v);
        Option("InstLaunch", _launch, v => _launch = v);

        root.Children.Add(new TextBlock
        {
            Text = L.T("Disclaimer"), FontSize = 11.5, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0),
        });

        var buttons = new DockPanel { Margin = new Thickness(0, 18, 0, 0), LastChildFill = false };
        var portable = new Button { Content = L.T("RunPortable"), Padding = new Thickness(10, 4, 10, 4) };
        portable.Click += (_, _) => { SaveLanguageOnly(); RunPortable = true; DialogResult = false; };
        DockPanel.SetDock(portable, Dock.Left);
        buttons.Children.Add(portable);

        var cancel = new Button { Content = L.T("Cancel"), MinWidth = 90, Height = 30, Padding = new Thickness(8, 0, 8, 0), IsCancel = true };
        var install = new Button
        {
            Content = L.T(Installer.IsInstalled ? "Update" : "Install"),
            MinWidth = 110, Height = 30, Padding = new Thickness(8, 0, 8, 0), IsDefault = true, Margin = new Thickness(10, 0, 0, 0),
        };
        install.Click += (_, _) => DoInstall(install);
        DockPanel.SetDock(install, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        buttons.Children.Add(install);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
    }

    private static void SaveLanguageOnly()
    {
        var s = AppSettings.Load();
        s.Language = L.Current;
        s.Save();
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
            Installer.Install(_desktop, _autostart, L.Current);
            if (_launch)
                Process.Start(new ProcessStartInfo(Installer.InstalledExe) { UseShellExecute = true, WorkingDirectory = Installer.InstallDir });
            else
                MessageBox.Show(this, L.T("InstDone"), Title, MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Cursor = null;
            btn.IsEnabled = true;
            MessageBox.Show(this, L.F("InstFailed", ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
