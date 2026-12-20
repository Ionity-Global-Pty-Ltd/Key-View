using System.Drawing.Drawing2D;
using System.Drawing.Text;
using KeyView.Core.Models;

namespace KeyView.App.UI;

/// <summary>The floating "KEYS" orb — always on top, draggable, click to open the Key-View panel.</summary>
internal sealed class OrbForm : Form
{
    private const float LogicalSize = 96f;

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly ToolTip _toolTip = new() { InitialDelay = 300, ReshowDelay = 120, AutoPopDelay = 6000 };
    private readonly ContextMenuStrip _menu;

    private float _phase;
    private bool _hover;
    private bool _dragging;
    private bool _dragCandidate;
    private Point _dragCursorStart;
    private Point _dragFormStart;

    // Throw / bounce physics ("it bounces when you throw it")
    private readonly System.Windows.Forms.Timer _physicsTimer;
    private double _flightX, _flightY, _velX, _velY;
    private long _lastTick;
    private long _lastMoveTick;
    private double _lastMoveX, _lastMoveY, _throwVx, _throwVy;
    private float _accelPhase;
    private bool _flying;

    private bool _hasData;
    private bool _scanning;
    private int _keyCount;
    private int _aiCount;
    private int _activeCli;

    public event EventHandler? Clicked;
    public event EventHandler? RescanRequested;
    public event EventHandler? AboutRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler? Moved;

    public OrbForm(Point? savedLocation)
    {
        Text = "Key-View";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);

        _menu = BuildMenu();
        ApplyScale();
        Location = ClampToScreen(savedLocation ?? DefaultLocation());

        _animTimer = new System.Windows.Forms.Timer { Interval = 55 };
        _animTimer.Tick += (_, _) =>
        {
            _phase += 0.05f + _accelPhase * 0.02f;
            if (_accelPhase > 0) _accelPhase *= 0.93f;
            if (_phase > MathF.Tau) _phase -= MathF.Tau;
            Invalidate();
        };
        _animTimer.Start();

