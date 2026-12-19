using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GlukoWidget;

/// <summary>
/// Malý panel s hodnotou glukózy položený přímo na hlavní panel Windows (výchozí pozice vlevo,
/// kde Windows 11 ukazuje počasí). Lze ho myší posunout doleva/doprava.
/// </summary>
public class TaskbarPanel : Window
{
    private readonly TextBlock _value = new() { FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _arrow = new() { FontSize = 18, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _line1 = new() { FontSize = 11.5 };
    private readonly TextBlock _line2 = new() { FontSize = 11.5 };
    private readonly Border _border;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1.5) };

    private bool _dragging;
    private bool _moved;
    private double _dragStartX, _dragStartLeft;
    private readonly List<UIElement> _pulsingEls = new();
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _texts = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) };
    private bool _wantVisible;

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
    }

    // ------------------------------------------------------------------ zobrazení

    public void ShowPanel()
    {
        _wantVisible = true;
        Reposition();
        if (!IsVisible) Show();
        _timer.Start();
        KeepOnTop();
    }

    public void HidePanel()
    {
        _wantVisible = false;
        _timer.Stop();
        Hide();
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
        }
    }

    /// <summary>
    /// Výchozí poloha tam, kde Windows 11 ukazuje počasí: při zarovnání ikon na střed úplně vlevo,
    /// při zarovnání doleva vpravo vedle oznamovací oblasti (u hodin).
    /// </summary>
    private double AutoOffset(Rect tb, double w)
    {
        if (!IsTaskbarLeftAligned()) return 6;
        var dpi = VisualTreeHelper.GetDpi(this);
        IntPtr tray = FindWindow("Shell_TrayWnd", null);
        IntPtr notify = tray != IntPtr.Zero ? FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null) : IntPtr.Zero;
        if (notify != IntPtr.Zero && GetWindowRect(notify, out var r) && r.right > r.left)
            return r.left / dpi.DpiScaleX - tb.Left - w - 8;
        return tb.Width - w - 330;
    }

    private static bool IsTaskbarLeftAligned()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            return k?.GetValue("TaskbarAl") is int v && v == 0;
        }
        catch { return false; }
    }

    private void KeepOnTop()
    {
        if (!_wantVisible) return;

        // v celoobrazovkové aplikaci / hře / prezentaci panel schovat
        bool fullscreen = SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;
        if (fullscreen) { if (IsVisible) Hide(); return; }
        if (!IsVisible) Show();

        Reposition();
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
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
