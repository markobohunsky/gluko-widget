using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace GlukoWidget;

public enum AlertKind { UrgentLow, Low, UrgentHigh, NoData }

/// <summary>Údaje o jedné osobě potřebné pro vyhodnocení upozornění.</summary>
public record AlertInput(string Id, string Name, GlucoseReading? Current);

/// <summary>
/// Hlídá nízkou/vysokou hodnotu a výpadek dat. Při vstupu do stavu upozorní (okno nahoře přes
/// celoobrazovkové aplikace, oznámení Windows, zvuk) a dokud stav trvá, upozornění opakuje.
/// Hystereze: stav skončí až při návratu o kus za práh, aby upozornění neblikalo kolem hranice.
/// </summary>
public sealed class AlertManager : IDisposable
{
    private const double LowHysteresis = 5;   // mg/dL
    private const double HighHysteresis = 10; // mg/dL

    private sealed class Active
    {
        public DateTime LastNotifiedUtc;
        public string Text = "";
    }

    private readonly Dictionary<(string Id, AlertKind Kind), Active> _active = new();
    private AlertWindow? _window;
    private WF.NotifyIcon? _notify;
    private readonly DispatcherTimer _notifyHide = new() { Interval = TimeSpan.FromSeconds(30) };
    private SD.Icon? _appIcon;

    public AlertManager()
    {
        _notifyHide.Tick += (_, _) => { _notifyHide.Stop(); if (_notify != null) _notify.Visible = false; };
    }

    public void Evaluate(AppSettings s, IReadOnlyList<AlertInput> people)
    {
        var now = DateTime.UtcNow;
        var fresh = new List<(string Id, AlertKind Kind, string Text)>();
        var present = new HashSet<(string, AlertKind)>();

        foreach (var p in people)
        {
            if (p.Current == null) continue;
            var cur = p.Current;
            double age = (now - cur.TimeUtc).TotalMinutes;
            bool stale = age > s.StaleMinutes;
            string val = $"{s.Format(cur.MgDl)} {s.UnitLabel}";

            // výpadek dat
            Track(p.Id, AlertKind.NoData, s.AlertNoData && age > s.AlertNoDataMinutes,
                  !s.AlertNoData || age <= s.AlertNoDataMinutes, L.F("AlertNoDataMsg", p.Name, (int)age));

            // hodnoty jen z čerstvého měření; u starého měření stav nechat, jak je
            if (stale) continue;
            double mg = cur.MgDl;
            Track(p.Id, AlertKind.UrgentLow, s.AlertUrgentLow && mg < s.UrgentLow,
                  !s.AlertUrgentLow || mg >= s.UrgentLow + LowHysteresis, L.F("AlertUrgentLowMsg", p.Name, val));
            bool urgentLowActive = _active.ContainsKey((p.Id, AlertKind.UrgentLow));
            Track(p.Id, AlertKind.Low, s.AlertLow && !urgentLowActive && mg < s.Low,
                  !s.AlertLow || urgentLowActive || mg >= s.Low + LowHysteresis, L.F("AlertLowMsg", p.Name, val));
            Track(p.Id, AlertKind.UrgentHigh, s.AlertUrgentHigh && mg > s.UrgentHigh,
                  !s.AlertUrgentHigh || mg <= s.UrgentHigh - HighHysteresis, L.F("AlertUrgentHighMsg", p.Name, val));
        }

        // osoby, které už nejsou zobrazené
        foreach (var key in _active.Keys.Where(k => !present.Contains(k)).ToList())
            _active.Remove(key);

        if (fresh.Count > 0) Notify(s, fresh);
        RefreshWindow();

        void Track(string id, AlertKind kind, bool enter, bool clear, string text)
        {
            var key = (id, kind);
            if (_active.TryGetValue(key, out var a))
            {
                if (clear) { _active.Remove(key); return; }
                present.Add(key);
                a.Text = text;
                if ((now - a.LastNotifiedUtc).TotalMinutes >= s.AlertRepeatMinutes)
                {
                    a.LastNotifiedUtc = now;
                    fresh.Add((id, kind, text));
                }
            }
            else if (enter)
            {
                _active[key] = new Active { LastNotifiedUtc = now, Text = text };
                present.Add(key);
                fresh.Add((id, kind, text));
            }
        }
    }

    /// <summary>Zkušební upozornění z Nastavení.</summary>
    public void Test(AppSettings s)
    {
        string text = L.T("AlertTestMsg");
        Notify(s, new() { ("test", AlertKind.UrgentLow, text) });
    }

