using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GlukoWidget;

/// <summary>
/// Malý panel s hodnotou glukózy položený přímo na hlavní panel Windows (výchozí pozice vlevo,
/// kde Windows 11 ukazuje počasí). Lze ho myší posunout doleva/doprava.
/// Aby ho nepřekrývala tlačítka otevřených programů: na klasické liště (Windows 10 apod.)
/// si panel vyhradí místo zúžením oblasti tlačítek, na liště Windows 11 se při zaplnění
/// schová (<see cref="Crowded"/>) a hodnota se ukáže jako ikona u hodin.
/// </summary>
public class TaskbarPanel : Window
{
    private readonly TextBlock _value = new() { FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _arrow = new() { FontSize = 18, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _line1 = new() { FontSize = 11.5 };
    private readonly TextBlock _line2 = new() { FontSize = 11.5 };
    private readonly Border _border;
    // záložní kontrola; na přepnutí okna (kliknutí na lištu apod.) panel reaguje hned přes WinEvent
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private IntPtr _winEventHook;
    private WinEventDelegate? _winEventProc;   // držet odkaz, jinak ho GC uklidí
    private bool? _leftAlignedCache;
    private DateTime _leftAlignedAt;

    private bool _dragging;
    private bool _moved;
    private double _dragStartX, _dragStartLeft;
    private readonly List<UIElement> _pulsingEls = new();
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _texts = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) };
    private bool _wantVisible;

    // místo na liště
    private IntPtr _band;                 // MSTaskSwWClass – oblast tlačítek programů na klasické liště
    private int _bandInsetL, _bandInsetR; // její přirozené odsazení od okrajů ReBaru (px)
    private bool _uiaBusy;
    private DateTime _uiaNext;

    /// <summary>Lišta Windows 11 je tak plná, že by panel překryl tlačítka programů – panel je schovaný.</summary>
    public bool Crowded { get; private set; }
    public Action? CrowdedChanged { get; set; }

    public double Offset { get; set; }
    public bool Locked { get; set; }
    public Func<IEnumerable<MenuSpec>>? MenuFactory { get; set; }
    public Action? Clicked { get; set; }
    public Action<double>? OffsetChanged { get; set; }

    public TaskbarPanel()
    {
        Title = "Gluko Widget – hlavní panel";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Width;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        UseLayoutRounding = true;

        _texts.Children.Add(_line1);
        _texts.Children.Add(_line2);
        _row.Children.Add(_value);
        _row.Children.Add(_arrow);
        _row.Children.Add(_texts);

        _border = new Border
        {
            // téměř průhledné pozadí, aby panel reagoval na myš
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 0, 12, 0),
            Margin = new Thickness(0, 4, 0, 4),
            Child = _row,
        };
        Content = _border;

        ContextMenu = new ContextMenu();
        ContextMenuOpening += (_, e) =>
        {
            if (MenuFactory == null) { e.Handled = true; return; }
            MenuSpec.Fill(ContextMenu, MenuFactory());
        };

