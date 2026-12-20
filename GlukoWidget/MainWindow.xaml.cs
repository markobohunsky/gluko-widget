using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GlukoWidget;

public partial class MainWindow : Window
{
    private AppSettings S;
    private readonly bool _demo;
    private readonly string? _snapshotPath;
    private readonly double? _demoMg;
    private readonly int _demoPeople;

    private LibreLinkClient? _client;
    private string? _clientKey;
    private bool _busy;
    private bool _pending, _pendingManual;          // obnovení vyžádané během běžícího obnovování
    private int _generation;                         // zvyšuje se při změně nastavení – starší výsledky se zahodí
    private CancellationTokenSource? _cts;
    private bool _authFailed;
    private string? _error;
    private DateTime _holdUntilUtc;                  // zámek účtu: do té doby na server vůbec nesahat
    private DateTime _autoNotBeforeUtc;              // přechodná chyba: automatické obnovení až po této době
    private int _lockouts, _failures;
    private SettingsWindow? _settingsDlg;
    private readonly AlertManager _alerts = new();

    /// <summary>Jedna zobrazovaná osoba a její data.</summary>
    private sealed class Person
    {
        public string Id = "";
        public string Name = "";
        public GlucoseReading? Current;
        public List<GlucosePoint> History = new();
        public DateTime GraphFetchedUtc = DateTime.MinValue;
    }

    /// <summary>Prvky jednoho řádku ve widgetu při více osobách.</summary>
    private sealed class RowUi
    {
        public string Id = "";
        public TextBlock Name = null!, Value = null!, Arrow = null!, Age = null!;
        public Canvas Graph = null!;
    }

    private readonly Dictionary<string, Person> _cache = new();
    private List<Person> _people = new();          // zobrazované osoby v pořadí
    private List<DisplayState> _states = new();
    private readonly List<RowUi> _rows = new();
    private string _rowsSignature = "";
    private readonly HashSet<UIElement> _pulsing = new();
    private int _lastCount = -1;

    private static readonly TimeSpan GraphRefresh = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan GraphGap = TimeSpan.FromMinutes(30);
    /// <summary>Ukázkový režim s upozorněními a mezerou v grafu (pro vyzkoušení).</summary>
    private static readonly bool DemoAlerts = Environment.GetCommandLineArgs().Contains("--demo-alerts");

    private readonly DispatcherTimer _refreshTimer = new();
    private readonly DispatcherTimer _tickTimer = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private TaskbarPanel? _panel;
    private readonly Dictionary<string, TrayIcon> _trays = new();

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "GlukoWidget";

    public MainWindow(bool demo, string? snapshotPath, double? demoMg, int demoPeople = 1)
    {
        InitializeComponent();
        _demo = demo;
        _snapshotPath = snapshotPath;
        _demoMg = demoMg;
        _demoPeople = Math.Clamp(demoPeople, 1, 6);
        S = demo ? new AppSettings() : AppSettings.Load();

        ContextMenu = new ContextMenu();
        ContextMenuOpening += (_, _) => MenuSpec.Fill(ContextMenu, CreateMenu());
        ApplySettings();
        RestorePlacement();

        MouseLeftButtonDown += (_, e) =>
        {
            if (S.Locked || e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
            SavePlacement();
        };
        MouseDoubleClick += async (_, _) => await RefreshAsync(manual: true);
        SizeChanged += (_, _) => { if (IsLoaded) { _saveTimer.Stop(); _saveTimer.Start(); } };
        GraphCanvas.SizeChanged += (_, _) => DrawSingleGraph();
        RowsHost.SizeChanged += (_, _) => { ApplyRowFonts(); DrawRowGraphs(); };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SavePlacement(); };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync(manual: false);
        _tickTimer.Tick += (_, _) => UpdateView();
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Closing += (_, _) =>
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _cts?.Cancel();
            _alerts.Dispose();
            SavePlacement();
            foreach (var t in _trays.Values) t.Dispose();
            _trays.Clear();
            _panel?.Close();
            _panel = null;
        };
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _tickTimer.Start();
        if (_demo)
        {
            LoadDemoData();
            ApplyCompanions();
            UpdateView();
            if (_snapshotPath != null)
                await Dispatcher.InvokeAsync(SaveSnapshot, DispatcherPriority.ContextIdle);
            return;
        }

