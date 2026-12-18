using System.Net.Http;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace GlukoWidget;

/// <summary>Okno nastavení (sestavené v kódu).</summary>
public class SettingsWindow : Window
{
    public AppSettings Result { get; }
    public string Password => _pwd.Password;

    private readonly TextBox _email = new();
    private readonly PasswordBox _pwd = new();
    private readonly StackPanel _peoplePanel = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly List<(PersonSetting P, CheckBox Show, TextBox Name)> _peopleRows = new();
    private readonly TextBlock _testResult = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _testBtn = new() { Content = "Ověřit přihlášení a načíst sledované osoby", Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ComboBox _unit = new();
    private readonly ComboBox _interval = new();
    private readonly ComboBox _graphHours = new();
    private readonly Slider _opacity = new() { Minimum = 0.2, Maximum = 1, Width = 220, IsSnapToTickEnabled = true, TickFrequency = 0.05 };
    private readonly TextBlock _opacityLabel = new() { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _pulse = new() { Content = "Blikat při velmi nízké / velmi vysoké hodnotě" };
    private readonly CheckBox _graph = new() { Content = "Zobrazit graf historie" };
    private readonly CheckBox _topmost = new() { Content = "Vždy navrchu" };
    private readonly CheckBox _startup = new() { Content = "Spouštět s Windows" };
    private readonly CheckBox _showWidget = new() { Content = "Plovoucí widget na ploše" };
    private readonly CheckBox _showPanel = new() { Content = "Hodnota na hlavním panelu (vlevo, v místě počasí)" };
    private readonly CheckBox _showTray = new() { Content = "Ikony s číslem v oznamovací oblasti (u hodin)" };

    private readonly Dictionary<string, TextBox> _thr = new();
    private readonly Dictionary<string, TextBox> _colors = new();
    private bool _mmol;

    private static readonly string[] Presets =
    {
        "#FF3B30", "#FF453A", "#FF2D55", "#FF6482", "#FF9F0A", "#FF9500", "#FFCC00", "#FFD60A",
        "#30D158", "#34C759", "#00C7BE", "#64D2FF", "#0A84FF", "#5E5CE6", "#BF5AF2", "#FFFFFF",
        "#C7C7CC", "#8E8E93", "#48484A", "#1C1C1E", "#2E2F45", "#3A3B52", "#1E3A5F", "#000000",
    };

    public SettingsWindow(AppSettings s, string password)
    {
        Result = s;
        _mmol = s.UseMmol;
        Title = "Gluko Widget – Nastavení";
        Width = 520;
        Height = 760;
        MinWidth = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        ShowInTaskbar = true;
        Topmost = true;
        Icon = InstallWindow.AppIcon;

        var root = new StackPanel { Margin = new Thickness(20, 10, 20, 10) };

        // ---------- účet
        root.Children.Add(Header("Účet LibreLinkUp"));
        root.Children.Add(Hint("Použijte přihlášení do aplikace LibreLinkUp (sledovací aplikace), ne do LibreView/FreeStyle Libre. " +
                               "Ve FreeStyle Libre aplikaci musí být sdílení s tímto účtem LibreLinkUp zapnuté."));
        root.Children.Add(Label("E-mail"));
        _email.Text = s.Email;
        root.Children.Add(_email);
        root.Children.Add(Label("Heslo"));
        _pwd.Password = password;
        root.Children.Add(_pwd);
        root.Children.Add(Hint("Heslo se ukládá šifrovaně do Správce pověření Windows."));

        _testBtn.Margin = new Thickness(0, 10, 0, 0);
        _testBtn.Click += async (_, _) => await TestLoginAsync();
        root.Children.Add(_testBtn);
        root.Children.Add(_testResult);

        root.Children.Add(Label("Sledované osoby (děti)"));
        root.Children.Add(Hint("Zaškrtněte, koho chcete vidět. Při více osobách má každá ve widgetu vlastní řádek, " +
                               "na hlavním panelu se zobrazí vedle sebe a u hodin má každá svou ikonu."));
        root.Children.Add(_peoplePanel);
        BuildPeopleList();

        // ---------- zobrazení
        root.Children.Add(Header("Zobrazení"));
        root.Children.Add(Label("Jednotky"));
        _unit.Items.Add("mmol/L");
        _unit.Items.Add("mg/dL");
        _unit.SelectedIndex = s.UseMmol ? 0 : 1;
        _unit.SelectionChanged += (_, _) => SwitchUnits(_unit.SelectedIndex == 0);
        root.Children.Add(_unit);

        root.Children.Add(Label("Interval obnovení"));
        foreach (var m in new[] { 1, 2, 3, 5, 10, 15 }) _interval.Items.Add(new ComboBoxItem { Content = $"{m} min", Tag = m });
        SelectByTag(_interval, s.RefreshMinutes, 0);
        root.Children.Add(_interval);
        root.Children.Add(Hint("Senzor Libre 2 Plus posílá přes telefon novou hodnotu zhruba každou minutu."));

        root.Children.Add(Label("Délka grafu"));
        foreach (var hh in new[] { 3, 6, 12 }) _graphHours.Items.Add(new ComboBoxItem { Content = $"{hh} h", Tag = hh });
        SelectByTag(_graphHours, s.GraphHours, 1);
        root.Children.Add(_graphHours);

        root.Children.Add(Label("Průhlednost pozadí"));
        var op = new StackPanel { Orientation = Orientation.Horizontal };
        _opacity.Value = s.BackgroundOpacity;
        _opacity.ValueChanged += (_, _) => _opacityLabel.Text = $"{_opacity.Value * 100:0} %";
        _opacityLabel.Text = $"{s.BackgroundOpacity * 100:0} %";
        op.Children.Add(_opacity);
        op.Children.Add(_opacityLabel);
        root.Children.Add(op);

        root.Children.Add(Label("Kde zobrazovat glukózu"));
        _showWidget.IsChecked = s.ShowWidget;
        _showPanel.IsChecked = s.ShowTaskbarPanel;
        _showTray.IsChecked = s.ShowTrayIcon;
        foreach (var cb in new[] { _showWidget, _showPanel, _showTray }) { cb.Margin = new Thickness(0, 4, 0, 0); root.Children.Add(cb); }
        root.Children.Add(Hint("Panel na hlavním panelu lze myší posunout doleva/doprava. Pokud překrývá počasí, vypněte ho " +
                               "v Nastavení Windows → Přizpůsobení → Hlavní panel → Widgety. Kliknutí na panel nebo ikonu skryje/zobrazí plovoucí widget."));

        _graph.IsChecked = s.ShowGraph;
        _topmost.IsChecked = s.Topmost;
        _startup.IsChecked = s.StartWithWindows;
        _pulse.IsChecked = s.PulseUrgent;
        foreach (var cb in new[] { _graph, _topmost, _startup }) { cb.Margin = new Thickness(0, 8, 0, 0); root.Children.Add(cb); }

        // ---------- prahy a barvy
        root.Children.Add(Header("Prahy glukózy a barvy textu"));
        root.Children.Add(Hint("Barva hodnoty se mění podle toho, do kterého pásma aktuální glukóza spadá. Klikněte na barevný čtverec pro výběr barvy, nebo zadejte kód barvy (#RRGGBB)."));
        root.Children.Add(BuildThresholdTable(s));
        _pulse.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(_pulse);

        // ---------- tlačítka
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(20, 10, 20, 14) };
        var cancel = new Button { Content = "Zrušit", Width = 100, Height = 30, IsCancel = true, Margin = new Thickness(0, 0, 10, 0) };
        var save = new Button { Content = "Uložit", Width = 100, Height = 30, IsDefault = true };
        save.Click += (_, _) => OnSave();
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var dock = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        dock.Children.Add(buttons);
        dock.Children.Add(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dock;
    }

    // ------------------------------------------------------------------ prahy

    private UIElement BuildThresholdTable(AppSettings s)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x2A)),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 6, 0, 0),
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        border.Child = g;

        AddRow(g, "", "Hodnota", "", "Barva", header: true);
        AddThresholdRow(g, "Velmi nízká (pod)", "UrgentLow", s.UrgentLow, "ColorUrgentLow", s.ColorUrgentLow);
        AddThresholdRow(g, "Nízká (pod)", "Low", s.Low, "ColorLow", s.ColorLow);
        AddThresholdRow(g, "V cílovém rozmezí", null, 0, "ColorInRange", s.ColorInRange);
        AddThresholdRow(g, "Vysoká (nad)", "High", s.High, "ColorHigh", s.ColorHigh);
        AddThresholdRow(g, "Velmi vysoká (nad)", "UrgentHigh", s.UrgentHigh, "ColorUrgentHigh", s.ColorUrgentHigh);
        AddThresholdRow(g, "Stará data / bez spojení", null, 0, "ColorStale", s.ColorStale);
        AddThresholdRow(g, "Pozadí widgetu", null, 0, "ColorBackground", s.ColorBackground);
        return border;
    }

    private static void AddRow(Grid g, string a, string b, string c, string d, bool header)
    {
        int row = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string[] texts = { a, b, c, d };
        for (int i = 0; i < 4; i++)
        {
            var t = new TextBlock { Text = texts[i], Foreground = Brushes.Silver, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) };
            Grid.SetRow(t, row);
            Grid.SetColumn(t, i);
            g.Children.Add(t);
        }
    }

    private void AddThresholdRow(Grid g, string label, string? key, double mg, string colorKey, string hex)
    {
        int row = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var swatch = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(4),
            BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            Background = new SolidColorBrush(AppSettings.ParseColor(hex, Colors.White)),
            HorizontalAlignment = HorizontalAlignment.Center,
            ToolTip = "Vybrat barvu",
        };
        var hexBox = new TextBox { Text = hex, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 0, 3) };
        _colors[colorKey] = hexBox;

        var lbl = new TextBlock
        {
            Text = label, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold,
            Foreground = swatch.Background,
        };

        hexBox.TextChanged += (_, _) =>
        {
            if (TryColor(hexBox.Text, out var c))
            {
                var b = new SolidColorBrush(c);
                swatch.Background = b;
                lbl.Foreground = colorKey == "ColorBackground" ? Brushes.White : b;
            }
        };
        if (colorKey == "ColorBackground") lbl.Foreground = Brushes.White;

        swatch.MouseLeftButtonUp += (_, _) => ShowPalette(swatch, hexBox);

        Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0); g.Children.Add(lbl);
        if (key != null)
        {
            var val = new TextBox { Text = Fmt(mg), Margin = new Thickness(0, 3, 8, 3), VerticalContentAlignment = VerticalAlignment.Center };
            _thr[key] = val;
            Grid.SetRow(val, row); Grid.SetColumn(val, 1); g.Children.Add(val);
        }
        Grid.SetRow(swatch, row); Grid.SetColumn(swatch, 2); g.Children.Add(swatch);
        Grid.SetRow(hexBox, row); Grid.SetColumn(hexBox, 3); g.Children.Add(hexBox);
    }

    private static void ShowPalette(FrameworkElement target, TextBox hexBox)
    {
        var wrap = new WrapPanel { Width = 8 * 30, Margin = new Thickness(6) };
        var popup = new Popup
        {
            PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
            Child = new Border
            {
                Background = Brushes.White, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Child = wrap,
            },
        };
        foreach (var p in Presets)
        {
            var b = new Border
            {
                Width = 24, Height = 24, Margin = new Thickness(3), CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(AppSettings.ParseColor(p, Colors.White)),
                BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand, ToolTip = p,
            };
            b.MouseLeftButtonUp += (_, _) => { hexBox.Text = p; popup.IsOpen = false; };
            wrap.Children.Add(b);
        }
        popup.IsOpen = true;
    }

    private string Fmt(double mg) => _mmol
        ? (mg / AppSettings.MgPerMmol).ToString("0.0", CultureInfo.CurrentCulture)
        : Math.Round(mg).ToString("0", CultureInfo.CurrentCulture);

    private static bool TryNumber(string text, out double v) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    private bool TryMg(string text, out double mg)
    {
        mg = 0;
        if (!TryNumber(text, out var v) || v <= 0) return false;
        mg = _mmol ? v * AppSettings.MgPerMmol : v;
        return true;
    }

    private void SwitchUnits(bool toMmol)
    {
        if (toMmol == _mmol) return;
        var values = _thr.ToDictionary(kv => kv.Key, kv => TryMg(kv.Value.Text, out var mg) ? mg : (double?)null);
        _mmol = toMmol;
        foreach (var (k, mg) in values)
            if (mg != null) _thr[k].Text = Fmt(mg.Value);
    }

    private static bool TryColor(string text, out Color c)
    {
        c = default;
        var t = text.Trim();
        if (!t.StartsWith('#') || (t.Length != 7 && t.Length != 9)) return false;
        try { c = (Color)ColorConverter.ConvertFromString(t); return true; }
        catch { return false; }
    }

    // ------------------------------------------------------------------ osoby

    private void BuildPeopleList()
    {
        _peoplePanel.Children.Clear();
        _peopleRows.Clear();
        if (Result.People.Count == 0)
        {
            _peoplePanel.Children.Add(Hint("Seznam se načte po kliknutí na „Ověřit přihlášení a načíst sledované osoby“. " +
                                           "Do té doby se zobrazují všechny sledované osoby."));
            return;
        }

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        void Add(UIElement el, int row, int col)
        {
            Grid.SetRow(el, row);
            Grid.SetColumn(el, col);
            g.Children.Add(el);
        }
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Add(new TextBlock { Text = "Zobrazit", Foreground = Brushes.DimGray, FontSize = 12 }, 0, 0);
        Add(new TextBlock { Text = "Jméno v LibreLinkUp", Foreground = Brushes.DimGray, FontSize = 12 }, 0, 1);
        Add(new TextBlock { Text = "Vlastní jméno (nepovinné)", Foreground = Brushes.DimGray, FontSize = 12 }, 0, 2);

        int r = 1;
        foreach (var p in Result.People)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var cb = new CheckBox { IsChecked = p.Show, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            var name = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(p.FullName) ? p.FirstName : p.FullName,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var custom = new TextBox { Text = p.CustomName, Margin = new Thickness(0, 3, 0, 3), VerticalContentAlignment = VerticalAlignment.Center };
            Add(cb, r, 0);
            Add(name, r, 1);
            Add(custom, r, 2);
            _peopleRows.Add((p, cb, custom));
            r++;
        }
        _peoplePanel.Children.Add(g);
    }

    private void ReadPeopleBack()
    {
        foreach (var (p, show, name) in _peopleRows)
        {
            p.Show = show.IsChecked == true;
            p.CustomName = name.Text.Trim();
        }
    }

    // ------------------------------------------------------------------ test přihlášení

    private async Task TestLoginAsync()
    {
        if (string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrEmpty(_pwd.Password))
        {
            ShowTest("Vyplňte e-mail a heslo.", false);
            return;
        }
        _testBtn.IsEnabled = false;
        ShowTest("Přihlašuji…", null);
        try
        {
            var client = new LibreLinkClient(_email.Text, _pwd.Password, Result.ApiVersion);
            var patients = await client.GetPatientsAsync();

            // seznam osob podle tohoto účtu (osoby z jiného účtu zmizí, nové se přidají)
            ReadPeopleBack();
            Result.People.RemoveAll(p => patients.All(x => x.Id != p.Id));
            Result.MergePeople(patients);
            BuildPeopleList();

            if (patients.Count == 0)
                ShowTest("Přihlášení OK, ale účet zatím nikoho nesleduje. V aplikaci LibreLinkUp přijměte pozvánku ke sdílení.", false);
            else
            {
                string Val(GlucoseReading? c) => c == null ? "bez hodnoty"
                    : _mmol ? (c.MgDl / AppSettings.MgPerMmol).ToString("0.0") + " mmol/L" : Math.Round(c.MgDl) + " mg/dL";
                string vals = string.Join(", ", patients.Select(p => $"{p.FirstName} {Val(p.Current)}"));
                ShowTest($"Přihlášení OK. Nalezeno osob: {patients.Count} ({vals}).", true);
            }
        }
        catch (LibreLinkException ex) { ShowTest(ex.Message, false); }
        catch (HttpRequestException) { ShowTest("Nelze se připojit k serveru. Zkontrolujte internet.", false); }
        catch (TaskCanceledException) { ShowTest("Server neodpověděl včas.", false); }
        catch (Exception ex) { ShowTest("Chyba: " + ex.Message, false); }
        finally { _testBtn.IsEnabled = true; }
    }

    private void ShowTest(string text, bool? ok)
    {
        _testResult.Text = text;
        _testResult.Foreground = ok switch { true => Brushes.ForestGreen, false => Brushes.Firebrick, _ => Brushes.Gray };
    }

    // ------------------------------------------------------------------ uložení

    private void OnSave()
    {
        if (string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrEmpty(_pwd.Password))
        {
            MessageBox.Show(this, "Vyplňte e-mail a heslo k LibreLinkUp.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var mg = new Dictionary<string, double>();
        foreach (var (k, box) in _thr)
        {
            if (!TryMg(box.Text, out var v))
            {
                MessageBox.Show(this, $"Neplatná hodnota prahu: „{box.Text}“.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                box.Focus();
                return;
            }
            mg[k] = v;
        }
        if (!(mg["UrgentLow"] < mg["Low"] && mg["Low"] < mg["High"] && mg["High"] < mg["UrgentHigh"]))
        {
            MessageBox.Show(this, "Prahy musí jít vzestupně: velmi nízká < nízká < vysoká < velmi vysoká.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        foreach (var (k, box) in _colors)
        {
            if (!TryColor(box.Text, out _))
            {
                MessageBox.Show(this, $"Neplatná barva: „{box.Text}“. Použijte tvar #RRGGBB.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                box.Focus();
                return;
            }
        }

        ReadPeopleBack();
        if (Result.People.Count > 0 && !Result.People.Any(p => p.Show))
        {
            MessageBox.Show(this, "Vyberte aspoň jednu sledovanou osobu.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var s = Result;
        s.Email = _email.Text.Trim();
        s.UseMmol = _unit.SelectedIndex == 0;
        s.RefreshMinutes = (int)((_interval.SelectedItem as ComboBoxItem)?.Tag ?? 1);
        s.GraphHours = (int)((_graphHours.SelectedItem as ComboBoxItem)?.Tag ?? 6);
        s.BackgroundOpacity = Math.Round(_opacity.Value, 2);
        s.ShowGraph = _graph.IsChecked == true;
        s.ShowWidget = _showWidget.IsChecked == true;
        s.ShowTaskbarPanel = _showPanel.IsChecked == true;
        s.ShowTrayIcon = _showTray.IsChecked == true;
        s.EnsureSomethingVisible();
        s.Topmost = _topmost.IsChecked == true;
        s.StartWithWindows = _startup.IsChecked == true;
        s.PulseUrgent = _pulse.IsChecked == true;
        s.UrgentLow = mg["UrgentLow"];
        s.Low = mg["Low"];
        s.High = mg["High"];
        s.UrgentHigh = mg["UrgentHigh"];
        s.ColorUrgentLow = _colors["ColorUrgentLow"].Text.Trim();
        s.ColorLow = _colors["ColorLow"].Text.Trim();
        s.ColorInRange = _colors["ColorInRange"].Text.Trim();
        s.ColorHigh = _colors["ColorHigh"].Text.Trim();
        s.ColorUrgentHigh = _colors["ColorUrgentHigh"].Text.Trim();
        s.ColorStale = _colors["ColorStale"].Text.Trim();
        s.ColorBackground = _colors["ColorBackground"].Text.Trim();

        DialogResult = true;
    }

    // ------------------------------------------------------------------ pomocné

    private static void SelectByTag(ComboBox cb, int value, int fallback)
    {
        for (int i = 0; i < cb.Items.Count; i++)
            if (cb.Items[i] is ComboBoxItem it && it.Tag is int t && t == value) { cb.SelectedIndex = i; return; }
        cb.SelectedIndex = fallback;
    }

    private static TextBlock Header(string text) => new()
    {
        Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold,
        Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x5F, 0xBF)), Margin = new Thickness(0, 16, 0, 4),
    };

    private static TextBlock Label(string text) => new() { Text = text, Margin = new Thickness(0, 10, 0, 3) };

    private static TextBlock Hint(string text) => new()
    {
        Text = text, FontSize = 11.5, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0),
    };
}
