using System.Drawing.Drawing2D;
using System.Drawing.Text;
using KeyView.Core.Models;

namespace KeyView.App.UI;

/// <summary>
/// The Key-View panel: hero summary, smart-detected credentials with a type/category dropdown filter
/// (environment keys, AI keys, SSH keys, certificates, .env files, cloud/dev/pay/msg/db) and CLI connectors.
/// Single custom-painted surface for a crisp, flicker-free dark UI.
/// </summary>
internal sealed class PanelForm : Form
{
    private const float LogicalW = 458f;
    private const float MaxLogicalH = 700f;
    private const float HeaderH = 78f;
    private const float FooterH = 36f;
    private const float PadX = 18f;
    private const float ContentTop = HeaderH;
    private const float Gap = 7f;

    private enum HitKind { None, Refresh, Close, ItemRow, CliRow, FooterLink, FilterButton, FilterOption }
    private enum ItemKind { EnvKey, SshKey, Certificate, EnvFile, Service, AiTool }
    private enum KeyFilter { All, Environments, Ai, Ssh, Certificates, EnvFiles, Localhost, AiFootprint, Cloud, DevOps, Payments, Messaging, Database }

    private static readonly (KeyFilter Filter, string Label)[] Filters =
    {
        (KeyFilter.All, "All types"),
        (KeyFilter.Environments, "Environments"),
        (KeyFilter.Ai, "AI keys"),
        (KeyFilter.Ssh, "SSH keys"),
        (KeyFilter.Certificates, "Certificates"),
        (KeyFilter.EnvFiles, "Env files"),
        (KeyFilter.Localhost, "Localhost services"),
        (KeyFilter.AiFootprint, "AI footprint (Shadow AI)"),
        (KeyFilter.Cloud, "Cloud"),
        (KeyFilter.DevOps, "DevOps & tools"),
        (KeyFilter.Payments, "Payments"),
        (KeyFilter.Messaging, "Messaging"),
        (KeyFilter.Database, "Database"),
    };

    private sealed record Item(
        ItemKind Kind, int SourceIndex, string Title, string Subtitle,
        string ChipA, string ChipB, Color Color, Color ChipAColor, Color ChipBColor);

    private readonly record struct Hit(RectangleF Rect, HitKind Kind, int Index);

    private readonly Image? _nodeMark;
    private readonly Image? _orbMark;
    private readonly ToolTip _tip = new();
    private readonly List<Hit> _hits = new();

    private ScanReport? _report;
    private bool _scanning;
    private string? _error;
    private KeyFilter _filter = KeyFilter.All;
    private bool _filterOpen;
    private float _filterAnchorY = ContentTop + 150f;
    private int _selItem = -1;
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
        _selItem = -1;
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
    public void SetSelection(int itemIndex, int cliIndex)
    {
        _selItem = itemIndex;
        _selCli = cliIndex;
        Invalidate();
    }

    /// <summary>Used by the offline preview renderer to open the filter dropdown.</summary>
    public void SetFilterForPreview(KeyFilterName filter, bool openMenu)
    {
        _filter = filter switch
        {
            KeyFilterName.Environments => KeyFilter.Environments,
            KeyFilterName.Ai => KeyFilter.Ai,
            KeyFilterName.Ssh => KeyFilter.Ssh,
            KeyFilterName.Certificates => KeyFilter.Certificates,
            KeyFilterName.EnvFiles => KeyFilter.EnvFiles,
            KeyFilterName.AiFootprint => KeyFilter.AiFootprint,
            _ => KeyFilter.All,
        };
        _filterOpen = openMenu;
        _selItem = -1;
        Invalidate();
    }