        _physicsTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _physicsTimer.Tick += (_, _) => StepFlight();
    }

    private void StartFlight(double vxPxPerSec, double vyPxPerSec)
    {
        _flightX = Left;
        _flightY = Top;
        _velX = Math.Clamp(vxPxPerSec, -4200, 4200);
        _velY = Math.Clamp(vyPxPerSec, -4200, 4200);
        _lastTick = Environment.TickCount64;
        _flying = true;
        _physicsTimer.Start();
    }

    private void StepFlight()
    {
        if (!_flying) return;
        long now = Environment.TickCount64;
        double dt = Math.Clamp((now - _lastTick) / 1000.0, 0.004, 0.05);
        _lastTick = now;

        // Air drag + integrate
        double drag = Math.Exp(-0.55 * dt);
        _velX *= drag;
        _velY *= drag;
        _flightX += _velX * dt;
        _flightY += _velY * dt;

        // Bounce inside the working area of the screen the orb is on
        var wa = Screen.FromPoint(new Point((int)Math.Round(_flightX + Width / 2.0), (int)Math.Round(_flightY + Height / 2.0))).WorkingArea;
        const double restitution = 0.74;
        double minX = wa.Left, maxX = wa.Right - Width;
        double minY = wa.Top, maxY = wa.Bottom - Height;

        bool bounced = false;
        if (_flightX < minX) { _flightX = minX; if (_velX < 0) { _velX = -_velX * restitution; bounced = true; } }
        else if (_flightX > maxX) { _flightX = maxX; if (_velX > 0) { _velX = -_velX * restitution; bounced = true; } }
        if (_flightY < minY) { _flightY = minY; if (_velY < 0) { _velY = -_velY * restitution; bounced = true; } }
        else if (_flightY > maxY) { _flightY = maxY; if (_velY > 0) { _velY = -_velY * restitution; bounced = true; } }

        if (bounced)
        {
            // A touch of tangential friction on each wall hit so it settles naturally
            if (Math.Abs(_velX) < 60) _velX = 0;
            if (Math.Abs(_velY) < 60) _velY = 0;
        }

        Location = new Point((int)Math.Round(_flightX), (int)Math.Round(_flightY));

        double speed = Math.Sqrt(_velX * _velX + _velY * _velY);
        if (speed < 42)
        {
            _flying = false;
            _physicsTimer.Stop();
            Location = ClampToScreen(Location);
            _accelPhase = 5f; // little spin celebration
            Moved?.Invoke(this, EventArgs.Empty);
        }
    }

    private float UiScale => DeviceDpi / 96f;

    private static Point DefaultLocation()
    {
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        return new Point(wa.Right - 132, wa.Bottom - 132);
    }

    public Point ClampToScreen(Point p)
    {
        var wa = Screen.FromPoint(p).WorkingArea;
        int w = Width, h = Height;
        int x = Math.Clamp(p.X, wa.Left + 4, Math.Max(wa.Left + 4, wa.Right - w - 4));
        int y = Math.Clamp(p.Y, wa.Top + 4, Math.Max(wa.Top + 4, wa.Bottom - h - 4));
        return new Point(x, y);
    }

    private void ApplyScale()
    {
        float s = UiScale;
        int px = (int)Math.Round(LogicalSize * s);
        ClientSize = new Size(px, px);
        using var path = new GraphicsPath();
        path.AddEllipse(0, 0, px, px);
        Region = new Region(path);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyScale();
        Location = ClampToScreen(Location);
        Invalidate();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()),
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            ShowImageMargin = false,
            Padding = new Padding(4),
            Font = new Font("Segoe UI", 9f),
        };
        menu.Items.Add("Open Key-View", null, (_, _) => Clicked?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Rescan now", null, (_, _) => RescanRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("About Key-View", null, (_, _) => AboutRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Key-View", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        return menu;
    }

    // ------------------------------------------------------------------ Data

    public void SetScanning()
    {
        _scanning = true;
        Invalidate();
    }

    public void SetReport(ScanReport report)
    {
        _hasData = true;
        _scanning = false;
        _keyCount = report.TotalCredentialCount;
        _aiCount = report.AiKeyCount;
        _activeCli = report.ActiveConnectorCount;
        var tip = $"Key-View by Ionity Global\n{_keyCount} active key{(_keyCount == 1 ? "" : "s")} · {_aiCount} AI · {report.SshKeyCount} SSH · {report.CertificateCount} certs · {report.EnvironmentFileCount} env files\n{_activeCli} CLI connector{(_activeCli == 1 ? "" : "s")} active\nClick to open · drag to move · right-click for menu";
        _toolTip.SetToolTip(this, tip);
        Invalidate();
    }

    public void SetError()
    {
        _scanning = false;
        _toolTip.SetToolTip(this, "Key-View — scan failed. Click to open and retry.");
        Invalidate();
    }

    // ------------------------------------------------------------------ Input

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            if (_flying) { _flying = false; _physicsTimer.Stop(); }
            _dragCandidate = true;
            _dragging = false;
            _dragCursorStart = Cursor.Position;
            _dragFormStart = Location;
            _lastMoveTick = Environment.TickCount64;
            _lastMoveX = _dragCursorStart.X;
            _lastMoveY = _dragCursorStart.Y;
            _throwVx = 0;
            _throwVy = 0;
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragCandidate || e.Button != MouseButtons.Left) return;
        var now = Cursor.Position;
        int dx = now.X - _dragCursorStart.X;
        int dy = now.Y - _dragCursorStart.Y;
        if (!_dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) _dragging = true;
        if (_dragging)
        {
            Location = new Point(_dragFormStart.X + dx, _dragFormStart.Y + dy);

            // Track smoothed throw velocity (pixels per millisecond → px/s on release)
            long tick = Environment.TickCount64;
            double dt = tick - _lastMoveTick;
            if (dt >= 4)
            {
                double vx = (now.X - _lastMoveX) / dt;
                double vy = (now.Y - _lastMoveY) / dt;
                _throwVx = _throwVx * 0.55 + vx * 0.45;
                _throwVy = _throwVy * 0.55 + vy * 0.45;
                _lastMoveTick = tick;
                _lastMoveX = now.X;
                _lastMoveY = now.Y;
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left)
        {
            Capture = false;
            bool wasDragging = _dragging;
            _dragCandidate = false;
            _dragging = false;
            if (wasDragging)
            {
                // If the pointer paused before release, don't throw.
                if (Environment.TickCount64 - _lastMoveTick > 90) { _throwVx = 0; _throwVy = 0; }
                double speed = Math.Sqrt(_throwVx * _throwVx + _throwVy * _throwVy) * 1000.0;
                if (speed > 140)
                {
                    StartFlight(_throwVx * 1000.0, _throwVy * 1000.0);
                }
                else
                {
                    Location = ClampToScreen(Location);
                    Moved?.Invoke(this, EventArgs.Empty);
                }
            }
            else
            {
                Clicked?.Invoke(this, EventArgs.Empty);
            }
        }
        else if (e.Button == MouseButtons.Right)
        {
            _menu.Show(Cursor.Position);
        }
    }

    // ------------------------------------------------------------------ Paint

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        float s = UiScale;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Bg);
        g.ScaleTransform(s, s);

        // Obsidian glass body
        using (var body = new GraphicsPath())
        {
            body.AddEllipse(2f, 2f, 92f, 92f);
            using var fill = new PathGradientBrush(body)
            {
                CenterColor = Color.FromArgb(0xFF, 0x17, 0x28, 0x4A),
                SurroundColors = new[] { Color.FromArgb(0xFF, 0x05, 0x08, 0x12) },
                CenterPoint = new PointF(41f, 34f),
            };
            g.FillPath(fill, body);
        }

        // Soft inner core glow
        using (var core = new GraphicsPath())
        {
            core.AddEllipse(17f, 17f, 62f, 62f);
            using var glow = new PathGradientBrush(core)
            {
                CenterColor = Color.FromArgb(90, 0x1B, 0x64, 0xA8),
                SurroundColors = new[] { Color.FromArgb(0, 0x0B, 0x14, 0x28) },
                CenterPoint = new PointF(48f, 46f),
            };
            g.FillPath(glow, core);
        }

        // Dashed orbit + gradient orbit ring (Ionity node mark geometry)
        using (var dashed = new Pen(Color.FromArgb(60, 255, 255, 255), 1f) { DashStyle = DashStyle.Dot })
            g.DrawEllipse(dashed, 13f, 13f, 70f, 70f);

        float ringInset = _hover ? 4.0f : 5.0f;
        float ringWidth = _hover ? 3.4f : 2.8f;
        var ringRect = new RectangleF(ringInset, ringInset, 96f - ringInset * 2, 96f - ringInset * 2);
        using (var orbBrush = new LinearGradientBrush(ringRect, Theme.Blue, Theme.Cyan, 45f))
        using (var ring = new Pen(orbBrush, ringWidth))
            g.DrawEllipse(ring, ringRect);
        using (var halo = new Pen(Color.FromArgb(_hover ? 70 : 36, 0x00, 0xD2, 0xFF), 1.2f))
            g.DrawEllipse(halo, 9f, 9f, 78f, 78f);

        // Rotating satellites
        float cx = 48f, cy = 48f, satR = 42.2f;
        float a1 = _phase;
        float a2 = _phase + MathF.PI;
        var p1 = new PointF(cx + MathF.Cos(a1) * satR, cy + MathF.Sin(a1) * satR);
        var p2 = new PointF(cx + MathF.Cos(a2) * satR, cy + MathF.Sin(a2) * satR);
        using (var g1 = new SolidBrush(Color.FromArgb(70, Theme.Cyan))) g.FillEllipse(g1, p1.X - 6f, p1.Y - 6f, 12f, 12f);
        using (var d1 = new SolidBrush(Theme.Cyan)) g.FillEllipse(d1, p1.X - 2.6f, p1.Y - 2.6f, 5.2f, 5.2f);
        using (var d2 = new SolidBrush(Theme.Violet)) g.FillEllipse(d2, p2.X - 1.8f, p2.Y - 1.8f, 3.6f, 3.6f);

        // KEYS wordmark
        var keysFont = Theme.Ui(8.6f, FontStyle.Bold);
        {
            float spacing = 2.1f;
            float w = Theme.SpacedWidth(g, "KEYS", keysFont, spacing);
            Theme.Spaced(g, "KEYS", keysFont, Color.FromArgb(0x9F, 0xDF, 0xFF), cx - w / 2f, 25.5f, spacing);
        }

        // Active count
        string count = _hasData ? _keyCount.ToString() : (_scanning ? "…" : "0");
        var countFont = Theme.Ui(count.Length >= 3 ? 20f : 26f, FontStyle.Bold);
        {
            var countColor = _hasData && _keyCount > 0 ? Color.White : Color.FromArgb(0x8F, 0xA3, 0xC4);
            Theme.TextCentered(g, count, countFont, countColor, new RectangleF(8f, 36.5f, 80f, 27f));
        }

        // Bottom label: AI count when AI keys exist, otherwise ACTIVE
        string label = _hasData && _aiCount > 0 ? $"{_aiCount} AI" : "ACTIVE";
        var labelFont = Theme.Ui(6.9f, FontStyle.Bold);
        {
            float spacing = 1.35f;
            float w = Theme.SpacedWidth(g, label, labelFont, spacing);
            var labelColor = label.EndsWith("AI") ? Theme.Cyan : Theme.Muted;
            Theme.Spaced(g, label, labelFont, labelColor, cx - w / 2f, 64.5f, spacing);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _animTimer.Stop();
        _animTimer.Dispose();
        _physicsTimer.Stop();
        _physicsTimer.Dispose();
        _menu.Dispose();
        _toolTip.Dispose();
        base.OnFormClosed(e);
    }

    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Color.FromArgb(0x1A, 0x2C, 0x4C);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(0x1A, 0x2C, 0x4C);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(0x1A, 0x2C, 0x4C);
        public override Color MenuItemBorder => Color.FromArgb(0x2F, 0x4A, 0x78);
        public override Color MenuBorder => Color.FromArgb(0x2F, 0x4A, 0x78);
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color SeparatorDark => Theme.Stroke;
        public override Color SeparatorLight => Theme.Stroke;
    }
}