        MouseEnter += (_, _) => _border.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        MouseLeave += (_, _) => _border.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        SizeChanged += (_, _) => Reposition();

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(h, GWL_EXSTYLE);
            SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        };
        _timer.Tick += (_, _) => KeepOnTop();
        Closed += (_, _) => { UnhookForeground(); RestoreBand(); };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => RestoreBand();
    }

    // ------------------------------------------------------------------ zobrazení

    public void ShowPanel()
    {
        _wantVisible = true;
        Reposition();
        if (!IsVisible) Show();
        _timer.Start();
        HookForeground();
        KeepOnTop();
    }

    /// <summary>Při změně okna v popředí (třeba kliknutí na lištu, která pak panel překryje) hned vrátit panel nahoru.</summary>
    private void HookForeground()
    {
        if (_winEventHook != IntPtr.Zero) return;
        _winEventProc = (_, _, _, _, _, _, _) => Dispatcher.BeginInvoke(KeepOnTop, DispatcherPriority.Background);
        _winEventHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _winEventProc, 0, 0, WINEVENT_OUTOFCONTEXT);
    }

    private void UnhookForeground()
    {
        if (_winEventHook != IntPtr.Zero) UnhookWinEvent(_winEventHook);
        _winEventHook = IntPtr.Zero;
    }

    public void HidePanel()
    {
        _wantVisible = false;
        _timer.Stop();
        UnhookForeground();
        Hide();
        RestoreBand();
    }

    public void Update(IReadOnlyList<DisplayState> states)
    {
        if (states.Count == 0) return;
        bool light = IsLightTaskbar();
        var secondary = new SolidColorBrush(light ? Color.FromRgb(0x40, 0x40, 0x40) : Color.FromRgb(0xD0, 0xD0, 0xD8));

        foreach (UIElement el in _pulsingEls) el.BeginAnimation(OpacityProperty, null);
        _pulsingEls.Clear();

        if (states.Count == 1)
        {
            var st = states[0];
            _row.Children.Clear();
            _row.Children.Add(_value);
            _row.Children.Add(_arrow);
            _row.Children.Add(_texts);
            var valueBrush = new SolidColorBrush(st.Color);
            _value.FontSize = 20;
            _value.Text = st.HasValue ? st.Value : "---";
            _value.Foreground = valueBrush;
            _value.TextDecorations = st.HasValue && st.Stale ? TextDecorations.Strikethrough : null;
            _arrow.FontSize = 18;
            _arrow.Text = st.Arrow;
            _arrow.Foreground = valueBrush;
            _line1.Text = st.Unit;
            _line1.Foreground = secondary;
            _line2.Text = st.Error != null ? "⚠ " + L.T("PanelError") : st.HasValue ? st.Ago : L.T("Loading");
            _line2.Foreground = secondary;
            if (st.Urgent) Pulse(_value, _arrow);
        }
        else
        {
            // více osob: „A 7,3 →  T 11,2 ↗ …“
            _row.Children.Clear();
            for (int i = 0; i < states.Count; i++)
            {
                var st = states[i];
                var brush = new SolidColorBrush(st.Color);
                var label = new TextBlock
                {
                    Text = st.Short, FontSize = 12, Foreground = secondary, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(i == 0 ? 0 : 12, 0, 4, 0),
                };
                var value = new TextBlock
                {
                    Text = st.HasValue ? st.Value : "---", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = brush,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextDecorations = st.HasValue && st.Stale ? TextDecorations.Strikethrough : null,
                };
                var arrow = new TextBlock
                {
                    Text = st.Arrow, FontSize = 15, Foreground = brush, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0),
                };
                _row.Children.Add(label);
                _row.Children.Add(value);
                _row.Children.Add(arrow);
                if (st.Urgent) Pulse(value, arrow);
            }
            if (states.Any(s => s.Error != null))
                _row.Children.Add(new TextBlock { Text = "⚠", FontSize = 13, Foreground = secondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        }

        var lines = new List<string>();
        foreach (var st in states)
            lines.Add(st.HasValue ? $"{st.Name}: {st.Value} {st.Unit} {st.Arrow}  ({st.LastTime}, {st.Ago})" : st.Name);
        if (states.FirstOrDefault(s => s.Error != null) is { } err) lines.Add("⚠ " + err.Error);
        if (!Locked) lines.Add(L.T("PanelDragHint"));
        ToolTip = string.Join("\n", lines);
    }

    private void Pulse(params UIElement[] els)
    {
        var a = new DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(0.7)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        foreach (var el in els)
        {
            el.BeginAnimation(OpacityProperty, a);
            _pulsingEls.Add(el);
        }
    }

    // ------------------------------------------------------------------ poloha

    private Rect TaskbarRectDip()
    {
        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
        Rect px;
        if (SHAppBarMessage(ABM_GETTASKBARPOS, ref data) != IntPtr.Zero)
            px = new Rect(data.rc.left, data.rc.top, data.rc.right - data.rc.left, data.rc.bottom - data.rc.top);
        else
            px = new Rect(0, SystemParameters.PrimaryScreenHeight - 48, SystemParameters.PrimaryScreenWidth, 48);

        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect(px.X / dpi.DpiScaleX, px.Y / dpi.DpiScaleY, px.Width / dpi.DpiScaleX, px.Height / dpi.DpiScaleY);
    }

    public void Reposition()
    {
        if (_dragging) return;
        var tb = TaskbarRectDip();
        bool vertical = tb.Height > tb.Width;
        Height = vertical ? 48 : tb.Height;
        double w = ActualWidth > 0 ? ActualWidth : 120;
        if (vertical)
        {
            Left = tb.Left;
            Top = tb.Top + Math.Clamp(Offset, 0, Math.Max(0, tb.Height - Height));
        }
        else
        {
            Top = tb.Top;
            double off = Offset >= 0 ? Offset : AutoOffset(tb, w);
            Left = tb.Left + Math.Clamp(off, 0, Math.Max(0, tb.Width - w));
            if (_wantVisible) MakeRoom(Left, w);
        }
    }

    // ------------------------------------------------------------------ místo mezi tlačítky programů

    private static IntPtr TrayWnd() => FindWindow("Shell_TrayWnd", null);

    /// <summary>Lišta Windows 11 (XAML) – její tlačítka nejdou posunout, jen zjistit jejich polohu.</summary>
    private static bool IsXamlTaskbar(IntPtr tray)
    {
        var bridge = FindWindowEx(tray, IntPtr.Zero, "Windows.UI.Composition.DesktopWindowContentBridge", null);
        return bridge != IntPtr.Zero && IsWindowVisible(bridge);
    }

    /// <summary>Oblast tlačítek programů na klasické liště (Windows 10, případně upravená lišta Windows 11).</summary>
    private static bool FindBand(IntPtr tray, out IntPtr rebar, out IntPtr band)
    {
        band = IntPtr.Zero;
        rebar = FindWindowEx(tray, IntPtr.Zero, "ReBarWindow32", null);
        if (rebar != IntPtr.Zero) band = FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
        return band != IntPtr.Zero && IsWindowVisible(band) && GetWindowRect(band, out var r) && r.right > r.left && r.bottom > r.top;
    }

    /// <summary>Zajistí, aby panel nepřekrýval tlačítka otevřených programů.</summary>
    private void MakeRoom(double leftDip, double widthDip)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        int pL = (int)Math.Round(leftDip * dpi.DpiScaleX), pR = (int)Math.Round((leftDip + widthDip) * dpi.DpiScaleX);
        IntPtr tray = TrayWnd();
        if (tray == IntPtr.Zero) return;

        if (!IsXamlTaskbar(tray) && FindBand(tray, out var rebar, out var band))
        {
            SetCrowded(false);
            GetWindowRect(rebar, out var rb);
            GetWindowRect(band, out var bd);
            if (band != _band)
            {
                // první setkání (nebo restart Průzkumníka): zapamatovat přirozené okraje
                _band = band;
                // větší odsazení = zúžení, které po sobě nechal předchozí (násilně ukončený) běh
                _bandInsetL = bd.left - rb.left is var il && il >= 0 && il <= 8 ? il : 0;
                _bandInsetR = rb.right - bd.right is var ir && ir >= 0 && ir <= 8 ? ir : 0;
            }
            int natL = rb.left + _bandInsetL, natR = rb.right - _bandInsetR;
            int gap = (int)Math.Round(4 * dpi.DpiScaleX);
            int newL = natL, newR = natR;
            if (pR > natL && pL < natR)
            {
                if (pL + pR > natL + natR) newR = Math.Max(natL, pL - gap); // panel vpravo – zúžit zprava
                else newL = Math.Min(natR, pR + gap);                      // panel vlevo – zúžit zleva
            }
            if (Math.Abs(bd.left - newL) > 1 || Math.Abs(bd.right - newR) > 1)
                MoveWindow(band, newL - rb.left, bd.top - rb.top, newR - newL, bd.bottom - bd.top, true);
            return;
        }

        // lišta Windows 11: zjistit polohu tlačítek (na pozadí, nejvýš jednou za 4 s)
        if (_uiaBusy || DateTime.UtcNow < _uiaNext) return;
        _uiaBusy = true;
        _uiaNext = DateTime.UtcNow.AddSeconds(4);
        int margin = (int)Math.Round(6 * dpi.DpiScaleX);
        Task.Run(() =>
        {
            try
            {
                var root = AutomationElement.FromHandle(tray);
                var cond = new PropertyCondition(AutomationElement.ClassNameProperty, "Taskbar.TaskListButtonAutomationPeer");
                foreach (AutomationElement el in root.FindAll(TreeScope.Descendants, cond))
                {
                    var r = el.Current.BoundingRectangle;
                    if (!r.IsEmpty && r.Width > 0 && r.Right > pL - margin && r.Left < pR + margin) return (bool?)true;
                }
                return false;
            }
            catch { return null; }
        }).ContinueWith(t => Dispatcher.BeginInvoke(() =>
        {
            _uiaBusy = false;
            if (t.Result is bool crowded) SetCrowded(crowded);
        }));
    }

    private void SetCrowded(bool crowded)
    {
        if (Crowded == crowded) return;
        Crowded = crowded;
        CrowdedChanged?.Invoke();
        KeepOnTop();
    }

    /// <summary>Po násilném ukončení widgetu (instalace, odinstalace) vrátí oblasti tlačítek celou šířku.</summary>
    public static void ResetTaskbarBand()
    {
        try
        {
            IntPtr tray = TrayWnd();
            if (tray == IntPtr.Zero || IsXamlTaskbar(tray) || !FindBand(tray, out var rebar, out var band)) return;
            GetWindowRect(rebar, out var rb);
            GetWindowRect(band, out var bd);
            int l = bd.left - rb.left is var il && il >= 0 && il <= 8 ? il : 0;
            if (rb.right - bd.right > 8 || bd.left - rb.left > 8)
                MoveWindow(band, l, bd.top - rb.top, rb.right - rb.left - l, bd.bottom - bd.top, true);
        }
        catch { }
    }

    /// <summary>Vrátí oblasti tlačítek programů původní šířku.</summary>
    private void RestoreBand()
    {
        if (_band == IntPtr.Zero) return;
        IntPtr tray = TrayWnd();
        if (tray != IntPtr.Zero && FindBand(tray, out var rebar, out var band) && band == _band)
        {
            GetWindowRect(rebar, out var rb);
            GetWindowRect(band, out var bd);
            int natL = rb.left + _bandInsetL, natR = rb.right - _bandInsetR;
            MoveWindow(band, natL - rb.left, bd.top - rb.top, natR - natL, bd.bottom - bd.top, true);
        }
        _band = IntPtr.Zero;
    }

    /// <summary>
    /// Výchozí poloha tam, kde Windows 11 ukazuje počasí: při zarovnání ikon na střed úplně vlevo,
    /// při zarovnání doleva vpravo vedle oznamovací oblasti (u hodin).
    /// </summary>
    private double AutoOffset(Rect tb, double w)
    {
        IntPtr tray = TrayWnd();
        // klasická lišta má Start vlevo, takže panel patří k hodinám
        bool classic = tray != IntPtr.Zero && !IsXamlTaskbar(tray) && FindBand(tray, out _, out _);
        if (!classic && !IsTaskbarLeftAligned()) return 6;
        var dpi = VisualTreeHelper.GetDpi(this);
        IntPtr notify = tray != IntPtr.Zero ? FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null) : IntPtr.Zero;
        if (notify != IntPtr.Zero && GetWindowRect(notify, out var r) && r.right > r.left)
            return r.left / dpi.DpiScaleX - tb.Left - w - 8;
        return tb.Width - w - 330;
    }

    /// <summary>Zarovnání ikon lišty (registr se čte nejvýš jednou za 10 s).</summary>
    private bool IsTaskbarLeftAligned()
    {
        if (_leftAlignedCache is bool cached && DateTime.UtcNow - _leftAlignedAt < TimeSpan.FromSeconds(10)) return cached;
        bool v;
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            v = k?.GetValue("TaskbarAl") is int a && a == 0;
        }
        catch { v = false; }
        _leftAlignedCache = v;
        _leftAlignedAt = DateTime.UtcNow;
        return v;
    }

    private void KeepOnTop()
    {
        if (!_wantVisible) return;

        // v celoobrazovkové aplikaci / hře / prezentaci panel schovat
        bool fullscreen = SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;
        if (fullscreen) { if (IsVisible) Hide(); return; }

        Reposition();
        if (Crowded) { if (IsVisible) Hide(); return; }
        if (!IsVisible) Show();
        var h = new WindowInteropHelper(this).Handle;
        if (h != IntPtr.Zero)
            SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _moved = false;
        _dragStartX = PointToScreenDip(e).X;
        _dragStartLeft = Left;
        CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || Locked) return;
        double dx = PointToScreenDip(e).X - _dragStartX;
        if (Math.Abs(dx) > 3) _moved = true;
        if (!_moved) return;
        var tb = TaskbarRectDip();
        Left = Math.Clamp(_dragStartLeft + dx, tb.Left, tb.Right - ActualWidth);
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        if (_moved && !Locked)
        {
            Offset = Left - TaskbarRectDip().Left;
            OffsetChanged?.Invoke(Offset);
        }
        else
        {
            Clicked?.Invoke();
        }
    }

    private Point PointToScreenDip(MouseEventArgs e)
    {
        var p = PointToScreen(e.GetPosition(this));
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY);
    }

    private static bool IsLightTaskbar()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ Win32

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;
    private const uint ABM_GETTASKBARPOS = 0x00000005;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    private delegate void WinEventDelegate(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    private const uint EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventDelegate proc, uint pid, uint tid, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("shell32.dll")]
    private static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
