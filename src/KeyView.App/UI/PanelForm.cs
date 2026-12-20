using System.Drawing.Drawing2D;
using System.Drawing.Text;
using KeyView.Core.Models;

namespace KeyView.App.UI;

/// <summary>
/// The Key-View panel: hero summary, active keys (click a row to see where it lives) and
/// machine-wide CLI connectors. Single custom-painted surface for a crisp, flicker-free dark UI.
/// </summary>
internal sealed class PanelForm : Form
{
    private const float LogicalW = 458f;
    private const float MaxLogicalH = 672f;
    private const float HeaderH = 78f;
    private const float FooterH = 36f;
    private const float PadX = 18f;
    private const float ContentTop = HeaderH;
    private const float Gap = 7f;

    private enum HitKind { None, Refresh, Close, KeyRow, CliRow, FooterLink }

    private readonly record struct Hit(RectangleF Rect, HitKind Kind, int Index);

    private readonly Image? _nodeMark;
    private readonly Image? _orbMark;
    private readonly ToolTip _tip = new();
    private readonly List<Hit> _hits = new();

    private ScanReport? _report;
    private bool _scanning;
    private string? _error;
    private int _selKey = -1;
    private int _selCli = -1;
    private HitKind _hoverKind = HitKind.None;
    private int _hoverIndex = -1;
    private float _scroll;
    private float _maxScroll;
    private bool _allowClose;

    public event EventHandler? RescanRequested;

    public PanelForm()
    {
        Text = "Key-View by Ionity Global";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        _nodeMark = BrandAssets.Load(AppInfo.NodeMarkResource);
        _orbMark = BrandAssets.Load(AppInfo.OrbResource);
        ApplyScale();
    }

    private float UiScale => DeviceDpi / 96f;

    private void ApplyScale()
    {
        float s = UiScale;
        int w = (int)Math.Round(LogicalW * s);
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int h = (int)Math.Round(Math.Min(MaxLogicalH, wa.Height / s - 16f) * s);
        Size = new Size(w, h);
        using var path = Theme.RoundRect(new RectangleF(0, 0, w, h), 20f * s);
        Region = new Region(path);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyScale();
        Invalidate();
    }

    // ------------------------------------------------------------------ Data

    public void SetScanning()
    {
        _scanning = true;
        Invalidate();
    }

    public void SetReport(ScanReport report)
    {
        _report = report;
        _scanning = false;
        _error = null;
        if (_selKey >= report.Keys.Count) _selKey = -1;
        if (_selCli >= report.Connectors.Count) _selCli = -1;
        Invalidate();
    }

    public void SetError(string message)
    {
        _scanning = false;
        _error = message;
        Invalidate();
    }

    /// <summary>Used by the offline preview renderer to show the "clicked → where" detail state.</summary>
    public void SetSelection(int keyIndex, int cliIndex)
    {
        _selKey = keyIndex;
        _selCli = cliIndex;
        Invalidate();
    }