        ApplyCompanions();
        if (string.IsNullOrWhiteSpace(S.Email) || CredentialStore.LoadPassword() == null)
        {
            _error = L.T("ErrSetAccount");
            UpdateView();
            OpenSettings();
            return;
        }
        await RefreshAsync(manual: true);
    }

    // ------------------------------------------------------------------ data

    private async Task RefreshAsync(bool manual)
    {
        if (_demo) return;
        if (_busy)
        {
            // nezahazovat – po doběhnutí se obnoví znovu
            _pending = true;
            _pendingManual |= manual;
            return;
        }
        if (_authFailed && !manual) return; // po chybném hesle neopakovat automaticky (ochrana účtu před zablokováním)
        if (DateTime.UtcNow < _holdUntilUtc) { UpdateView(); return; } // zamčený účet: nesahat na server ani ručně
        if (!manual && DateTime.UtcNow < _autoNotBeforeUtc) return;

        _busy = true;
        int gen = _generation;
        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;
        try
        {
            string? pwd = CredentialStore.LoadPassword();
            if (string.IsNullOrWhiteSpace(S.Email) || string.IsNullOrEmpty(pwd))
            {
                _error = L.T("ErrSetAccount");
                return;
            }

            // klíč jen jako otisk – heslo v textové podobě v poli nedržet
            string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(S.Email + "\n" + pwd + "\n" + S.ApiVersion)));
            var client = _client;
            if (client == null || _clientKey != key)
            {
                client = _client = new LibreLinkClient(S.Email, pwd, S.ApiVersion);
                _clientKey = key;
            }

            // jeden dotaz vrátí aktuální hodnoty všech sledovaných osob
            var patients = await client.GetPatientsAsync(ct);
            if (gen != _generation) return;
            if (patients.Count == 0)
                throw new LibreLinkException(L.T("ErrNobodyFollowed"));
            if (S.MergePeople(patients)) S.Save();

            var list = new List<Person>();
            foreach (var ps in S.People.Where(p => p.Show))
            {
                var pat = patients.Find(p => p.Id == ps.Id);
                if (pat == null) continue;
                if (!_cache.TryGetValue(ps.Id, out var per)) _cache[ps.Id] = per = new Person { Id = ps.Id };
                per.Name = ps.Label;
                if (pat.Current != null && (per.Current == null || pat.Current.TimeUtc >= per.Current.TimeUtc))
                    per.Current = pat.Current;
                list.Add(per);
            }
            _people = list;

            // historie pro graf – stačí jednou za pár minut (body jsou po 15 min)
            if (S.ShowGraph)
            {
                foreach (var per in list)
                {
                    if (!manual && DateTime.UtcNow - per.GraphFetchedUtc < GraphRefresh) continue;
                    try
                    {
                        var (cur, hist, _) = await client.GetGraphAsync(per.Id, ct);
                        if (gen != _generation) return;
                        per.History = hist;
                        if (cur != null && (per.Current == null || cur.TimeUtc >= per.Current.TimeUtc)) per.Current = cur;
                        per.GraphFetchedUtc = DateTime.UtcNow;
                    }
                    catch (LibreLinkException ex) when (ex.Kind == LibreErrorKind.Transient) { /* graf není kritický */ }
                }
            }

            _error = list.Count == 0
                ? L.T("ErrNoneSelected")
                : list.All(p => p.Current == null) ? L.T("ErrNoReadings") : null;
            _authFailed = false;
            _lockouts = _failures = 0;
            _holdUntilUtc = _autoNotBeforeUtc = default;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { /* zrušeno změnou nastavení */ }
        catch (Exception ex) when (gen != _generation) { Log.Warn("Obnovení po změně nastavení: " + ex.GetType().Name); }
        catch (LibreLinkException ex) when (ex.Kind == LibreErrorKind.Auth)
        {
            Log.Warn("Přihlášení odmítnuto (trvalá chyba)");
            _error = ex.Message;
            _authFailed = true;
            _client = null;
        }
        catch (LibreLinkException ex) when (ex.Kind == LibreErrorKind.Locked)
        {
            // server sdělil dobu zámku, jinak 5, 10, 20, 30 minut
            _lockouts++;
            var wait = ex.RetryAfter ?? TimeSpan.FromMinutes(new[] { 5, 10, 20, 30 }[Math.Min(_lockouts, 4) - 1]);
            if (wait < TimeSpan.FromMinutes(1)) wait = TimeSpan.FromMinutes(1);
            _holdUntilUtc = DateTime.UtcNow + wait;
            Log.Warn($"Server omezil přístup, čekám {wait.TotalMinutes:0} min");
            _error = ex.Message + " " + L.F("ErrRetryAt", _holdUntilUtc.ToLocalTime().ToString("HH:mm"));
        }
        catch (Exception ex)
        {
            _error = ex switch
            {
                LibreLinkException le => le.Message,
                TaskCanceledException => L.T("ErrTimeout"),
                HttpRequestException => L.T("ErrNoConnection"),
                _ => L.F("ErrGeneric", ex.Message),
            };
            if (ex is not (LibreLinkException or TaskCanceledException or HttpRequestException)) Log.Error("Obnovení", ex);
            else Log.Warn("Obnovení selhalo: " + ex.GetType().Name);
            // přechodná chyba: opakovat automaticky, ale s rostoucím odstupem (nejvýš 15 min)
            _failures++;
            double minutes = Math.Min(15, Math.Max(1, S.RefreshMinutes) * Math.Pow(2, Math.Min(_failures - 1, 4)));
            _autoNotBeforeUtc = DateTime.UtcNow.AddMinutes(minutes) - TimeSpan.FromSeconds(5);
            if (_failures > 1) _error += " " + L.F("ErrRetryAt", DateTime.Now.AddMinutes(minutes).ToString("HH:mm"));
        }
        finally
        {
            _busy = false;
            if (_cts == cts) _cts = null;
            cts.Dispose();
            UpdateView();
            if (_pending)
            {
                bool m = _pendingManual;
                _pending = _pendingManual = false;
                _ = RefreshAsync(m);
            }
        }
    }

    /// <summary>Po probuzení z režimu spánku obnovit hned (s malou rezervou na připojení k síti).</summary>
    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume || _demo) return;
        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
            _autoNotBeforeUtc = default;
            _failures = 0;
            UpdateView();
            await RefreshAsync(manual: false);
        });
    }

    /// <summary>Druhé spuštění programu: ukázat, že už běží (otevřít Nastavení).</summary>
    public void OnSecondInstance()
    {
        if (_settingsDlg != null) { _settingsDlg.Activate(); return; }
        OpenSettings();
    }

    private void LoadDemoData()
    {
        string[] names = { "Anička", "Tomáš", "Eliška", "Jakub", "Ema", "Matěj" };
        double[] values = { _demoMg ?? 131.5, 203, 61, 96, 285, 48 };
        int[] trends = { 3, 4, 2, 3, 5, 1 };
        var now = DateTime.UtcNow;
        S.People.Clear();
        _people = new List<Person>();
        for (int k = 0; k < _demoPeople; k++)
        {
            var rnd = new Random(7 + k);
            var hist = Enumerable.Range(0, 48).Select(i =>
            {
                var t = now.AddMinutes(-15 * (48 - i));
                double mg = 130 + 70 * Math.Sin(i / 6.0 + k * 1.7) + rnd.Next(-8, 8) - (i is > 18 and < 24 && k == 0 ? 75 : 0);
                return new GlucosePoint(t, mg);
            }).Where((_, i) => !(DemoAlerts && i is > 30 and < 36)).ToList();
            string id = "demo" + k;
            S.People.Add(new PersonSetting { Id = id, FirstName = names[k], FullName = names[k], Show = true });
            _people.Add(new Person
            {
                Id = id,
                Name = _demoPeople == 1 ? "Demo" : names[k],
                Current = new GlucoseReading(now.AddMinutes(-(2 + k)), values[k], trends[k]),
                History = hist,
            });
        }
    }

    // ------------------------------------------------------------------ view

    private DisplayState ComputeState(Person? p)
    {
        var stale = AppSettings.ParseColor(S.ColorStale, Colors.Gray);
        string name = p == null || string.IsNullOrWhiteSpace(p.Name) ? "Gluko Widget" : p.Name;
        if (p?.Current == null)
            return new DisplayState(false, "---", "", stale, false, false, "", S.UnitLabel, name, _error, "", p?.Id ?? "", "");

        var age = DateTime.UtcNow - p.Current.TimeUtc;
        bool isStale = age.TotalMinutes > S.StaleMinutes;
        var range = S.RangeOf(p.Current.MgDl);
        var color = isStale ? stale : AppSettings.ParseColor(S.ColorHexFor(range), Colors.White);
        bool urgent = S.PulseUrgent && !isStale && range is GlucoseRange.UrgentLow or GlucoseRange.UrgentHigh;
        int mins = (int)Math.Max(0, Math.Floor(age.TotalMinutes));
        string ago = mins < 1 ? L.T("AgoNow") : mins < 120 ? L.F("AgoMin", mins) : L.F("AgoHours", mins / 60);
        string agoShort = mins < 1 ? L.T("ShortNow") : mins < 120 ? L.F("ShortMin", mins) : L.F("ShortHours", mins / 60);
        return new DisplayState(true, S.Format(p.Current.MgDl), isStale ? "" : TrendArrow(p.Current.Trend), color,
            isStale, urgent, ago, S.UnitLabel, name, _error, p.Current.TimeUtc.ToLocalTime().ToString("HH:mm"), p.Id, "", agoShort);
    }

    /// <summary>Krátké označení pro hlavní panel: první písmeno, při shodě více písmen.</summary>
    private static List<DisplayState> WithShortLabels(List<DisplayState> states)
    {
        int len = 1;
        while (len < 4 && states.Select(s => Short(s.Name, len)).Distinct(StringComparer.CurrentCultureIgnoreCase).Count() < states.Count)
            len++;
        return states.Select(s => s with { Short = Short(s.Name, len) }).ToList();

        static string Short(string n, int l) => n.Length <= l ? n : n[..l];
    }

    private void UpdateView()
    {
        bool multi = _people.Count > 1;
        _states = WithShortLabels(_people.Count == 0
            ? new List<DisplayState> { ComputeState(null) }
            : _people.Select(ComputeState).ToList());

        if (_people.Count > 0 && _people.Count != _lastCount)
        {
            AdjustSizeForCount(_lastCount, _people.Count);
            _lastCount = _people.Count;
        }

        SinglePanel.Visibility = multi ? Visibility.Collapsed : Visibility.Visible;
        MultiPanel.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;

        if (multi) UpdateMulti();
        else UpdateSingle(_states[0]);

        ToolTip = _error;
        _panel?.Update(_states);
        SyncTrays();
        if (!_demo || DemoAlerts)
            _alerts.Evaluate(S, _people.Select(p => new AlertInput(p.Id, p.Name, p.Current)).ToList());
    }

    private void UpdateSingle(DisplayState st)
    {
        NameText.Text = st.Name;
        ValueText.Text = st.HasValue ? st.Value : "---";
        ValueText.TextDecorations = st.HasValue && st.Stale ? TextDecorations.Strikethrough : null;
        ArrowText.Text = st.Arrow;
        SetBrush(st.Color, ValueText, ArrowText);
        StatusText.Text = st.Error != null ? "⚠ " + st.Error
            : st.HasValue ? $"{st.Unit}  ·  {st.Ago}" : L.T("Loading");
        SetPulse(st.Urgent, ValueText, ArrowText);
        DrawSingleGraph();
    }

    private void UpdateMulti()
    {
        EnsureRows();
        foreach (var row in _rows)
        {
            var st = _states.First(s => s.Id == row.Id);
            row.Name.Text = st.Name;
            row.Value.Text = st.HasValue ? st.Value : "---";
            row.Value.TextDecorations = st.HasValue && st.Stale ? TextDecorations.Strikethrough : null;
            row.Arrow.Text = st.Arrow;
            SetBrush(st.Color, row.Value, row.Arrow);
            row.Age.Text = !st.HasValue ? "" : (st.Stale ? "⚠ " : "") + st.AgoShort;
            SetPulse(st.Urgent, row.Value, row.Arrow);
        }
        var latest = _people.Where(p => p.Current != null).Select(p => p.Current!.TimeUtc).DefaultIfEmpty().Max();
        MultiStatus.Text = _error != null ? "⚠ " + _error
            : latest == default ? L.T("Loading") : $"{S.UnitLabel}  ·  {L.F("UpdatedAt", latest.ToLocalTime().ToString("HH:mm"))}";
        DrawRowGraphs();
    }

    /// <summary>Při přechodu mezi jednou a více osobami upraví výchozí velikost widgetu.</summary>
    private void AdjustSizeForCount(int oldCount, int newCount)
    {
        if (S.Locked) return;
        if (oldCount < 1) oldCount = 1;
        var d = new AppSettings();
        bool isDefaultSingle = Math.Abs(Width - d.Width) < 2 && Math.Abs(Height - d.Height) < 2;
        if (newCount > 1 && (isDefaultSingle || oldCount > 1))
        {
            if (oldCount > 1 && !(Math.Abs(Height - MultiHeight(oldCount)) < 2)) return; // uživatel velikost změnil
            double bottom = Top + Height;
            Width = 300;
            Height = MultiHeight(newCount);
            Top = Math.Max(SystemParameters.VirtualScreenTop, bottom - Height);
        }
        else if (newCount <= 1 && oldCount > 1 && Math.Abs(Height - MultiHeight(oldCount)) < 2)
        {
            double bottom = Top + Height;
            Width = d.Width;
            Height = d.Height;
            Top = bottom - Height;
        }
    }

    private static double MultiHeight(int n) => 34 + 44 * n;

    private void EnsureRows()
    {
        string sig = string.Join("|", _people.Select(p => p.Id)) + (S.ShowGraph ? "#G" : "");
        if (sig == _rowsSignature) return;
        _rowsSignature = sig;

        foreach (var r in _rows) SetPulse(false, r.Value, r.Arrow);
        Grid.SetIsSharedSizeScope(RowsHost, true);
        RowsHost.Children.Clear();
        RowsHost.RowDefinitions.Clear();
        _rows.Clear();

        var secondary = new SolidColorBrush(Color.FromRgb(0xB4, 0xB8, 0xCC));
        var tertiary = new SolidColorBrush(Color.FromRgb(0x8A, 0x8F, 0xA8));
        for (int i = 0; i < _people.Count; i++)
        {
            RowsHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star), MinWidth = 30 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "Value" });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = S.ShowGraph ? new GridLength(2, GridUnitType.Star) : new GridLength(0) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "Age" });

            var row = new RowUi
            {
                Id = _people[i].Id,
                Name = new TextBlock { Foreground = secondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 6, 0) },
                Value = new TextBlock { FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center },
                Arrow = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) },
                Age = new TextBlock { Foreground = tertiary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), MinWidth = 10, TextAlignment = TextAlignment.Right },
                Graph = new Canvas { ClipToBounds = true, Margin = new Thickness(8, 4, 2, 4) },
            };
            var val = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            val.Children.Add(row.Value);
            val.Children.Add(row.Arrow);

            Grid.SetColumn(row.Name, 0); g.Children.Add(row.Name);
            Grid.SetColumn(val, 1); g.Children.Add(val);
            Grid.SetColumn(row.Graph, 2); g.Children.Add(row.Graph);
            Grid.SetColumn(row.Age, 3); g.Children.Add(row.Age);
            row.Graph.SizeChanged += (_, _) => DrawRowGraph(row);

            var border = new Border
            {
                Child = g,
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0, 0, 0, i < _people.Count - 1 ? 1 : 0),
            };
            Grid.SetRow(border, i);
            RowsHost.Children.Add(border);
            _rows.Add(row);
        }
        ApplyRowFonts();
    }

    private void ApplyRowFonts()
    {
        if (_rows.Count == 0 || RowsHost.ActualHeight < 1) return;
        double rowH = RowsHost.ActualHeight / _rows.Count;
        double value = Math.Clamp(Math.Min(rowH * 0.62, RowsHost.ActualWidth * 0.13), 8, 120);
        foreach (var r in _rows)
        {
            r.Value.FontSize = value;
            r.Arrow.FontSize = value * 0.85;
            r.Name.FontSize = Math.Max(7, value * 0.5);
            r.Age.FontSize = Math.Max(7, value * 0.4);
        }
    }

    private void SetBrush(Color c, params TextBlock[] targets)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        foreach (var t in targets) t.Foreground = b;
    }

    private static string TrendArrow(int trend) => trend switch
    {
        1 => "↓",
        2 => "↘",
        3 => "→",
        4 => "↗",
        5 => "↑",
        _ => "",
    };

    private void SetPulse(bool on, params UIElement[] targets)
    {
        foreach (var t in targets)
        {
            if (on == _pulsing.Contains(t)) continue;
            if (on)
            {
                _pulsing.Add(t);
                t.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(0.7))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            }
            else
            {
                _pulsing.Remove(t);
                t.BeginAnimation(OpacityProperty, null);
            }
        }
    }

    // ------------------------------------------------------------------ grafy

    private void DrawSingleGraph()
    {
        var p = _people.Count == 1 ? _people[0] : null;
        DrawGraph(GraphCanvas, p, compact: false);
    }

    private void DrawRowGraphs()
    {
        foreach (var r in _rows) DrawRowGraph(r);
    }

    private void DrawRowGraph(RowUi r) => DrawGraph(r.Graph, _people.Find(p => p.Id == r.Id), compact: true);

    private void DrawGraph(Canvas canvas, Person? person, bool compact)
    {
        canvas.Children.Clear();
        double w = canvas.ActualWidth, h = canvas.ActualHeight;
        if (person == null || !S.ShowGraph || w < 20 || h < 8) return;

        var end = DateTime.UtcNow;
        var start = end.AddHours(-S.GraphHours);
        var pts = person.History.Where(p => p.TimeUtc >= start).ToList();
        if (person.Current != null && pts.All(p => p.TimeUtc != person.Current.TimeUtc))
            pts.Add(new GlucosePoint(person.Current.TimeUtc, person.Current.MgDl));
        pts.Sort((a, b) => a.TimeUtc.CompareTo(b.TimeUtc));
        if (pts.Count == 0) return;

        double yMin = Math.Min(40, pts.Min(p => p.MgDl) - 10);
        double yMax = Math.Max(S.High + 60, pts.Max(p => p.MgDl) + 10);
        double Y(double v) => h - (v - yMin) / (yMax - yMin) * h;
        double X(DateTime t) => (t - start).TotalSeconds / (end - start).TotalSeconds * (w - 8) + 2;

        var inRange = AppSettings.ParseColor(S.ColorInRange, Colors.LimeGreen);
        var band = new Rectangle
        {
            Width = w,
            Height = Math.Max(0, Y(S.Low) - Y(S.High)),
            Fill = new SolidColorBrush(Color.FromArgb(38, inRange.R, inRange.G, inRange.B)),
        };
        Canvas.SetTop(band, Y(S.High));
        canvas.Children.Add(band);

        if (!compact)
        {
            foreach (var lvl in new[] { S.Low, S.High })
            {
                canvas.Children.Add(new Line
                {
                    X1 = 0, X2 = w, Y1 = Y(lvl), Y2 = Y(lvl),
                    Stroke = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                    StrokeThickness = 0.6,
                    StrokeDashArray = new DoubleCollection { 3, 3 },
                });
            }
        }

        // čára se přeruší tam, kde chybí data (zahřívání senzoru, ztráta signálu)
        var lineBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
        Polyline? line = null;
        for (int i = 0; i < pts.Count; i++)
        {
            if (line == null || (pts[i].TimeUtc - pts[i - 1].TimeUtc) > GraphGap)
            {
                line = new Polyline { Stroke = lineBrush, StrokeThickness = 1 };
                canvas.Children.Add(line);
            }
            line.Points.Add(new Point(X(pts[i].TimeUtc), Y(pts[i].MgDl)));
        }

        double r = compact ? Math.Clamp(h / 12, 1.2, 2.6) : Math.Clamp(h / 18, 1.6, 4);
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            double rr = i == pts.Count - 1 ? r * 1.6 : r;
            var c = AppSettings.ParseColor(S.ColorHexFor(S.RangeOf(p.MgDl)), Colors.White);
            var dot = new Ellipse { Width = rr * 2, Height = rr * 2, Fill = new SolidColorBrush(c) };
            Canvas.SetLeft(dot, X(p.TimeUtc) - rr);
            Canvas.SetTop(dot, Y(p.MgDl) - rr);
            canvas.Children.Add(dot);
        }
    }

    // ------------------------------------------------------------------ lišta a ikony

    /// <summary>Zapne/vypne panel na hlavním panelu, ikony u hodin a plovoucí widget podle nastavení.</summary>
    private void ApplyCompanions()
    {
        S.EnsureSomethingVisible();

        if (S.ShowTaskbarPanel)
        {
            _panel ??= new TaskbarPanel
            {
                MenuFactory = CreateMenu,
                Clicked = ToggleWidget,
                OffsetChanged = off => { S.TaskbarOffset = off; if (!_demo) S.Save(); },
                CrowdedChanged = SyncTrays,
            };
            _panel.Offset = S.TaskbarOffset;
            _panel.Locked = S.Locked;
            _panel.ShowPanel();
            if (_states.Count > 0) _panel.Update(_states);
        }
        else if (_panel != null)
        {
            _panel.Close();
            _panel = null;
        }

        SyncTrays();

        if (S.ShowWidget)
        {
            if (!IsVisible) Show();
        }
        else if (IsVisible) Hide();
    }

    /// <summary>Jedna ikona u hodin pro každou zobrazovanou osobu.</summary>
    private void SyncTrays()
    {
        // když se panel na plné liště Windows 11 musí schovat, hodnota se ukáže u hodin
        if (!S.ShowTrayIcon && _panel?.Crowded != true)
        {
            foreach (var t in _trays.Values) t.Dispose();
            _trays.Clear();
            return;
        }
        var states = _states.Count > 0 ? _states : new List<DisplayState> { ComputeState(null) };
        var ids = states.Select(s => s.Id).ToHashSet();
        foreach (var gone in _trays.Keys.Where(k => !ids.Contains(k)).ToList())
        {
            _trays[gone].Dispose();
            _trays.Remove(gone);
        }
        foreach (var st in states)
        {
            if (!_trays.TryGetValue(st.Id, out var tray))
            {
                tray = new TrayIcon { MenuFactory = CreateMenu, Clicked = ToggleWidget };
                _trays[st.Id] = tray;
                tray.Visible = true;
            }
            tray.Update(st);
        }
    }

    private void ToggleWidget()
    {
        S.ShowWidget = !S.ShowWidget;
        Persist();
        if (S.ShowWidget) Activate();
    }

    // ------------------------------------------------------------------ menu

    private IEnumerable<MenuSpec> CreateMenu()
    {
        bool onlyOne(bool self) => self && new[] { S.ShowWidget, S.ShowTaskbarPanel, S.ShowTrayIcon }.Count(x => x) == 1;
        var latest = _people.Where(p => p.Current != null).Select(p => p.Current!.TimeUtc).DefaultIfEmpty().Max();

        var items = new List<MenuSpec>
        {
            new(L.T("MenuRefresh"), () => _ = RefreshAsync(manual: true)),
            new(L.F("MenuLastReading", latest == default ? "–" : latest.ToLocalTime().ToString("HH:mm")), Enabled: false),
            MenuSpec.Separator,
        };

        var known = S.People.Where(p => !string.IsNullOrEmpty(p.Id)).ToList();
        if (known.Count > 1)
        {
            int shown = known.Count(p => p.Show);
            items.Add(new(L.T("MenuPeople"), Children: known.Select(p => new MenuSpec(
                p.Label,
                () => TogglePerson(p.Id),
                p.Show,
                Enabled: !(p.Show && shown == 1))).ToList()));
        }

        items.AddRange(new List<MenuSpec>
        {
            new(L.T("MenuWhere"), Children: new()
            {
                new(L.T("MenuWidget"), () => { S.ShowWidget = !S.ShowWidget; Persist(); },
                    S.ShowWidget, Enabled: !onlyOne(S.ShowWidget)),
                new(L.T("MenuTaskbar"), () => { S.ShowTaskbarPanel = !S.ShowTaskbarPanel; Persist(); },
                    S.ShowTaskbarPanel, Enabled: !onlyOne(S.ShowTaskbarPanel)),
                new(L.T("MenuTray"), () => { S.ShowTrayIcon = !S.ShowTrayIcon; Persist(); },
                    S.ShowTrayIcon, Enabled: !onlyOne(S.ShowTrayIcon)),
            }),
            new(L.T("MenuUnits"), Children: new()
            {
                new("mmol/L", () => { S.UseMmol = true; Persist(); }, S.UseMmol),
                new("mg/dL", () => { S.UseMmol = false; Persist(); }, !S.UseMmol),
            }),
            new(L.T("MenuGraph"), () => { S.ShowGraph = !S.ShowGraph; Persist(); if (S.ShowGraph) _ = RefreshAsync(manual: true); }, S.ShowGraph),
            new(L.T("MenuTopmost"), () => { S.Topmost = !S.Topmost; Persist(); }, S.Topmost),
            new(L.T("MenuLock"), () => { S.Locked = !S.Locked; Persist(); }, S.Locked),
            new(L.T("MenuStartup"), () => { S.StartWithWindows = !S.StartWithWindows; Persist(); }, S.StartWithWindows),
            new("🌐 " + L.LanguageLabel, Children: L.Languages.Select(l => new MenuSpec(
                l.Native, () => SetLanguage(l.Code), l.Code == L.Current)).ToList()),
            new(L.T("MenuReset"), ResetPlacement),
            MenuSpec.Separator,
            new(L.T("MenuSettings"), OpenSettings),
            MenuSpec.Separator,
            new(L.T("MenuExit"), Close),
        });
        return items;
    }

    private void SetLanguage(string code)
    {
        S.Language = code;
        L.Set(code);
        if (_error != null && !_demo) _ = RefreshAsync(manual: true); // chybová hláška v novém jazyce
        Persist();
    }

    private void TogglePerson(string id)
    {
        var ps = S.People.Find(p => p.Id == id);
        if (ps == null) return;
        if (ps.Show && S.People.Count(p => p.Show) == 1) return; // aspoň jedna osoba zůstane
        ps.Show = !ps.Show;
        if (_demo)
        {
            _people = _people.Where(p => S.People.Find(x => x.Id == p.Id)?.Show == true).ToList();
            Persist();
            return;
        }
        _people = _people.Where(p => p.Id != id || ps.Show).ToList();
        Persist();
        _ = RefreshAsync(manual: true);
    }

    private void ResetPlacement()
    {
        var d = new AppSettings();
        Width = _people.Count > 1 ? 300 : d.Width;
        Height = _people.Count > 1 ? MultiHeight(_people.Count) : d.Height;
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - 24;
        Top = wa.Bottom - Height - 24;
        S.TaskbarOffset = d.TaskbarOffset;
        SavePlacement();
        Persist();
    }

    private void Persist()
    {
        ApplySettings();
        _rowsSignature = ""; // přestavět řádky (graf, jména)
        foreach (var p in _people)
            if (S.People.Find(x => x.Id == p.Id) is { } ps) p.Name = _demo && _demoPeople == 1 ? p.Name : ps.Label;
        if (IsLoaded) ApplyCompanions();
        if (!_demo) S.Save();
        UpdateView();
    }

    private void ApplySettings()
    {
        var bg = AppSettings.ParseColor(S.ColorBackground, Color.FromRgb(0x2E, 0x2F, 0x45));
        bg.A = (byte)Math.Round(Math.Clamp(S.BackgroundOpacity, 0, 1) * 255);
        Card.Background = new SolidColorBrush(bg);

        Topmost = S.Topmost;
        ResizeMode = S.Locked ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
        GraphRow.Height = S.ShowGraph ? new GridLength(3, GridUnitType.Star) : new GridLength(0);

        _refreshTimer.Interval = TimeSpan.FromMinutes(Math.Max(1, S.RefreshMinutes));
        if (!_demo) { _refreshTimer.Stop(); _refreshTimer.Start(); }

        if (!_demo) ApplyStartup();
    }

    private void ApplyStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key == null) return;
            if (S.StartWithWindows && Environment.ProcessPath is { } exe)
                key.SetValue(RunName, $"\"{exe}\"");
            else if (key.GetValue(RunName) != null)
                key.DeleteValue(RunName, false);
        }
        catch { }
    }

    private void OpenSettings()
    {
        if (_settingsDlg != null) { _settingsDlg.Activate(); return; }
        var dlg = new SettingsWindow(S.Clone(), CredentialStore.LoadPassword() ?? "") { Owner = IsVisible ? this : null };
        dlg.TestAlert = s => _alerts.Test(s);
        _settingsDlg = dlg;
        bool? ok;
        try { ok = dlg.ShowDialog(); }
        finally { _settingsDlg = null; }
        if (ok != true) return;

        // rozběhnuté obnovení se starým nastavením zrušit a jeho výsledek zahodit
        _generation++;
        _cts?.Cancel();

        var keepPlacement = (Left, Top, Width, Height);
        S = dlg.Result;
        (S.Left, S.Top, S.Width, S.Height) = keepPlacement;
        if (!_demo)
        {
            try { CredentialStore.Save(S.Email, dlg.Password); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Gluko Widget"); }
        }
        _client = null;
        _authFailed = false;
        _autoNotBeforeUtc = default; // případný zámek účtu (_holdUntilUtc) platí dál – je na straně serveru
        _failures = 0;
        _error = null;
        _cache.Clear();
        _people = new List<Person>();
        Persist();
        _ = RefreshAsync(manual: true);
    }

    // ------------------------------------------------------------------ okno

    private void RestorePlacement()
    {
        Width = S.Width > 50 ? S.Width : 230;
        Height = S.Height > 40 ? S.Height : 150;
        var wa = SystemParameters.WorkArea;
        bool valid = !double.IsNaN(S.Left) && !double.IsNaN(S.Top)
            && S.Left + 40 > SystemParameters.VirtualScreenLeft
            && S.Top + 20 > SystemParameters.VirtualScreenTop
            && S.Left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40
            && S.Top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 20;
        Left = valid ? S.Left : wa.Right - Width - 24;
        Top = valid ? S.Top : wa.Bottom - Height - 24;
    }

    private void SavePlacement()
    {
        if (_demo || !IsLoaded) return;
        S.Left = Left;
        S.Top = Top;
        S.Width = ActualWidth;
        S.Height = ActualHeight;
        S.Save();
    }

    private void SaveSnapshot()
    {
        try
        {
            UpdateLayout();
            ApplyRowFonts();
            UpdateLayout();
            DrawRowGraphs();
            DrawSingleGraph();
            UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(this);
            var rtb = new RenderTargetBitmap(
                (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX * 2), (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY * 2),
                96 * dpi.DpiScaleX * 2, 96 * dpi.DpiScaleY * 2, PixelFormats.Pbgra32);
            rtb.Render(Card);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(_snapshotPath!)) enc.Save(fs);

            string baseName = System.IO.Path.ChangeExtension(_snapshotPath!, null);
            if (_panel != null && _panel.Content is FrameworkElement pc)
            {
                _panel.UpdateLayout();
                var prt = new RenderTargetBitmap((int)Math.Ceiling(_panel.ActualWidth * 2), (int)Math.Ceiling(_panel.ActualHeight * 2),
                    192, 192, PixelFormats.Pbgra32);
                // tmavý podklad jako hlavní panel Windows 11
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x24)), null, new Rect(0, 0, _panel.ActualWidth, _panel.ActualHeight));
                prt.Render(dv);
                prt.Render(pc);
                var pe = new PngBitmapEncoder();
                pe.Frames.Add(BitmapFrame.Create(prt));
                using var pfs = File.Create(baseName + "_panel.png");
                pe.Save(pfs);
            }
            for (int i = 0; i < _states.Count; i++)
            {
                var st = _states[i];
                var c = System.Drawing.Color.FromArgb(st.Color.A, st.Color.R, st.Color.G, st.Color.B);
                foreach (int sz in new[] { 16, 32 })
                {
                    using var bmp = TrayIcon.RenderBitmap(st.Value, c, sz);
                    bmp.Save(baseName + $"_tray{i}_{sz}.png", System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
        finally { Close(); }
    }
}
