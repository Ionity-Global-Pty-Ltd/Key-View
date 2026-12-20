using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace KeyView.App.UI;

/// <summary>About card: product metadata, privacy promise, links to the site, repo, certificate and licence.</summary>
internal sealed class AboutForm : Form
{
    private const float LogicalW = 440f;
    private const float LogicalH = 452f;

    private enum HitKind { None, Link, Close }

    private readonly record struct Hit(RectangleF Rect, HitKind Kind, string? Url);

    private readonly Image? _orbMark;
    private readonly List<Hit> _hits = new();
    private int _hover = -1;

    private static readonly (string Label, string Url)[] Links =
    {
        ("key-scan.ionity.co.za", AppInfo.SiteUrl),
        ("GitHub repository", AppInfo.RepoUrl),
        ("Open Source Certificate", AppInfo.CertificateUrl),
        ("MIT License", AppInfo.LicenseUrl),
    };

    public AboutForm()
    {
        Text = "About Key-View";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _orbMark = BrandAssets.Load(AppInfo.OrbResource);
        ApplyScale();
    }

    private float UiScale => DeviceDpi / 96f;

    private void ApplyScale()
    {
        float s = UiScale;
        int w = (int)Math.Round(LogicalW * s), h = (int)Math.Round(LogicalH * s);
        ClientSize = new Size(w, h);
        using var path = Theme.RoundRect(new RectangleF(0, 0, w, h), 20f * s);
        Region = new Region(path);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyScale();
        Invalidate();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _orbMark?.Dispose();
        base.OnFormClosed(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        float s = UiScale;
        var p = new PointF(e.X / s, e.Y / s);
        int hover = -1;
        for (int i = 0; i < _hits.Count; i++)
            if (_hits[i].Rect.Contains(p)) { hover = i; break; }
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        float s = UiScale;
        var p = new PointF(e.X / s, e.Y / s);
        for (int i = 0; i < _hits.Count; i++)
        {
            if (!_hits[i].Rect.Contains(p)) continue;
            var h = _hits[i];
            if (h.Kind == HitKind.Close) Close();
            else if (h.Kind == HitKind.Link && h.Url is not null) BrandAssets.OpenUrl(h.Url);
            return;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        float s = UiScale, w = LogicalW, h = LogicalH;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Bg);
        g.ScaleTransform(s, s);
        _hits.Clear();

        using (var bodyPath = Theme.RoundRect(new RectangleF(0, 0, w, h), 20f))
        using (var bodyBrush = new LinearGradientBrush(new RectangleF(0, 0, w, h), Theme.PanelTop, Theme.PanelBottom, 90f))
            g.FillPath(bodyBrush, bodyPath);

        // Header
        if (_orbMark is not null) g.DrawImage(_orbMark, 24f, 22f, 52f, 52f);
        var title = Theme.Ui(22f, FontStyle.Bold); Theme.Text(g, "Key-View", title, Theme.Ink, 90f, 22f);
        var sub = Theme.Ui(11.4f); Theme.Text(g, "by Ionity Global", sub, Theme.Muted, 91f, 51f);

        var pillFont = Theme.Ui(9.5f, FontStyle.Bold);
        {
            string pill = $"v{AppInfo.Version} · MIT";
            float pw = Theme.Measure(g, pill, pillFont) + 20f;
            var pr = new RectangleF(w - 24f - pw, 32f, pw, 22f);
            Theme.FillRound(g, pr, 11f, Color.FromArgb(0x11, 0x1E, 0x38), Color.FromArgb(0x22, 0x3D, 0x66), 1f);
            Theme.TextCentered(g, pill, pillFont, Theme.Cyan, pr);
        }
        using (var line = new Pen(Theme.Stroke, 1f)) g.DrawLine(line, 22f, 88f, w - 22f, 88f);

        // Description
        const string description = "A floating KEYS orb for your Windows desktop that shows how many API, AI and token environment keys are active — and which CLI connectors are connected on your machine. Click any row to see where it lives.";
        var descFont = Theme.Ui(12.6f);
        {
            float y = 102f;
            foreach (var line in WrapLines(g, description, descFont, w - 48f))
            {
                Theme.Text(g, line, descFont, Color.FromArgb(0xD5, 0xE1, 0xF5), 24f, y);
                y += 18f;
            }
        }

        // Feature bullets
        var bullets = new (string Text, Color Dot)[]
        {
            ("Smart detection: env keys, AI keys, SSH keys, certificates & .env files", Theme.Cyan),
            ("100% local — values are never shown, stored or transmitted", Theme.Green),
            ("CLI connectors detected offline — no commands are executed", Theme.Violet),
            ($"Open source under the MIT License · {AppInfo.Codename}", Theme.Amber),
        };
        float by = 190f;
        var bf = Theme.Ui(11.6f);
        {
            foreach (var (text, dot) in bullets)
            {
                using var db = new SolidBrush(dot);
                g.FillEllipse(db, 28f, by + 4f, 6f, 6f);
                Theme.Text(g, text, bf, Theme.Muted, 44f, by);
                by += 25f;
            }
        }

        // Links grid
        var linksLabel = Theme.Ui(9.4f, FontStyle.Bold);
            Theme.Spaced(g, "LINKS", linksLabel, Theme.Muted, 26f, 302f, 1.5f);
        float gap = 8f;
        float bw = (w - 48f - gap) / 2f;
        float bh = 30f;
        var lf = Theme.Ui(10.6f, FontStyle.Bold);
        for (int i = 0; i < Links.Length; i++)
        {
            int col = i % 2, row = i / 2;
            var rect = new RectangleF(24f + col * (bw + gap), 322f + row * (bh + gap), bw, bh);
            int hitIndex = _hits.Count;
            bool hot = _hover == hitIndex;
            Theme.FillRound(g, rect, 9f, hot ? Theme.RowSel : Theme.Card, hot ? Theme.Alpha(Theme.Cyan, 150) : Theme.Stroke, 1f);
            Theme.TextCentered(g, Links[i].Label, lf, hot ? Color.White : Theme.Cyan, rect);
            _hits.Add(new Hit(rect, HitKind.Link, Links[i].Url));
        }

        // Footer + close
        var foot = Theme.Ui(9.4f);
            Theme.Text(g, "© 2018–2026 Antwerp Designs | Ionity Global (Pty) Ltd", foot, Theme.Dim, 24f, 414f);
        var closeRect = new RectangleF(w - 24f - 78f, 406f, 78f, 30f);
        bool closeHot = _hover == _hits.Count;
        Theme.FillRound(g, closeRect, 15f, closeHot ? Theme.RowSel : Theme.Card, closeHot ? Theme.Alpha(Theme.Cyan, 150) : Theme.Stroke, 1f);
        var cf = Theme.Ui(10.6f, FontStyle.Bold); Theme.TextCentered(g, "Close", cf, Theme.Ink, closeRect);
        _hits.Add(new Hit(closeRect, HitKind.Close, null));

        Theme.DrawRoundOutline(g, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 20f, Theme.Stroke, 1f);
    }

    private static List<string> WrapLines(Graphics g, string text, Font font, float maxWidth)
    {
        var lines = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string line = "";
        foreach (var wd in words)
        {
            var cand = line.Length == 0 ? wd : line + " " + wd;
            if (Theme.Measure(g, cand, font) <= maxWidth) { line = cand; continue; }
            if (line.Length > 0) lines.Add(line);
            line = wd;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }
}