    private void Notify(AppSettings s, List<(string Id, AlertKind Kind, string Text)> items)
    {
        bool urgent = items.Any(i => i.Kind == AlertKind.UrgentLow);
        string text = string.Join("\n", items.Select(i => i.Text));
        Log.Info("Upozornění: " + string.Join(", ", items.Select(i => i.Kind)));

        // oznámení Windows (v režimu Nerušit / ve hře ho Windows může potlačit – proto i okno a zvuk)
        try
        {
            _appIcon ??= LoadAppIcon();
            _notify ??= new WF.NotifyIcon { Icon = _appIcon, Text = "Gluko Widget" };
            _notify.Visible = true;
            _notify.ShowBalloonTip(15000, L.T("AlertTitle"), text, urgent ? WF.ToolTipIcon.Error : WF.ToolTipIcon.Warning);
            _notifyHide.Stop();
            _notifyHide.Start();
        }
        catch (Exception ex) { Log.Error("Oznámení Windows", ex); }

        if (s.AlertSound) PlaySound(urgent);
        if (_window != null) _window.Shown = false; // nové upozornění okno znovu otevře
        ShowWindow(_active.Values.Select(a => a.Text).Concat(items.Where(i => i.Id == "test").Select(i => i.Text)).Distinct().ToArray(), urgent);
    }

    private static void PlaySound(bool urgent)
    {
        try
        {
            if (!urgent) { SystemSounds.Exclamation.Play(); return; }
            // velmi nízká: třikrát, aby se dala přeslechnout co nejhůř
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.3) };
            int n = 0;
            SystemSounds.Hand.Play();
            t.Tick += (_, _) => { SystemSounds.Hand.Play(); if (++n >= 2) t.Stop(); };
            t.Start();
        }
        catch (Exception ex) { Log.Error("Zvuk upozornění", ex); }
    }

    private void ShowWindow(string[] lines, bool urgent)
    {
        if (lines.Length == 0) return;
        if (_window == null)
        {
            _window = new AlertWindow();
            _window.Dismissed += () => { if (_window != null) _window.Shown = false; };
            _window.Closed += (_, _) => _window = null;
        }
        _window.SetContent(lines, urgent);
        _window.Shown = true;
        _window.ShowOnTop();
    }

    /// <summary>Aktualizuje text otevřeného okna, zavře ho, když žádný stav netrvá, a drží ho nahoře.</summary>
    private void RefreshWindow()
    {
        if (_window == null || !_window.Shown) return;
        if (_active.Count == 0 && !_window.IsTest) { _window.Shown = false; _window.Hide(); return; }
        if (_active.Count > 0)
            _window.SetContent(_active.Values.Select(a => a.Text).ToArray(), _active.Keys.Any(k => k.Kind == AlertKind.UrgentLow));
        _window.ShowOnTop();
    }

    private static SD.Icon LoadAppIcon()
    {
        try
        {
            var sri = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"));
            if (sri != null) using (sri.Stream) return new SD.Icon(sri.Stream);
        }
        catch { }
        return SD.SystemIcons.Warning;
    }

    public void Dispose()
    {
        _notifyHide.Stop();
        if (_notify != null) { _notify.Visible = false; _notify.Dispose(); _notify = null; }
        _window?.Close();
        _window = null;
    }
}

/// <summary>Výrazné okno upozornění nahoře uprostřed obrazovky, které nekrade fokus a drží se nad ostatními okny.</summary>
public sealed class AlertWindow : Window
{
    private readonly StackPanel _lines = new();
    private readonly Border _card;
    public event Action? Dismissed;
    /// <summary>Okno má být vidět (uživatel ho nezavřel).</summary>
    public bool Shown { get; set; }
    public bool IsTest { get; private set; }

    public AlertWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "Gluko Widget";

        var ok = new Button
        {
            Content = L.T("AlertOk"), Padding = new Thickness(16, 4, 16, 4), Margin = new Thickness(18, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, FontSize = 14,
        };
        ok.Click += (_, _) => { Hide(); Dismissed?.Invoke(); };

        var row = new DockPanel();
        DockPanel.SetDock(ok, Dock.Right);
        row.Children.Add(ok);
        row.Children.Add(_lines);

        _card = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 12, 14, 12),
            Child = row,
            MinWidth = 360,
            MaxWidth = 720,
        };
        Content = _card;

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        };
        SizeChanged += (_, _) => Place();
    }

    public void SetContent(string[] lines, bool urgent)
    {
        IsTest = lines.Length == 1 && lines[0] == L.T("AlertTestMsg");
        _card.Background = new SolidColorBrush(urgent ? Color.FromRgb(0xC6, 0x28, 0x28) : Color.FromRgb(0xD9, 0x7A, 0x00));
        _lines.Children.Clear();
        _lines.Children.Add(new TextBlock { Text = "⚠ " + L.T("AlertTitle"), Foreground = Brushes.White, FontSize = 12, Opacity = 0.85 });
        foreach (var l in lines)
            _lines.Children.Add(new TextBlock
            {
                Text = l, Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
            });
    }

    public void ShowOnTop()
    {
        if (!IsVisible) Show();
        Place();
        var h = new WindowInteropHelper(this).Handle;
        if (h != IntPtr.Zero) SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private void Place()
    {
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth > 0 ? ActualWidth : 400;
        Left = wa.Left + (wa.Width - w) / 2;
        Top = wa.Top + 24;
    }

    private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