    public enum KeyFilterName { All, Environments, Ai, Ssh, Certificates, EnvFiles, AiFootprint }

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
            bool isRow = hit.Kind is HitKind.ItemRow or HitKind.CliRow;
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
        if (_filterOpen) { _filterOpen = false; Invalidate(); return; }
        if (_maxScroll <= 0) return;
        _scroll = Math.Clamp(_scroll - e.Delta * 0.55f, 0, Math.Max(0, _maxScroll));
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        var p = Logical(e.Location);
        var hit = HitAt(p);
        if (hit is not { } h)
        {
            if (_filterOpen) { _filterOpen = false; Invalidate(); }
            return;
        }
        switch (h.Kind)
        {
            case HitKind.Refresh:
                _filterOpen = false;
                RescanRequested?.Invoke(this, EventArgs.Empty);
                break;
            case HitKind.Close:
                Hide();
                break;
            case HitKind.FilterButton:
                _filterOpen = !_filterOpen;
                _hoverKind = HitKind.None;
                _hoverIndex = -1;
                Invalidate();
                break;
            case HitKind.FilterOption:
                if (h.Index >= 0 && h.Index < Filters.Length)
                {
                    _filter = Filters[h.Index].Filter;
                    _selItem = -1;
                    _scroll = Math.Min(_scroll, 0);
                }
                _filterOpen = false;
                Invalidate();
                break;
            case HitKind.ItemRow:
                _selItem = _selItem == h.Index ? -1 : h.Index;
                Invalidate();
                break;
            case HitKind.CliRow:
                _filterOpen = false;
                _selCli = _selCli == h.Index ? -1 : h.Index;
                Invalidate();
                break;
            case HitKind.FooterLink:
                BrandAssets.OpenUrl(AppInfo.SiteUrl);
                break;
        }
    }

    // ------------------------------------------------------------------ Filtering

    private static bool MatchesKey(KeyFilter filter, KeyCategory category) => filter switch
    {
        KeyFilter.All => true,
        KeyFilter.Environments => true,
        KeyFilter.Ai => category == KeyCategory.Ai,
        KeyFilter.Cloud => category == KeyCategory.Cloud,
        KeyFilter.DevOps => category == KeyCategory.DevOps,
        KeyFilter.Payments => category == KeyCategory.Payments,
        KeyFilter.Messaging => category == KeyCategory.Messaging,
        KeyFilter.Database => category == KeyCategory.Database,
        _ => false,
    };

    private static int CountFor(ScanReport? r, KeyFilter f)
    {
        if (r is null) return 0;
        return f switch
        {
            KeyFilter.All => r.TotalCredentialCount,
            KeyFilter.Environments => r.Keys.Count,
            KeyFilter.Ai => r.Keys.Count(k => k.Category == KeyCategory.Ai),
            KeyFilter.Ssh => r.SshKeys.Count,
            KeyFilter.Certificates => r.Certificates.Count,
            KeyFilter.EnvFiles => r.EnvironmentFiles.Count,
            KeyFilter.Localhost => r.Services.Count,
            KeyFilter.AiFootprint => r.AiTools.Count(t => t.Present),
            KeyFilter.Cloud => r.Keys.Count(k => k.Category == KeyCategory.Cloud),
            KeyFilter.DevOps => r.Keys.Count(k => k.Category == KeyCategory.DevOps),
            KeyFilter.Payments => r.Keys.Count(k => k.Category == KeyCategory.Payments),
            KeyFilter.Messaging => r.Keys.Count(k => k.Category == KeyCategory.Messaging),
            KeyFilter.Database => r.Keys.Count(k => k.Category == KeyCategory.Database),
            _ => 0,
        };
    }

    private static Color FilterColor(KeyFilter f) => f switch
    {
        KeyFilter.All => Theme.Cyan,
        KeyFilter.Environments => Color.FromArgb(0x9F, 0xB3, 0xD1),
        KeyFilter.Ai => Theme.Cyan,
        KeyFilter.Ssh => Theme.SshColor,
        KeyFilter.Certificates => Theme.CertColor,
        KeyFilter.EnvFiles => Theme.EnvFileColor,
        KeyFilter.Localhost => Theme.Green,
        KeyFilter.AiFootprint => Theme.Violet,
        KeyFilter.Cloud => Theme.CategoryColor(KeyCategory.Cloud),
        KeyFilter.DevOps => Theme.CategoryColor(KeyCategory.DevOps),
        KeyFilter.Payments => Theme.CategoryColor(KeyCategory.Payments),
        KeyFilter.Messaging => Theme.CategoryColor(KeyCategory.Messaging),
        KeyFilter.Database => Theme.CategoryColor(KeyCategory.Database),
        _ => Theme.Muted,
    };

    private static string FilterLabel(KeyFilter f)
    {
        foreach (var x in Filters) if (x.Filter == f) return x.Label;
        return "All types";
    }

    private List<Item> BuildItems(ScanReport? r)
    {
        var list = new List<Item>();
        if (r is null) return list;

        for (int i = 0; i < r.Keys.Count; i++)
        {
            var k = r.Keys[i];
            if (!MatchesKey(_filter, k.Category)) continue;
            var sub = k.Provider ?? (k.Category == KeyCategory.Environment ? "Environment variable" : Theme.CategoryLabel(k.Category));
            var color = Theme.CategoryColor(k.Category);
            list.Add(new Item(ItemKind.EnvKey, i, k.Name, sub, Theme.ScopeLabel(k.Scope), Theme.CategoryLabel(k.Category), color, Theme.Muted, color));
        }

        if (_filter is KeyFilter.All or KeyFilter.Ssh)
        {
            for (int i = 0; i < r.SshKeys.Count; i++)
            {
                var s = r.SshKeys[i];
                var sub = s.Comment is null ? s.Algorithm : $"{s.Algorithm} · {s.Comment}";
                var chipA = s.HasPrivateKey ? "PRIVATE" : "PUBLIC";
                list.Add(new Item(ItemKind.SshKey, i, s.Name, sub, chipA, "SSH", Theme.SshColor, Theme.Muted, Theme.SshColor));
            }
        }

        if (_filter is KeyFilter.All or KeyFilter.Certificates)
        {
            for (int i = 0; i < r.Certificates.Count; i++)
            {
                var c = r.Certificates[i];
                string sub;
                if (c.Format == "PKCS#12") sub = "PKCS#12 container · not unlocked";
                else if (c.IsExpired) sub = $"EXPIRED · {ShortIssuer(c.Issuer)}";
                else sub = $"{c.DaysRemaining ?? 0} days left · {ShortIssuer(c.Issuer)}";
                var chipA = c.IsExpired ? "EXPIRED" : "VALID";
                var chipAColor = c.IsExpired ? Theme.Pink : Theme.Green;
                list.Add(new Item(ItemKind.Certificate, i, c.Name, sub, chipA, "CERT", Theme.CertColor, chipAColor, Theme.CertColor));
            }
        }

        if (_filter is KeyFilter.All or KeyFilter.EnvFiles)
        {
            for (int i = 0; i < r.EnvironmentFiles.Count; i++)
            {
                var e = r.EnvironmentFiles[i];
                var dir = e.Directory;
                list.Add(new Item(ItemKind.EnvFile, i, e.Name, dir, $"{e.VariableCount} VARS", "ENV FILE", Theme.EnvFileColor, Theme.Muted, Theme.EnvFileColor));
            }
        }

        if (_filter is KeyFilter.All or KeyFilter.Localhost)
        {
            for (int i = 0; i < r.Services.Count; i++)
            {
                var s = r.Services[i];
                var col = s.IsLoopbackOnly ? Theme.EnvFileColor : Theme.Amber;
                var title = (s.IsLoopbackOnly ? "localhost:" : "*:") + s.Port;
                var sub = $"{s.Service} · {s.Addresses}";
                var chipA = s.IsLoopbackOnly ? "LOCALHOST" : "EXPOSED";
                var chipB = s.HttpLikely ? "HTTP" : "TCP";
                list.Add(new Item(ItemKind.Service, i, title, sub, chipA, chipB, col, s.IsLoopbackOnly ? Theme.Muted : Theme.Amber, col));
            }
        }

        if (_filter == KeyFilter.AiFootprint)
        {
            for (int i = 0; i < r.AiTools.Count; i++)
            {
                var t = r.AiTools[i];
                if (!t.Present) continue;
                var cat = t.Category switch
                {
                    "Assistant CLI" => "CLI",
                    "IDE / Agent" => "IDE",
                    "Local runtime" => "RUNTIME",
                    "Provider key" => "AI KEY",
                    "AI service" => "SERVICE",
                    _ => "AI",
                };
                var col = t.Category switch
                {
                    "Provider key" => Theme.Cyan,
                    "Local runtime" => Theme.Green,
                    "AI service" => Color.FromArgb(0x38, 0xBD, 0xF8),
                    "IDE / Agent" => Theme.Pink,
                    _ => Theme.Violet,
                };
                var chipB = t.Running ? "RUNNING" : "PRESENT";
                list.Add(new Item(ItemKind.AiTool, i, t.Name, t.Detail, cat, chipB, col, col, t.Running ? Theme.Green : Theme.Muted));
            }
        }

        return list;
    }

    private static string ShortIssuer(string issuer)
    {
        if (string.IsNullOrWhiteSpace(issuer)) return "Unknown issuer";
        var m = System.Text.RegularExpressions.Regex.Match(issuer, @"CN=([^,]+)");
        return m.Success ? m.Groups[1].Value.Trim() : issuer;
    }

    private static string EmptyMessage(KeyFilter f, bool scanning) => scanning
        ? "Scanning environment…"
        : f switch
        {
            KeyFilter.Ssh => "No SSH keys found in ~/.ssh.",
            KeyFilter.Certificates => "No certificates found in your store or common folders.",
            KeyFilter.EnvFiles => "No .env files found in common project folders.",
            KeyFilter.Localhost => "No listening localhost services found.",
            KeyFilter.AiFootprint => "No AI tools, runtimes or provider keys detected.",
            KeyFilter.Ai => "No AI provider keys found in your environment.",
            KeyFilter.All or KeyFilter.Environments => "No active keys found in your environment.",
            _ => $"No {FilterLabel(f).ToLowerInvariant()} keys found in your environment.",
        };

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

        // ---------------------------------------------------------- Smart keys section
        var items = BuildItems(_report);
        _filterAnchorY = y;
        DrawKeysSectionHeader(g, w, ref y, items.Count);

        if (items.Count == 0)
        {
            DrawEmpty(g, new RectangleF(cardX, y, cardW, 48f), EmptyMessage(_filter, _scanning));
            y += 48f + 14f;
        }
        else
        {
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                bool sel = _selItem == i;
                bool hov = _hoverKind == HitKind.ItemRow && _hoverIndex == i;
                var row = new RectangleF(cardX, y, cardW, 46f);
                DrawRowBackground(g, row, sel, hov);

                using (var glow = new SolidBrush(Theme.Alpha(it.Color, 40))) g.FillEllipse(glow, row.X + 10.5f, row.Y + 16.5f, 13f, 13f);
                using (var dot = new SolidBrush(it.Color)) g.FillEllipse(dot, row.X + 13f, row.Y + 19f, 8f, 8f);

                var chipFont = Theme.Ui(8.8f, FontStyle.Bold);
                float chipBw = Theme.Measure(g, it.ChipB, chipFont) + 14f;
                float chipAw = Theme.Measure(g, it.ChipA, chipFont) + 14f;
                var chipBRect = new RectangleF(row.Right - 10f - chipBw, row.Y + 14f, chipBw, 18f);
                Theme.FillRound(g, chipBRect, 9f, Theme.Alpha(it.ChipBColor, 24), Theme.Alpha(it.ChipBColor, 90), 1f);
                Theme.TextCentered(g, it.ChipB, chipFont, it.ChipBColor, chipBRect);
                var chipARect = new RectangleF(chipBRect.X - 6f - chipAw, row.Y + 14f, chipAw, 18f);
                Theme.FillRound(g, chipARect, 9f, Color.FromArgb(0x0C, 0x14, 0x26), Theme.Stroke, 1f);
                Theme.TextCentered(g, it.ChipA, chipFont, it.ChipAColor, chipARect);

                float textX = row.X + 30f;
                float textMax = chipARect.X - 8f - textX;
                var titleFont = it.Kind == ItemKind.Certificate ? Theme.Ui(12.4f, FontStyle.Bold) : Theme.Mono(12.0f, FontStyle.Bold);
                var subFont = Theme.Ui(10.4f);
                Theme.Text(g, Theme.Ellipsize(g, it.Title, titleFont, Math.Max(48f, textMax)), titleFont, Theme.Ink, textX, row.Y + 7.5f);
                var subText = it.Kind == ItemKind.EnvFile ? Theme.EllipsizePath(g, it.Subtitle, subFont, Math.Max(48f, textMax)) : Theme.Ellipsize(g, it.Subtitle, subFont, Math.Max(48f, textMax));
                Theme.Text(g, subText, subFont, Theme.Muted, textX, row.Y + 24.5f);

                _hits.Add(new Hit(row, HitKind.ItemRow, i));
                y += 46f + Gap;

                if (sel && _report is not null)
                {
                    float dh = DrawItemDetail(g, it, _report, cardX + 2f, y, cardW - 4f);
                    y += dh + Gap + 3f;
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

        // ---------------------------------------------------------- Posture & fixes
        var posture = _report?.Posture;
        DrawSectionHeader(g, w, ref y, "POSTURE & FIXES", posture is null ? "—" : $"{posture.Score}/100 · GRADE {posture.Grade}", posture is null ? Theme.Muted : GradeColor(posture.Grade));
        if (posture is null)
        {
            DrawEmpty(g, new RectangleF(cardX, y, cardW, 48f), _scanning ? "Scoring posture…" : "No posture score yet.");
            y += 48f + 12f;
        }
        else
        {
            var pcard = new RectangleF(cardX, y, cardW, 58f);
            Theme.FillRoundGradient(g, pcard, 13f, Color.FromArgb(0x11, 0x1A, 0x30), Color.FromArgb(0x0B, 0x12, 0x24), Theme.Stroke, 1f);
            var gcol = GradeColor(posture.Grade);
            float gcx = pcard.X + 34f, gcy = pcard.Y + 29f;
            using (var gb = new SolidBrush(Theme.Alpha(gcol, 34))) g.FillEllipse(gb, gcx - 21f, gcy - 21f, 42f, 42f);
            using (var gp = new Pen(gcol, 2.4f)) g.DrawEllipse(gp, gcx - 21f, gcy - 21f, 42f, 42f);
            var gradeFont = Theme.Ui(20f, FontStyle.Bold);
            Theme.TextCentered(g, posture.Grade, gradeFont, gcol, new RectangleF(gcx - 21f, gcy - 21f, 42f, 42f));
            var headFont = Theme.Ui(12.2f, FontStyle.Bold);
            Theme.Text(g, $"{posture.Score}/100 · {posture.Headline}", headFont, Theme.Ink, pcard.X + 66f, pcard.Y + 11f);
            var subFont = Theme.Ui(10.2f);
            string psub = posture.Findings.Count == 0 ? "No risks found — clean machine." : $"{posture.Findings.Count} finding(s) · {posture.Recommendations.Count} recommended fix(es)";
            Theme.Text(g, Theme.Ellipsize(g, psub, subFont, pcard.Right - 14f - (pcard.X + 66f)), subFont, Theme.Muted, pcard.X + 66f, pcard.Y + 32f);
            y += 58f + 7f;

            int shown = 0;
            foreach (var pf in posture.Findings)
            {
                if (shown >= 4) break;
                shown++;
                var row = new RectangleF(cardX, y, cardW, 43f);
                Theme.FillRound(g, row, 11f, Theme.Card, Theme.Stroke, 1f);
                var sevCol = pf.Severity == "high" ? Theme.Pink : pf.Severity == "medium" ? Theme.Amber : Theme.Cyan;
                using (var db = new SolidBrush(sevCol)) g.FillEllipse(db, row.X + 13f, row.Y + 17.5f, 8f, 8f);
                var df = Theme.Ui(8.8f, FontStyle.Bold);
                {
                    string ded = pf.Deduction > 0 ? $"-{pf.Deduction}" : "INFO";
                    float dw = Theme.Measure(g, ded, df) + 14f;
                    var dr = new RectangleF(row.Right - 10f - dw, row.Y + 12.5f, dw, 18f);
                    Theme.FillRound(g, dr, 9f, Theme.Alpha(sevCol, 24), Theme.Alpha(sevCol, 90), 1f);
                    Theme.TextCentered(g, ded, df, sevCol, dr);
                    float tx2 = row.X + 30f, maxW = dr.X - 8f - tx2;
                    var tf = Theme.Ui(11.3f, FontStyle.Bold);
                    var sf = Theme.Ui(10.0f);
                    Theme.Text(g, Theme.Ellipsize(g, pf.Title, tf, maxW), tf, Theme.Ink, tx2, row.Y + 6f);
                    Theme.Text(g, Theme.Ellipsize(g, pf.Detail, sf, maxW), sf, Theme.Muted, tx2, row.Y + 22f);
                }
                y += 43f + 6f;
            }
            int fixesShown = 0;
            foreach (var fix in posture.Recommendations)
            {
                if (fixesShown >= 2) break;
                fixesShown++;
                var row = new RectangleF(cardX, y, cardW, 30f);
                Theme.FillRound(g, row, 9f, Color.FromArgb(0x0D, 0x1A, 0x2C), Theme.Alpha(Theme.Cyan, 50), 1f);
                var ff = Theme.Ui(8.8f, FontStyle.Bold);
                {
                    var fr = new RectangleF(row.X + 8f, row.Y + 6.5f, 30f, 17f);
                    Theme.FillRound(g, fr, 8.5f, Theme.Alpha(Theme.Cyan, 26), Theme.Alpha(Theme.Cyan, 90), 1f);
                    Theme.TextCentered(g, "FIX", ff, Theme.Cyan, fr);
                }
                var fixFont = Theme.Ui(10.2f);
                Theme.Text(g, Theme.Ellipsize(g, fix, fixFont, row.Width - 50f), fixFont, Color.FromArgb(0xC3, 0xD2, 0xE9), row.X + 44f, row.Y + 8f);
                y += 30f + 5f;
            }
            y += 8f;
        }

        // ---------------------------------------------------------- AI footprint (Shadow AI)
        var aiPresent = new List<AiToolFinding>();
        if (_report is not null) foreach (var t in _report.AiTools) if (t.Present) aiPresent.Add(t);
        if (aiPresent.Count > 0)
        {
            DrawSectionHeader(g, w, ref y, "AI FOOTPRINT · SHADOW AI", $"{aiPresent.Count} FOUND", Theme.Violet);
            foreach (var t in aiPresent)
            {
                var row = new RectangleF(cardX, y, cardW, 43f);
                Theme.FillRound(g, row, 11f, Theme.Card, Theme.Stroke, 1f);
                var col = t.Category == "Provider key" ? Theme.Cyan : t.Category == "Local runtime" ? Theme.Green : t.Category == "AI service" ? Color.FromArgb(0x38, 0xBD, 0xF8) : t.Category == "IDE / Agent" ? Theme.Pink : Theme.Violet;
                using (var db = new SolidBrush(col)) g.FillEllipse(db, row.X + 13f, row.Y + 17.5f, 8f, 8f);
                string cat = t.Category switch
                {
                    "Assistant CLI" => "CLI",
                    "IDE / Agent" => "IDE",
                    "Local runtime" => "RUNTIME",
                    "Provider key" => "AI KEY",
                    "AI service" => "SERVICE",
                    _ => "AI",
                };
                var cf = Theme.Ui(8.8f, FontStyle.Bold);
                {
                    string stLabel = t.Running ? "RUNNING" : "PRESENT";
                    Color stCol = t.Running ? Theme.Green : Theme.Muted;
                    float sw = Theme.Measure(g, stLabel, cf) + 14f;
                    var sr = new RectangleF(row.Right - 10f - sw, row.Y + 12.5f, sw, 18f);
                    Theme.FillRound(g, sr, 9f, Theme.Alpha(stCol, 24), Theme.Alpha(stCol, 90), 1f);
                    Theme.TextCentered(g, stLabel, cf, stCol, sr);
                    float cw = Theme.Measure(g, cat, cf) + 14f;
                    var cr = new RectangleF(sr.X - 6f - cw, row.Y + 12.5f, cw, 18f);
                    Theme.FillRound(g, cr, 9f, Theme.Alpha(col, 24), Theme.Alpha(col, 90), 1f);
                    Theme.TextCentered(g, cat, cf, col, cr);
                    float tx2 = row.X + 30f, maxW = cr.X - 8f - tx2;
                    var tf = Theme.Ui(11.3f, FontStyle.Bold);
                    var sf = Theme.Ui(10.0f);
                    Theme.Text(g, Theme.Ellipsize(g, t.Name, tf, maxW), tf, Theme.Ink, tx2, row.Y + 6f);
                    Theme.Text(g, Theme.Ellipsize(g, t.Detail, sf, maxW), sf, Theme.Muted, tx2, row.Y + 22f);
                }
                y += 43f + 6f;
            }
            y += 8f;
        }

        // ---------------------------------------------------------- Activity log
        var events = _report?.ActivityLog ?? Array.Empty<ActivityEvent>();
        DrawSectionHeader(g, w, ref y, "ACTIVITY LOG", events.Count == 0 ? "EMPTY" : $"{events.Count} RECENT · PERSISTED", Theme.Cyan);
        if (events.Count == 0)
        {
            DrawEmpty(g, new RectangleF(cardX, y, cardW, 48f), _scanning ? "Building activity log…" : "No activity yet — the first scan fills the log.");
            y += 48f + 12f;
        }
        else
        {
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                var row = new RectangleF(cardX, y, cardW, 44f);
                Theme.FillRound(g, row, 11f, Theme.Card, Theme.Stroke, 1f);
                var col = EventColor(ev.Kind, ev.Active);
                using (var glow = new SolidBrush(Theme.Alpha(col, 40))) g.FillEllipse(glow, row.X + 10.5f, row.Y + 15.5f, 13f, 13f);
                using (var dot = new SolidBrush(col)) g.FillEllipse(dot, row.X + 13f, row.Y + 18f, 8f, 8f);

                var chipFont = Theme.Ui(8.8f, FontStyle.Bold);
                string up = ev.UptimeSeconds < 60 && ev.Active ? "NOW" : (ev.Active ? "UP " + FormatUptime(ev.UptimeSeconds) : "GONE");
                float upW = Theme.Measure(g, up, chipFont) + 14f;
                var upRect = new RectangleF(row.Right - 10f - upW, row.Y + 13f, upW, 18f);
                Theme.FillRound(g, upRect, 9f, Color.FromArgb(0x0C, 0x14, 0x26), Theme.Stroke, 1f);
                Theme.TextCentered(g, up, chipFont, ev.Active ? Theme.Muted : Theme.Dim, upRect);
                float kindW = Theme.Measure(g, ev.Kind, chipFont) + 14f;
                var kindRect = new RectangleF(upRect.X - 6f - kindW, row.Y + 13f, kindW, 18f);
                Theme.FillRound(g, kindRect, 9f, Theme.Alpha(col, 24), Theme.Alpha(col, 90), 1f);
                Theme.TextCentered(g, ev.Kind, chipFont, col, kindRect);

                float textX = row.X + 30f;
                float textMax = kindRect.X - 8f - textX;
                var titleFont = Theme.Ui(11.4f, FontStyle.Bold);
                var subFont = Theme.Ui(10.0f);
                Theme.Text(g, Theme.Ellipsize(g, $"{ev.Action} · {ev.Name}", titleFont, Math.Max(48f, textMax)), titleFont, Theme.Ink, textX, row.Y + 6f);
                Theme.Text(g, Theme.Ellipsize(g, ev.Description, subFont, Math.Max(48f, textMax)), subFont, Theme.Muted, textX, row.Y + 22.5f);
                y += 44f + 6f;
            }
            y += 6f;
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

        // Dropdown overlay (always on top, hits added last so they win hit-testing)
        if (_filterOpen) DrawFilterMenu(g, w, h, contentBottom);
    }

    // ------------------------------------------------------------------ Sections

    private void DrawHero(Graphics g, float w, ref float y, float cardX, float cardW)
    {
        var hero = new RectangleF(cardX, y, cardW, 112f);
        Theme.FillRoundGradient(g, hero, 16f, Color.FromArgb(0x11, 0x1A, 0x30), Color.FromArgb(0x0B, 0x12, 0x24), Theme.Stroke, 1f);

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
            string countText = _report is null ? "—" : _report.TotalCredentialCount.ToString();
            Theme.TextCentered(g, countText, countFont, Theme.Ink, new RectangleF(ring.X, ring.Y + 3f, ring.Width, 62f));
        }

        float tx = hero.X + 112f;
        float avail = hero.Right - 16f - tx;
        var eyebrow = Theme.Ui(10f, FontStyle.Bold);
        Theme.Spaced(g, "ACTIVE KEYS", eyebrow, Color.FromArgb(0x7F, 0xE3, 0xFF), tx, hero.Y + 14f, 1.7f);

        int total = _report?.TotalCredentialCount ?? 0;
        var big = Theme.Ui(20f, FontStyle.Bold);
        {
            string bigText = _report is null
                ? (_scanning ? "Scanning…" : "No data yet")
                : $"{total} active key{(total == 1 ? "" : "s")}";
            Theme.Text(g, Theme.Ellipsize(g, bigText, big, avail), big, Theme.Ink, tx, hero.Y + 30f);
        }

        int ai = _report?.AiKeyCount ?? 0;
        int ssh = _report?.SshKeyCount ?? 0;
        int certs = _report?.CertificateCount ?? 0;
        int envFiles = _report?.EnvironmentFileCount ?? 0;
        int actCli = _report?.ActiveConnectorCount ?? 0;
        int instCli = _report?.InstalledConnectorCount ?? 0;
        var sub = Theme.Ui(11.0f);
        {
            int svcs = _report?.LocalServiceCount ?? 0;
            string subText = $"{ai} AI · {ssh} SSH · {certs} certs · {envFiles} env · {svcs} localhost · {actCli}/{instCli} CLI";
            Theme.Text(g, Theme.Ellipsize(g, subText, sub, avail), sub, Theme.Muted, tx, hero.Y + 58f);
        }
        var status = Theme.Ui(10f);
        {
            string statusText;
            Color statusColor;
            if (_scanning) { statusText = "Smart scanning local environment…"; statusColor = Theme.Cyan; }
            else if (_error is not null) { statusText = _error; statusColor = Theme.Pink; }
            else if (_report is not null)
            {
                var pos = _report.Posture;
                statusText = $"Scan {_report.ScannedAt:HH:mm:ss} · Posture {(pos is null ? "—" : $"{pos.Score}/100 {pos.Grade}")} · net {(_report.NetworkAvailable ? "online" : "offline")} · 100% local";
                statusColor = Theme.Dim;
            }
            else { statusText = "Waiting for first scan"; statusColor = Theme.Dim; }
            Theme.Text(g, Theme.Ellipsize(g, statusText, status, avail), status, statusColor, tx, hero.Y + 83f);
        }

        y += 112f + 18f;
    }

    private void DrawKeysSectionHeader(Graphics g, float w, ref float y, int shownCount)
    {
        var titleFont = Theme.Ui(10f, FontStyle.Bold);
        Theme.Spaced(g, "KEYS & CREDENTIALS", titleFont, Theme.Muted, PadX + 2f, y + 4f, 1.5f);

        var pillFont = Theme.Ui(9.4f, FontStyle.Bold);
        string text = $"{FilterLabel(_filter)} · {shownCount} ▾";
        float pw = Theme.Measure(g, text, pillFont) + 20f;
        var pr = new RectangleF(w - PadX - pw, y - 3f, pw, 24f);
        bool hot = _hoverKind == HitKind.FilterButton || _filterOpen;
        Theme.FillRound(g, pr, 12f, hot || _filterOpen ? Color.FromArgb(0x15, 0x2C, 0x4A) : Color.FromArgb(0x11, 0x1E, 0x38),
            _filterOpen ? Theme.Alpha(Theme.Cyan, 170) : Color.FromArgb(0x22, 0x3D, 0x66), 1f);
        Theme.TextCentered(g, text, pillFont, _filterOpen ? Color.White : Theme.Cyan, pr);
        _hits.Add(new Hit(new RectangleF(pr.X - 2f, pr.Y - 2f, pr.Width + 4f, pr.Height + 4f), HitKind.FilterButton, 0));

        y += 29f;
    }

    private void DrawFilterMenu(Graphics g, float w, float h, float contentBottom)
    {
        const float menuW = 214f, itemH = 28f, pad = 6f;
        float menuH = pad * 2 + Filters.Length * itemH;
        float x = w - PadX - menuW;
        float y = Math.Clamp(_filterAnchorY + 26f, ContentTop + 6f, Math.Max(ContentTop + 6f, contentBottom - menuH - 6f));

        Theme.FillRound(g, new RectangleF(x - 3f, y - 3f, menuW + 6f, menuH + 6f), 15f, Theme.Alpha(Theme.Cyan, 16));
        Theme.FillRound(g, new RectangleF(x, y, menuW, menuH), 12f, Color.FromArgb(0x0C, 0x15, 0x29), Theme.Alpha(Theme.Cyan, 120), 1f);

        var labelFont = Theme.Ui(11f);
        var labelBold = Theme.Ui(11f, FontStyle.Bold);
        var countFont = Theme.Ui(10f, FontStyle.Bold);
        for (int i = 0; i < Filters.Length; i++)
        {
            var (filter, label) = Filters[i];
            var row = new RectangleF(x + pad, y + pad + i * itemH, menuW - pad * 2, itemH);
            bool selected = _filter == filter;
            bool hover = _hoverKind == HitKind.FilterOption && _hoverIndex == i;
            if (selected) Theme.FillRound(g, row, 8f, Theme.RowSel, Theme.Alpha(Theme.Cyan, 90), 1f);
            else if (hover) Theme.FillRound(g, row, 8f, Theme.CardHi, null, 0f);

            var color = FilterColor(filter);
            using (var dot = new SolidBrush(color)) g.FillEllipse(dot, row.X + 10f, row.Y + 10.5f, 7f, 7f);
            Theme.Text(g, label, selected ? labelBold : labelFont, selected ? Theme.Ink : (hover ? Theme.Ink : Color.FromArgb(0xC3, 0xD2, 0xE9)), row.X + 26f, row.Y + 7f);
            int count = CountFor(_report, filter);
            string countText = count.ToString();
            float cw = Theme.Measure(g, countText, countFont) + 14f;
            var cr = new RectangleF(row.Right - 8f - cw, row.Y + 5f, cw, 18f);
            Theme.FillRound(g, cr, 9f, Color.FromArgb(0x11, 0x1C, 0x34), Theme.Stroke, 1f);
            Theme.TextCentered(g, countText, countFont, selected ? Theme.Cyan : Theme.Muted, cr);

            _hits.Add(new Hit(row, HitKind.FilterOption, i));
        }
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
        var valFont = mono ? Theme.Mono(10.3f) : Theme.Ui(10.2f);
        float vx = x + 72f;
        Theme.Text(g, Theme.Ellipsize(g, value, valFont, right - vx), valFont, Theme.Ink, vx, y);
    }

    private static void DrawDetailCard(Graphics g, RectangleF det)
    {
        Theme.FillRound(g, det, 11f, Color.FromArgb(0x0B, 0x13, 0x24), Color.FromArgb(0x1F, 0x3A, 0x62), 1f);
        var where = Theme.Ui(8.8f, FontStyle.Bold);
        Theme.Spaced(g, "WHERE", where, Theme.Cyan, det.X + 14f, det.Y + 10f, 1.5f);
    }

    private static float DrawItemDetail(Graphics g, Item it, ScanReport r, float x, float y, float width)
    {
        switch (it.Kind)
        {
            case ItemKind.EnvKey:
                return DrawEnvKeyDetail(g, r.Keys[it.SourceIndex], x, y, width);
            case ItemKind.SshKey:
                return DrawSshDetail(g, r.SshKeys[it.SourceIndex], x, y, width);
            case ItemKind.Certificate:
                return DrawCertDetail(g, r.Certificates[it.SourceIndex], x, y, width);
            case ItemKind.Service:
                return DrawServiceDetail(g, r.Services[it.SourceIndex], r.NetworkAvailable, x, y, width);
            case ItemKind.AiTool:
                return DrawAiToolDetail(g, r.AiTools[it.SourceIndex], x, y, width);
            default:
                return DrawEnvFileDetail(g, r.EnvironmentFiles[it.SourceIndex], x, y, width);
        }
    }

    private static float DrawEnvKeyDetail(Graphics g, KeyFinding k, float x, float y, float width)
    {
        bool hasProvider = !string.IsNullOrEmpty(k.Provider);
        float h = 104f + (hasProvider ? 17f : 0f);
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Location", k.Source, mono: true); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Scope", Theme.ScopeDescription(k.Scope), mono: false); cy += 17f;
        var valueText = $"••••••••  {k.ValueLength} chars · fingerprint {k.Fingerprint}";
        DrawKeyValue(g, cx, cy, right, "Value", valueText, mono: false); cy += 17f;
        if (hasProvider)
        {
            DrawKeyValue(g, cx, cy, right, "Detected", k.Provider!, mono: false); cy += 17f;
        }
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Values are never shown, stored or transmitted.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static float DrawSshDetail(Graphics g, SshKeyFinding s, float x, float y, float width)
    {
        bool hasComment = !string.IsNullOrEmpty(s.Comment);
        float h = 104f + (hasComment ? 17f : 0f);
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Location", s.Path, mono: true); cy += 17f;
        string keyLine = s.HasPrivateKey
            ? $"{s.Algorithm} private key ({(s.Encrypted ? "encrypted" : "unencrypted")}) · {(s.HasPublicKey ? "public key present" : "no .pub file")}"
            : $"{s.Algorithm} public key only";
        DrawKeyValue(g, cx, cy, right, "Key", keyLine, mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Fingerprint", string.IsNullOrEmpty(s.Fingerprint) ? "— (no public key to fingerprint)" : s.Fingerprint, mono: true); cy += 17f;
        if (hasComment)
        {
            DrawKeyValue(g, cx, cy, right, "Comment", s.Comment!, mono: false); cy += 17f;
        }
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Private key material is never read beyond its header or displayed.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static float DrawCertDetail(Graphics g, CertificateFinding c, float x, float y, float width)
    {
        const float h = 106f;
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Store", c.Source == "Certificate file" ? "File" : "Windows certificate store", mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Location", c.Location, mono: true); cy += 17f;
        string valid = c.NotAfter is null
            ? "Container not unlocked — open in certificate manager"
            : $"{c.NotBefore:yyyy-MM-dd} → {c.NotAfter:yyyy-MM-dd} · {(c.IsExpired ? "EXPIRED" : $"{c.DaysRemaining} days left")}";
        DrawKeyValue(g, cx, cy, right, "Valid", valid, mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Thumbprint", string.IsNullOrEmpty(c.Thumbprint) ? "—" : c.Thumbprint, mono: true); cy += 17f;
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Certificate metadata only — key material is never exported.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static float DrawEnvFileDetail(Graphics g, EnvironmentFileFinding e, float x, float y, float width)
    {
        const float h = 106f;
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Location", e.Path, mono: true); cy += 17f;
        string vars = string.Join(", ", e.VariableNames) + (e.VariableCount > e.VariableNames.Count ? " …" : "");
        DrawKeyValue(g, cx, cy, right, "Variables", vars, mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Updated", e.Modified == DateTimeOffset.MinValue ? "—" : e.Modified.ToString("yyyy-MM-dd HH:mm"), mono: false); cy += 17f;
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Variable names only — values are never stored or shown.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static float DrawServiceDetail(Graphics g, LocalServiceFinding s, bool network, float x, float y, float width)
    {
        const float h = 124f;
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Endpoint", s.Url, mono: true); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Listening", $"{s.Addresses} (TCP port {s.Port})", mono: true); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Scope", s.IsLoopbackOnly ? "Loopback only — reachable from this PC only" : "All interfaces — reachable from the local network", mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Service", s.Description, mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Network", network ? "Online — network interface available" : "Offline — localhost still works without network", mono: false); cy += 17f;
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "From the OS listening-socket table — no traffic is sent.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static float DrawAiToolDetail(Graphics g, AiToolFinding t, float x, float y, float width)
    {
        const float h = 108f;
        var det = new RectangleF(x, y, width, h);
        DrawDetailCard(g, det);
        float cx = det.X + 14f, cy = det.Y + 28f, right = det.Right - 12f;
        DrawKeyValue(g, cx, cy, right, "Type", t.Category, mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Location", t.Path ?? "—", mono: true); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Status", t.Running ? "Running — listening on localhost" : "Present — installed / configured", mono: false); cy += 17f;
        DrawKeyValue(g, cx, cy, right, "Detail", t.Detail, mono: false); cy += 17f;
        var note = Theme.Ui(9.5f);
        Theme.Text(g, "Shadow-AI discovery is offline: PATH + local folders only. No requests sent.", note, Theme.Dim, cx, cy);
        return h;
    }

    private static string FormatUptime(long seconds)
    {
        if (seconds < 60) return "now";
        if (seconds < 3600) return $"{seconds / 60}m";
        if (seconds < 86400) return $"{seconds / 3600}h {(seconds % 3600) / 60}m";
        return $"{seconds / 86400}d {(seconds % 86400) / 3600}h";
    }

    private static Color GradeColor(string grade) => grade switch
    {
        "A" => Theme.Green,
        "B" => Theme.Cyan,
        "C" => Theme.Amber,
        _ => Theme.Pink,
    };

    private static Color EventColor(string kind, bool active)
    {
        if (!active) return Theme.Dim;
        return kind switch
        {
            "CLI" => Theme.Green,
            "SSH" => Theme.SshColor,
            "CERT" => Theme.CertColor,
            "ENV FILE" => Theme.EnvFileColor,
            "LOCAL" => Color.FromArgb(0x38, 0xBD, 0xF8),
            "NET" => Theme.Green,
            "AI" => Theme.Cyan,
            _ => Theme.CategoryColor(KeyCategory.Environment),
        };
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
        var where = Theme.Ui(8.8f, FontStyle.Bold);
        Theme.Spaced(g, "WHERE", where, Theme.Cyan, x, y, 1.5f);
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

        var title = Theme.Ui(19f, FontStyle.Bold);
        Theme.Text(g, "Key-View", title, Theme.Ink, 64f, 17f);
        var sub = Theme.Ui(10.8f);
        Theme.Text(g, "by Ionity Global", sub, Theme.Muted, 64.5f, 43f);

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
