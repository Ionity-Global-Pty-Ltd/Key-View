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
            _phase += 0.05f;
            if (_phase > MathF.Tau) _phase -= MathF.Tau;
            Invalidate();
        };
        _animTimer.Start();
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
        _keyCount = report.ActiveKeyCount;
        _aiCount = report.AiKeyCount;
        _activeCli = report.ActiveConnectorCount;
        var tip = $"Key-View by Ionity Global\n{_keyCount} active key{(_keyCount == 1 ? "" : "s")} · {_aiCount} AI · {_activeCli} CLI connector{(_activeCli == 1 ? "" : "s")} active\nClick to open · drag to move · right-click for menu";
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
            _dragCandidate = true;
            _dragging = false;
            _dragCursorStart = Cursor.Position;
            _dragFormStart = Location;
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
        if (_dragging) Location = new Point(_dragFormStart.X + dx, _dragFormStart.Y + dy);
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
                Location = ClampToScreen(Location);
                Moved?.Invoke(this, EventArgs.Empty);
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