    public void ShowNear(Rectangle orbBounds)
    {
        var wa = Screen.FromRectangle(orbBounds).WorkingArea;
        float s = UiScale;
        int gap = (int)(12 * s);
        int x = orbBounds.Left - Width - gap;
        if (x < wa.Left + 8) x = orbBounds.Right + gap;
        x = Math.Clamp(x, wa.Left + 8, Math.Max(wa.Left + 8, wa.Right - Width - 8));
        int y = orbBounds.Top + orbBounds.Height / 2 - Height / 2;
        y = Math.Clamp(y, wa.Top + 8, Math.Max(wa.Top + 8, wa.Bottom - Height - 8));
        Location = new Point(x, y);
        Show();
        BringToFront();
        Activate();
        Invalidate();
    }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _tip.Dispose();
        _nodeMark?.Dispose();
        _orbMark?.Dispose();
        base.OnFormClosed(e);
    }

    // ------------------------------------------------------------------ Input

    private PointF Logical(Point client) => new(client.X / UiScale, client.Y / UiScale);

    private Hit? HitAt(PointF p)
    {
        float h = Height / UiScale;
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            var hit = _hits[i];
            bool isRow = hit.Kind is HitKind.KeyRow or HitKind.CliRow;
            if (isRow && (p.Y < ContentTop || p.Y > h - FooterH)) continue;
            if (hit.Rect.Contains(p)) return hit;
        }
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = HitAt(Logical(e.Location));
        var kind = hit?.Kind ?? HitKind.None;
        int idx = hit?.Index ?? -1;
        if (kind != _hoverKind || idx != _hoverIndex)
        {
            _hoverKind = kind;
            _hoverIndex = idx;
            Cursor = kind == HitKind.None ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverKind != HitKind.None)
        {
            _hoverKind = HitKind.None;
            _hoverIndex = -1;
            Invalidate();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_maxScroll <= 0) return;
        _scroll = Math.Clamp(_scroll - e.Delta * 0.55f, 0, Math.Max(0, _maxScroll));
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        var hit = HitAt(Logical(e.Location));
        if (hit is not { } h) return;
        switch (h.Kind)
        {
            case HitKind.Refresh:
                RescanRequested?.Invoke(this, EventArgs.Empty);
                break;
            case HitKind.Close:
                Hide();
                break;
            case HitKind.KeyRow:
                _selKey = _selKey == h.Index ? -1 : h.Index;
                Invalidate();
                break;
            case HitKind.CliRow:
                _selCli = _selCli == h.Index ? -1 : h.Index;
                Invalidate();
                break;
            case HitKind.FooterLink:
                BrandAssets.OpenUrl(AppInfo.SiteUrl);
                break;
        }
    }

    // ------------------------------------------------------------------ Paint

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        float s = UiScale;
        float w = Width / s;
        float h = Height / s;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Bg);
        g.ScaleTransform(s, s);

        // Obsidian-glass body
        var bodyRect = new RectangleF(0, 0, w, h);
        using (var bodyPath = Theme.RoundRect(bodyRect, 20f))
        using (var bodyBrush = new LinearGradientBrush(new RectangleF(0, 0, w, h), Theme.PanelTop, Theme.PanelBottom, 90f))
            g.FillPath(bodyBrush, bodyPath);

        _hits.Clear();
        float contentBottom = h - FooterH;

        var state = g.Save();
        g.SetClip(new RectangleF(0, ContentTop, w, contentBottom - ContentTop));
        float y = ContentTop + 10f - _scroll;
        float cardX = PadX;
        float cardW = w - PadX * 2f;

        // ---------------------------------------------------------- Hero
        DrawHero(g, w, ref y, cardX, cardW);

        // ---------------------------------------------------------- Active keys
        var keys = _report?.Keys ?? Array.Empty<KeyFinding>();
        DrawSectionHeader(g, w, ref y, "ACTIVE KEYS", $"{keys.Count} {(keys.Count == 1 ? "KEY" : "KEYS")}", Theme.Cyan);

        if (keys.Count == 0)
        {
            DrawEmpty(g, new RectangleF(cardX, y, cardW, 48f),
                _scanning ? "Scanning environment…" : "No active API / AI keys found in your environment.");
            y += 48f + 14f;
        }
        else
        {
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                bool sel = _selKey == i;
                bool hov = _hoverKind == HitKind.KeyRow && _hoverIndex == i;
                var row = new RectangleF(cardX, y, cardW, 40f);
                DrawRowBackground(g, row, sel, hov);

                var catColor = Theme.CategoryColor(k.Category);
                using (var glow = new SolidBrush(Theme.Alpha(catColor, 40))) g.FillEllipse(glow, row.X + 10.5f, row.Y + 13.5f, 13f, 13f);
                using (var dot = new SolidBrush(catColor)) g.FillEllipse(dot, row.X + 13f, row.Y + 16f, 8f, 8f);

                var chipFont = Theme.Ui(8.8f, FontStyle.Bold);
                string catText = Theme.CategoryLabel(k.Category);
                string scopeText = Theme.ScopeLabel(k.Scope);
                float catW = Theme.Measure(g, catText, chipFont) + 14f;
                float scopeW = Theme.Measure(g, scopeText, chipFont) + 14f;
                var catRect = new RectangleF(row.Right - 10f - catW, row.Y + 11f, catW, 18f);
                Theme.FillRound(g, catRect, 9f, Theme.Alpha(catColor, 24), Theme.Alpha(catColor, 90), 1f);
                Theme.TextCentered(g, catText, chipFont, catColor, catRect);
                var scopeRect = new RectangleF(catRect.X - 6f - scopeW, row.Y + 11f, scopeW, 18f);
                Theme.FillRound(g, scopeRect, 9f, Color.FromArgb(0x0C, 0x14, 0x26), Theme.Stroke, 1f);
                Theme.TextCentered(g, scopeText, chipFont, Theme.Muted, scopeRect);

                var nameFont = Theme.Mono(12.2f, FontStyle.Bold);
                float nameX = row.X + 30f;
                float nameMax = scopeRect.X - 8f - nameX;
                var name = Theme.Ellipsize(g, k.Name, nameFont, Math.Max(48f, nameMax));
                Theme.Text(g, name, nameFont, Theme.Ink, nameX, row.Y + 12.5f);

                _hits.Add(new Hit(row, HitKind.KeyRow, i));
                y += 40f + Gap;

                if (sel)
                {
                    DrawKeyDetail(g, k, new RectangleF(cardX + 2f, y, cardW - 4f, 104f));
                    y += 104f + Gap + 3f;
                }
            }
            y += 12f;
        }

        // ---------------------------------------------------------- CLI connectors
        var connectors = _report?.Connectors ?? Array.Empty<CliConnector>();
        int activeCli = connectors.Count(c => c.Active);
        DrawSectionHeader(g, w, ref y, "CLI CONNECTORS", $"{activeCli} ACTIVE · {connectors.Count} FOUND", Theme.Green);

        if (connectors.Count == 0)
        {
            DrawEmpty(g, new RectangleF(cardX, y, cardW, 48f),
                _scanning ? "Looking for CLI connectors…" : "No CLI connectors detected on PATH.");
            y += 48f + 12f;
        }
        else
        {
            for (int i = 0; i < connectors.Count; i++)
            {
                var c = connectors[i];
                bool sel = _selCli == i;
                bool hov = _hoverKind == HitKind.CliRow && _hoverIndex == i;
                var row = new RectangleF(cardX, y, cardW, 44f);
                DrawRowBackground(g, row, sel, hov);

                // Status light
                float dotCx = row.X + 20f, dotCy = row.Y + 22f;
                if (c.Active)
                {
                    using var glow = new SolidBrush(Theme.Alpha(Theme.Green, 45));
                    g.FillEllipse(glow, dotCx - 8f, dotCy - 8f, 16f, 16f);
                    using var dot = new SolidBrush(Theme.Green);
                    g.FillEllipse(dot, dotCx - 3.8f, dotCy - 3.8f, 7.6f, 7.6f);
                }
                else
                {
                    using var ring = new Pen(Theme.Dim, 1.6f);
                    g.DrawEllipse(ring, dotCx - 3.8f, dotCy - 3.8f, 7.6f, 7.6f);
                }

                var nameFont = Theme.Ui(12.4f, FontStyle.Bold);
                var statusFont = Theme.Ui(10.4f);
                float textX = row.X + 36f;
                float textMax = row.Right - 36f - textX;
                Theme.Text(g, Theme.Ellipsize(g, c.Name, nameFont, textMax), nameFont, Theme.Ink, textX, row.Y + 6.5f);
                var statusColor = c.Active ? Color.FromArgb(0xA9, 0xC7, 0xDD) : Theme.Dim;
                Theme.Text(g, Theme.Ellipsize(g, c.Status, statusFont, textMax), statusFont, statusColor, textX, row.Y + 23.5f);

                // Caret
                float cx = row.Right - 20f, cy = row.Y + 22f;
                using (var caret = new Pen(sel ? Theme.Cyan : Theme.Muted, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (sel) g.DrawLines(caret, new[] { new PointF(cx - 4.5f, cy + 2.5f), new PointF(cx, cy - 2f), new PointF(cx + 4.5f, cy + 2.5f) });
                    else g.DrawLines(caret, new[] { new PointF(cx - 4.5f, cy - 2.5f), new PointF(cx, cy + 2f), new PointF(cx + 4.5f, cy - 2.5f) });
                }

                _hits.Add(new Hit(row, HitKind.CliRow, i));
                y += 44f + Gap;

                if (sel)
                {
                    float detailH = DrawCliDetail(g, c, new RectangleF(cardX + 2f, y, cardW - 4f, 112f), cardW - 4f);
                    y += detailH + Gap + 3f;
                }
            }
        }

        float contentBottomInContent = y + _scroll + 10f;
        _maxScroll = Math.Max(0, contentBottomInContent - contentBottom);
        if (_scroll > _maxScroll) _scroll = _maxScroll;
        g.Restore(state);

        // ---------------------------------------------------------- Header chrome (fixed)
        using (var headerFill = new SolidBrush(Theme.PanelTop)) g.FillRectangle(headerFill, 1f, 1f, w - 2f, HeaderH - 1f);
        DrawHeader(g, w);
        using (var line = new Pen(Theme.Stroke, 1f)) g.DrawLine(line, 16f, HeaderH, w - 16f, HeaderH);

        // ---------------------------------------------------------- Footer chrome (fixed)
        using (var footerFill = new SolidBrush(Color.FromArgb(0x07, 0x0B, 0x15))) g.FillRectangle(footerFill, 1f, contentBottom, w - 2f, FooterH - 1f);
        using (var line = new Pen(Theme.Stroke, 1f)) g.DrawLine(line, 16f, contentBottom, w - 16f, contentBottom);
        var footFont = Theme.Ui(9.4f);
            Theme.Text(g, $"Key-View v{AppInfo.Version} · MIT License · © 2026 Ionity Global (Pty) Ltd", footFont, Theme.Dim, 18f, contentBottom + 12f);
        var linkFont = Theme.Ui(9.6f, FontStyle.Bold);
        {
            const string link = "key-scan.ionity.co.za";
            float lw = Theme.Measure(g, link, linkFont);
            float lx = w - 18f - lw;
            bool hot = _hoverKind == HitKind.FooterLink;
            Theme.Text(g, link, linkFont, hot ? Color.White : Theme.Cyan, lx, contentBottom + 12f);
            _hits.Add(new Hit(new RectangleF(lx - 6f, contentBottom + 6f, lw + 12f, FooterH - 10f), HitKind.FooterLink, 0));
        }

        // Outer border on top
        Theme.DrawRoundOutline(g, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 20f, Theme.Stroke, 1f);
    }

    // ------------------------------------------------------------------ Sections

    private void DrawHero(Graphics g, float w, ref float y, float cardX, float cardW)
    {
        var hero = new RectangleF(cardX, y, cardW, 112f);
        Theme.FillRoundGradient(g, hero, 16f, Color.FromArgb(0x11, 0x1A, 0x30), Color.FromArgb(0x0B, 0x12, 0x24), Theme.Stroke, 1f);

        // Decorative orbit arcs (clipped to the card)
        var clip = g.Save();
        using (var heroPath = Theme.RoundRect(hero, 16f)) g.SetClip(heroPath, CombineMode.Intersect);
        using (var deco = new Pen(Color.FromArgb(26, 0x00, 0xD2, 0xFF), 1.2f))
        {
            g.DrawEllipse(deco, hero.Right - 86f, hero.Y - 34f, 120f, 120f);
            g.DrawEllipse(deco, hero.Right - 54f, hero.Y + 0f, 62f, 62f);
        }
        using (var decoDot = new SolidBrush(Color.FromArgb(120, 0x9B, 0x7B, 0xFF)))
            g.FillEllipse(decoDot, hero.Right - 24f, hero.Y + 19f, 5f, 5f);
        g.Restore(clip);

        // Ring gauge
        float rcx = hero.X + 58f, rcy = hero.Y + 56f;
        var ring = new RectangleF(rcx - 34f, rcy - 34f, 68f, 68f);
        using (var basePen = new Pen(Color.FromArgb(0x18, 0x28, 0x44), 5f)) g.DrawEllipse(basePen, ring);
        if (_report is not null)
        {
            using var gradBrush = new LinearGradientBrush(new RectangleF(ring.X - 1, ring.Y - 1, ring.Width + 2, ring.Height + 2), Theme.Blue, Theme.Cyan, 45f);
            using var pen = new Pen(gradBrush, 5f);
            g.DrawEllipse(pen, ring);
        }
        using (var disc = new SolidBrush(Color.FromArgb(0x0A, 0x11, 0x21))) g.FillEllipse(disc, ring.X + 6.5f, ring.Y + 6.5f, 55f, 55f);
        var countFont = Theme.Ui(26f, FontStyle.Bold);
        {
            string countText = _report is null ? "—" : _report.ActiveKeyCount.ToString();
            Theme.TextCentered(g, countText, countFont, Theme.Ink, new RectangleF(ring.X, ring.Y + 3f, ring.Width, 62f));
        }

        // Texts
        float tx = hero.X + 112f;
        float avail = hero.Right - 16f - tx;
        var eyebrow = Theme.Ui(10f, FontStyle.Bold);
            Theme.Spaced(g, "ACTIVE KEYS", eyebrow, Color.FromArgb(0x7F, 0xE3, 0xFF), tx, hero.Y + 16f, 1.7f);

        int activeKeys = _report?.ActiveKeyCount ?? 0;
        var big = Theme.Ui(21f, FontStyle.Bold);
        {
            string bigText = _report is null
                ? (_scanning ? "Scanning…" : "No data yet")
                : $"{activeKeys} active key{(activeKeys == 1 ? "" : "s")}";
            Theme.Text(g, Theme.Ellipsize(g, bigText, big, avail), big, Theme.Ink, tx, hero.Y + 33f);
        }

        int ai = _report?.AiKeyCount ?? 0;
        int actCli = _report?.ActiveConnectorCount ?? 0;
        int instCli = _report?.InstalledConnectorCount ?? 0;
        var sub = Theme.Ui(11.4f);
        {
            string subText = $"{ai} AI provider key{(ai == 1 ? "" : "s")} · {actCli} of {instCli} CLI connector{(instCli == 1 ? "" : "s")} active";
            Theme.Text(g, Theme.Ellipsize(g, subText, sub, avail), sub, Theme.Muted, tx, hero.Y + 63f);
        }
        var status = Theme.Ui(10f);
        {
            string statusText;
            Color statusColor;
            if (_scanning) { statusText = "Scanning local environment…"; statusColor = Theme.Cyan; }
            else if (_error is not null) { statusText = _error; statusColor = Theme.Pink; }
            else if (_report is not null) { statusText = $"Scanned {_report.ScannedAt:HH:mm:ss} · 100% local · values never shown"; statusColor = Theme.Dim; }
            else { statusText = "Waiting for first scan"; statusColor = Theme.Dim; }
            Theme.Text(g, Theme.Ellipsize(g, statusText, status, avail), status, statusColor, tx, hero.Y + 85f);
        }

        y += 112f + 18f;
    }

    private static void DrawSectionHeader(Graphics g, float w, ref float y, string title, string pillText, Color pillColor)
    {
        var titleFont = Theme.Ui(10f, FontStyle.Bold);
            Theme.Spaced(g, title, titleFont, Theme.Muted, PadX + 2f, y + 3f, 1.5f);
        var pillFont = Theme.Ui(9.4f, FontStyle.Bold);
        {
            float pw = Theme.Measure(g, pillText, pillFont) + 18f;
            var pr = new RectangleF(w - PadX - pw, y - 1f, pw, 21f);
            Theme.FillRound(g, pr, 10.5f, Color.FromArgb(0x11, 0x1E, 0x38), Color.FromArgb(0x22, 0x3D, 0x66), 1f);
            Theme.TextCentered(g, pillText, pillFont, pillColor, pr);
        }
        y += 27f;
    }

    private static void DrawEmpty(Graphics g, RectangleF rect, string message)
    {
        Theme.FillRound(g, rect, 11f, Theme.Card, Theme.Stroke, 1f);
        var f = Theme.Ui(11.4f);
        Theme.Text(g, message, f, Theme.Dim, rect.X + 14f, rect.Y + 17f);
    }

    private static void DrawRowBackground(Graphics g, RectangleF row, bool selected, bool hover)
    {
        if (selected) Theme.FillRound(g, row, 11f, Theme.RowSel, Theme.Alpha(Theme.Cyan, 130), 1f);
        else if (hover) Theme.FillRound(g, row, 11f, Theme.CardHi, Theme.StrokeHi, 1f);
        else Theme.FillRound(g, row, 11f, Theme.Card, Theme.Stroke, 1f);
    }

    private static void DrawKeyValue(Graphics g, float x, float y, float right, string label, string value, bool mono)
    {
        var labFont = Theme.Ui(10f);
        Theme.Text(g, label, labFont, Theme.Muted, x, y);
        var valFont = mono ? Theme.Mono(10.5f) : Theme.Ui(10.3f);
        float vx = x + 66f;
        Theme.Text(g, Theme.Ellipsize(g, value, valFont, right - vx), valFont, Theme.Ink, vx, y);
    }

    private static void DrawKeyDetail(Graphics g, KeyFinding k, RectangleF det)
    {
        Theme.FillRound(g, det, 11f, Color.FromArgb(0x0B, 0x13, 0x24), Color.FromArgb(0x1F, 0x3A, 0x62), 1f);
        float x = det.X + 14f, y = det.Y + 10f;
        var where = Theme.Ui(8.8f, FontStyle.Bold); Theme.Spaced(g, "WHERE", where, Theme.Cyan, x, y, 1.5f);
        y += 18f;
        DrawKeyValue(g, x, y, det.Right - 12f, "Location", k.Source, mono: true);
        y += 17f;
        DrawKeyValue(g, x, y, det.Right - 12f, "Scope", Theme.ScopeDescription(k.Scope), mono: false);
        y += 17f;
        var valueText = $"••••••••  {k.ValueLength} chars · fingerprint {k.Fingerprint}" + (k.Provider is null ? "" : $" · {k.Provider}");
        DrawKeyValue(g, x, y, det.Right - 12f, "Value", valueText, mono: false);
        y += 19f;
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Values are never shown, stored or transmitted.", note, Theme.Dim, x, y);
    }

    private static float DrawCliDetail(Graphics g, CliConnector c, RectangleF det, float width)
    {
        var labFont = Theme.Ui(10f);
        var valMono = Theme.Mono(10.2f);
        var valUi = Theme.Ui(10.2f);
        var note = Theme.Ui(10.2f);
        float x = det.X + 14f, right = det.X + width - 12f;
        float textX = x + 72f;
        float wrapWidth = right - textX;
        var detailLines = WrapLines(g, c.Detail, note, wrapWidth, 2);
        float height = 10f + 18f + 17f * 3f + 14f * detailLines.Count + 4f;
        if (height < 102f) height = 102f;

        Theme.FillRound(g, det, 11f, Color.FromArgb(0x0B, 0x13, 0x24), Color.FromArgb(0x1F, 0x3A, 0x62), 1f);
        float y = det.Y + 10f;
        var where = Theme.Ui(8.8f, FontStyle.Bold); Theme.Spaced(g, "WHERE", where, Theme.Cyan, x, y, 1.5f);
        y += 18f;

        Theme.Text(g, "Executable", labFont, Theme.Muted, x, y);
        Theme.Text(g, Theme.EllipsizePath(g, c.ExecutablePath ?? "—", valMono, wrapWidth), valMono, Theme.Ink, textX, y);
        y += 17f;

        Theme.Text(g, "Evidence", labFont, Theme.Muted, x, y);
        Theme.Text(g, Theme.EllipsizePath(g, c.ConfigPath ?? "—", valMono, wrapWidth), valMono, Theme.Ink, textX, y);
        y += 17f;

        Theme.Text(g, "Status", labFont, Theme.Muted, x, y);
        Theme.Text(g, Theme.Ellipsize(g, c.Status, valUi, wrapWidth), valUi, c.Active ? Theme.Green : Theme.Muted, textX, y);
        y += 18f;

        foreach (var line in detailLines)
        {
            Theme.Text(g, line, note, Theme.Dim, x, y);
            y += 14f;
        }
        return height;
    }

    private static List<string> WrapLines(Graphics g, string text, Font font, float maxWidth, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return lines;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int i = 0;
        while (i < words.Length && lines.Count < maxLines)
        {
            string line = words[i++];
            while (i < words.Length)
            {
                string cand = line + " " + words[i];
                if (Theme.Measure(g, cand, font) > maxWidth) break;
                line = cand;
                i++;
            }
            if (lines.Count == maxLines - 1 && i < words.Length)
                line = Theme.Ellipsize(g, line + " " + string.Join(" ", words[i..]), font, maxWidth);
            lines.Add(line);
        }
        return lines;
    }

    // ------------------------------------------------------------------ Header

    private void DrawHeader(Graphics g, float w)
    {
        if (_orbMark is not null) g.DrawImage(_orbMark, 18f, 21f, 36f, 36f);
        else if (_nodeMark is not null) g.DrawImage(_nodeMark, 18f, 21f, 36f, 36f);

        var title = Theme.Ui(19f, FontStyle.Bold); Theme.Text(g, "Key-View", title, Theme.Ink, 64f, 17f);
        var sub = Theme.Ui(10.8f); Theme.Text(g, "by Ionity Global", sub, Theme.Muted, 64.5f, 43f);

        // Refresh button
        float rcx = w - 66f, rcy = 38f;
        bool refreshHot = _hoverKind == HitKind.Refresh;
        Theme.FillRound(g, new RectangleF(rcx - 14f, rcy - 14f, 28f, 28f), 14f, refreshHot ? Theme.CardHi : Theme.Card, refreshHot ? Theme.StrokeHi : Theme.Stroke, 1f);
        using (var ip = new Pen(_scanning ? Theme.Cyan : (refreshHot ? Color.White : Theme.Ink), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawArc(ip, rcx - 5.6f, rcy - 5.6f, 11.2f, 11.2f, -70f, 290f);
            float ax = rcx + 3.6f, ay = rcy - 3.8f;
            using var arrow = new SolidBrush(_scanning ? Theme.Cyan : (refreshHot ? Color.White : Theme.Ink));
            g.FillPolygon(arrow, new[] { new PointF(ax + 2.6f, ay + 0.6f), new PointF(ax - 2.2f, ay + 2.4f), new PointF(ax + 1.6f, ay - 3.0f) });
        }
        _hits.Add(new Hit(new RectangleF(rcx - 16f, rcy - 16f, 32f, 32f), HitKind.Refresh, 0));

        // Close button
        float xcx = w - 30f, xcy = 38f;
        bool closeHot = _hoverKind == HitKind.Close;
        Theme.FillRound(g, new RectangleF(xcx - 14f, xcy - 14f, 28f, 28f), 14f, closeHot ? Theme.CardHi : Theme.Card, closeHot ? Theme.StrokeHi : Theme.Stroke, 1f);
        using (var xp = new Pen(closeHot ? Color.White : Theme.Ink, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(xp, xcx - 4.2f, xcy - 4.2f, xcx + 4.2f, xcy + 4.2f);
            g.DrawLine(xp, xcx + 4.2f, xcy - 4.2f, xcx - 4.2f, xcy + 4.2f);
        }
        _hits.Add(new Hit(new RectangleF(xcx - 16f, xcy - 16f, 32f, 32f), HitKind.Close, 0));
    }
}
