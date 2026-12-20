using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using KeyView.Core.Models;

namespace KeyView.Avalonia;

/// <summary>Custom-painted floating KEYS orb (96 x 96 logical units).</summary>
public sealed class OrbControl : Control
{
    public const double LogicalSize = 96;

    private readonly DispatcherTimer _timer;
    private double _phase;
    private bool _hover;
    private bool _hasData;
    private bool _scanning;
    private int _count;
    private int _ai;
    private int _ssh;
    private int _certs;
    private int _envFiles;
    private int _cli;

    private bool _dragCandidate;
    private bool _dragging;
    private PixelPoint _startWin;
    private PixelPoint _startPointer;

    // Throw / bounce physics
    private readonly DispatcherTimer _physTimer;
    private double _fx, _fy, _vx, _vy;
    private long _lastTickMs, _lastMoveMs;
    private double _lastMoveX, _lastMoveY, _throwVx, _throwVy;
    private bool _flying;
    private double _spin;

    public event EventHandler? Clicked;
    public event EventHandler? RescanRequested;
    public event EventHandler? AboutRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler? Moved;

    public OrbControl()
    {
        Width = LogicalSize;
        Height = LogicalSize;
        Cursor = new Cursor(StandardCursorType.Hand);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
        _timer.Tick += (_, _) =>
        {
            _phase += 0.05 + _spin * 0.02;
            if (_spin > 0) _spin *= 0.93;
            if (_phase > Math.Tau) _phase -= Math.Tau;
            InvalidateVisual();
        };
        _timer.Start();

        _physTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _physTimer.Tick += (_, _) => StepFlight();

        var menu = new ContextMenu();
        var open = new MenuItem { Header = "Open Key-View" };
        open.Click += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        var rescan = new MenuItem { Header = "Rescan now" };
        rescan.Click += (_, _) => RescanRequested?.Invoke(this, EventArgs.Empty);
        var about = new MenuItem { Header = "About Key-View" };
        about.Click += (_, _) => AboutRequested?.Invoke(this, EventArgs.Empty);
        var exit = new MenuItem { Header = "Exit Key-View" };
        exit.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(open);
        menu.Items.Add(rescan);
        menu.Items.Add(about);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);
        ContextMenu = menu;
    }

    public void SetScanning()
    {
        _scanning = true;
        InvalidateVisual();
    }

    public void SetError()
    {
        _scanning = false;
        InvalidateVisual();
    }

    public void SetReport(ScanReport r)
    {
        _hasData = true;
        _scanning = false;
        _count = r.TotalCredentialCount;
        _ai = r.AiKeyCount;
        _ssh = r.SshKeyCount;
        _certs = r.CertificateCount;
        _envFiles = r.EnvironmentFileCount;
        _cli = r.ActiveConnectorCount;
        ToolTip.SetTip(this, $"Key-View by Ionity Global\n{_count} active key{(_count == 1 ? "" : "s")} · {_ai} AI · {_ssh} SSH · {_certs} certs · {_envFiles} env files\n{_cli} CLI connector{(_cli == 1 ? "" : "s")} active\nClick to open · drag to move · right-click for menu");
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        var c = new Point(48, 48);
        // Obsidian glass body
        var body = new RadialGradientBrush
        {
            Center = new RelativePoint(0.42, 0.35, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.42, 0.35, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.72, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.72, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#17284a"), 0),
                new GradientStop(Color.Parse("#0a1122"), 0.55),
                new GradientStop(Color.Parse("#050812"), 1),
            },
        };
        ctx.DrawEllipse(body, null, c, 46, 46);

        var core = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(T.A(Color.Parse("#1b64a8"), 70), 0),
                new GradientStop(T.A(Color.Parse("#0b1428"), 0), 1),
            },
        };
        ctx.DrawEllipse(core, null, new Point(48, 46), 31, 31);

        ctx.DrawEllipse(null, T.P(T.A(Colors.White, 45), 1), c, 35, 35);
        ctx.DrawEllipse(null, T.P(T.A(T.Cyan, _hover ? 70 : 36), 1.2), c, 39, 39);

        var ringBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.1, 0.1, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.9, 0.9, RelativeUnit.Relative),
            GradientStops = { new GradientStop(T.Blue, 0), new GradientStop(T.Cyan, 0.55), new GradientStop(T.Blue, 1) },
        };
        ctx.DrawEllipse(null, new Pen(ringBrush, _hover ? 3.4 : 2.8), c, 43, 43);

        // Satellites
        double r = 42.2;
        var p1 = new Point(48 + Math.Cos(_phase) * r, 48 + Math.Sin(_phase) * r);
        var p2 = new Point(48 + Math.Cos(_phase + Math.PI) * r, 48 + Math.Sin(_phase + Math.PI) * r);
        ctx.DrawEllipse(T.B(T.A(T.Cyan, 70)), null, p1, 6, 6);
        ctx.DrawEllipse(T.B(T.Cyan), null, p1, 2.6, 2.6);
        ctx.DrawEllipse(T.B(T.Violet), null, p2, 1.8, 1.8);

        // KEYS wordmark
        var keysFt = T.Ft("KEYS", 8.6, Color.Parse("#9fdfff"), FontWeight.Bold);
        double spacedW = 0;
        foreach (var ch in "KEYS") spacedW += T.Measure(ch.ToString(), 8.6, FontWeight.Bold) + 2.1;
        spacedW -= 2.1;
        T.Spaced(ctx, "KEYS", 8.6, Color.Parse("#9fdfff"), 48 - spacedW / 2, 25.5, 2.1);

        // Count
        string count = _hasData ? _count.ToString() : (_scanning ? "…" : "0");
        double countSize = count.Length >= 3 ? 20 : 26;
        var cf = T.Ft(count, countSize, _hasData && _count > 0 ? Colors.White : T.Muted, FontWeight.Bold);
        ctx.DrawText(cf, new Point(48 - cf.Width / 2, 36.5 + (27 - cf.Height) / 2));

        // Bottom label
        string label = _hasData && _ai > 0 ? $"{_ai} AI" : "ACTIVE";
        double lw = 0;
        foreach (var ch in label) lw += T.Measure(ch.ToString(), 6.9, FontWeight.Bold) + 1.35;
        lw -= 1.35;
        T.Spaced(ctx, label, 6.9, label.EndsWith("AI") ? T.Cyan : T.Muted, 48 - lw / 2, 64.5, 1.35);
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        _hover = true;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = false;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        if (_flying) { _flying = false; _physTimer.Stop(); }
        _dragCandidate = true;
        _dragging = false;
        _startWin = (TopLevel.GetTopLevel(this) as Window)?.Position ?? default;
        _startPointer = this.PointToScreen(pt.Position);
        _lastMoveMs = Environment.TickCount64;
        _lastMoveX = _startPointer.X;
        _lastMoveY = _startPointer.Y;
        _throwVx = 0;
        _throwVy = 0;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragCandidate) return;
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var now = this.PointToScreen(pt.Position);
        int dx = now.X - _startPointer.X, dy = now.Y - _startPointer.Y;
        if (!_dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) _dragging = true;
        if (!_dragging) return;
        if (TopLevel.GetTopLevel(this) is Window win)
            win.Position = new PixelPoint(_startWin.X + dx, _startWin.Y + dy);

        long tick = Environment.TickCount64;
        double dt = tick - _lastMoveMs;
        if (dt >= 4)
        {
            double vx = (now.X - _lastMoveX) / dt;
            double vy = (now.Y - _lastMoveY) / dt;
            _throwVx = _throwVx * 0.55 + vx * 0.45;
            _throwVy = _throwVy * 0.55 + vy * 0.45;
            _lastMoveMs = tick;
            _lastMoveX = now.X;
            _lastMoveY = now.Y;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        e.Pointer.Capture(null);
        bool wasDragging = _dragging;
        _dragCandidate = false;
        _dragging = false;
        if (wasDragging)
        {
            if (Environment.TickCount64 - _lastMoveMs > 90) { _throwVx = 0; _throwVy = 0; }
            double speed = Math.Sqrt(_throwVx * _throwVx + _throwVy * _throwVy) * 1000.0;
            if (speed > 140 && TopLevel.GetTopLevel(this) is Window win)
                StartFlight(win, _throwVx * 1000.0, _throwVy * 1000.0);
            else
                Moved?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Clicked?.Invoke(this, EventArgs.Empty);
        }
    }

    private void StartFlight(Window win, double vx, double vy)
    {
        _fx = win.Position.X;
        _fy = win.Position.Y;
        _vx = Math.Clamp(vx, -4200, 4200);
        _vy = Math.Clamp(vy, -4200, 4200);
        _lastTickMs = Environment.TickCount64;
        _flying = true;
        _physTimer.Start();
    }

    private void StepFlight()
    {
        if (!_flying) return;
        var win = TopLevel.GetTopLevel(this) as Window;
        if (win is null) { _flying = false; _physTimer.Stop(); return; }

        long now = Environment.TickCount64;
        double dt = Math.Clamp((now - _lastTickMs) / 1000.0, 0.004, 0.05);
        _lastTickMs = now;

        double drag = Math.Exp(-0.55 * dt);
        _vx *= drag;
        _vy *= drag;
        _fx += _vx * dt;
        _fy += _vy * dt;

        var screen = win.Screens.ScreenFromWindow(win) ?? win.Screens.Primary;
        if (screen is null) { _flying = false; _physTimer.Stop(); Moved?.Invoke(this, EventArgs.Empty); return; }
        var wa = screen.WorkingArea;
        double scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        double w = LogicalSize * scale, h = LogicalSize * scale;
        double minX = wa.X, maxX = wa.Right - w, minY = wa.Y, maxY = wa.Bottom - h;
        const double restitution = 0.74;

        if (_fx < minX) { _fx = minX; if (_vx < 0) _vx = -_vx * restitution; }
        else if (_fx > maxX) { _fx = maxX; if (_vx > 0) _vx = -_vx * restitution; }
        if (_fy < minY) { _fy = minY; if (_vy < 0) _vy = -_vy * restitution; }
        else if (_fy > maxY) { _fy = maxY; if (_vy > 0) _vy = -_vy * restitution; }

        win.Position = new PixelPoint((int)Math.Round(_fx), (int)Math.Round(_fy));

        double speed = Math.Sqrt(_vx * _vx + _vy * _vy);
        if (speed < 42)
        {
            _flying = false;
            _physTimer.Stop();
            _spin = 5;
            Moved?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>Transparent, always-on-top, borderless window hosting the orb.</summary>
public sealed class OrbWindow : Window
{
    public OrbControl Orb { get; }

    public OrbWindow(PixelPoint? savedPosition)
    {
        Width = OrbControl.LogicalSize;
        Height = OrbControl.LogicalSize;
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.None };
        WindowStartupLocation = WindowStartupLocation.Manual;
        Orb = new OrbControl();
        Content = Orb;

        if (savedPosition is { } sp)
        {
            Position = sp;
        }
        else
        {
            var wa = Screens.Primary?.WorkingArea ?? new PixelRect(0, 0, 1920, 1080);
            Position = new PixelPoint(wa.Right - 132, wa.Bottom - 132);
        }
    }
}
