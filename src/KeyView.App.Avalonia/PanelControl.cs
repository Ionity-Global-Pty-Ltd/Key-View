using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using KeyView.Core.Models;

namespace KeyView.Avalonia;

/// <summary>Custom-painted Key-View panel for the cross-platform (Linux) build.</summary>
public sealed class PanelControl : Control
{
    public const double LogicalW = 458;
    public const double LogicalH = 700;
    private const double HeaderH = 78, FooterH = 36, PadX = 18, ContentTop = 78, Gap = 7;

    private enum HitKind { None, Refresh, Close, ItemRow, CliRow, FooterLink, FilterButton, FilterOption }
    private enum ItemKind { EnvKey, SshKey, Certificate, EnvFile }
    private enum KeyFilter { All, Environments, Ai, Ssh, Certificates, EnvFiles, Cloud, DevOps, Payments, Messaging, Database }

    private static readonly (KeyFilter Filter, string Label)[] Filters =
    {
        (KeyFilter.All, "All types"), (KeyFilter.Environments, "Environments"), (KeyFilter.Ai, "AI keys"),
        (KeyFilter.Ssh, "SSH keys"), (KeyFilter.Certificates, "Certificates"), (KeyFilter.EnvFiles, "Env files"),
        (KeyFilter.Cloud, "Cloud"), (KeyFilter.DevOps, "DevOps & tools"), (KeyFilter.Payments, "Payments"),
        (KeyFilter.Messaging, "Messaging"), (KeyFilter.Database, "Database"),
    };

    private sealed record Item(ItemKind Kind, int SourceIndex, string Title, string Subtitle, string ChipA, string ChipB, Color Color, Color ChipAColor, Color ChipBColor);
    private readonly record struct Hit(Rect R, HitKind Kind, int Index);

    private readonly List<Hit> _hits = new();
    private ScanReport? _report;
    private bool _scanning;
    private string? _error;
    private KeyFilter _filter = KeyFilter.All;
    private bool _filterOpen;
    private double _filterAnchorY = ContentTop + 150;
    private int _selItem = -1, _selCli = -1;
    private HitKind _hoverKind = HitKind.None;
    private int _hoverIndex = -1;
    private double _scroll, _maxScroll;

    public event EventHandler? RescanRequested;

    public PanelControl()
    {
        Width = LogicalW;
        Height = LogicalH;
    }

    public void SetScanning() { _scanning = true; InvalidateVisual(); }

    public void SetReport(ScanReport report)
    {
        _report = report;
        _scanning = false;
        _error = null;
        _selItem = -1;
        if (_selCli >= report.Connectors.Count) _selCli = -1;
        InvalidateVisual();
    }

    public void SetError(string message) { _scanning = false; _error = message; InvalidateVisual(); }

    public void ResetForShow() { _filterOpen = false; InvalidateVisual(); }

    // ------------------------------------------------------------------ Input

    private Hit? HitAt(Point p)
    {
        double h = Bounds.Height;
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            var hit = _hits[i];
            bool isRow = hit.Kind is HitKind.ItemRow or HitKind.CliRow;
            if (isRow && (p.Y < ContentTop || p.Y > h - FooterH)) continue;
            if (hit.R.Contains(p)) return hit;
        }
        return null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitAt(e.GetPosition(this));
        var kind = hit?.Kind ?? HitKind.None;
        int idx = hit?.Index ?? -1;
        if (kind != _hoverKind || idx != _hoverIndex)
        {
            _hoverKind = kind;
            _hoverIndex = idx;
            Cursor = new Cursor(kind == HitKind.None ? StandardCursorType.Arrow : StandardCursorType.Hand);
            InvalidateVisual();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoverKind != HitKind.None) { _hoverKind = HitKind.None; _hoverIndex = -1; InvalidateVisual(); }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_filterOpen) { _filterOpen = false; InvalidateVisual(); e.Handled = true; return; }
        if (_maxScroll <= 0) return;
        _scroll = Math.Clamp(_scroll - e.Delta.Y * 42, 0, Math.Max(0, _maxScroll));
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var hit = HitAt(pt.Position);
        if (hit is not { } h) { if (_filterOpen) { _filterOpen = false; InvalidateVisual(); } return; }
        switch (h.Kind)
        {
            case HitKind.Refresh: _filterOpen = false; RescanRequested?.Invoke(this, EventArgs.Empty); break;
            case HitKind.Close: (TopLevel.GetTopLevel(this) as Window)?.Hide(); break;
            case HitKind.FilterButton: _filterOpen = !_filterOpen; _hoverKind = HitKind.None; _hoverIndex = -1; InvalidateVisual(); break;
            case HitKind.FilterOption:
                if (h.Index >= 0 && h.Index < Filters.Length) { _filter = Filters[h.Index].Filter; _selItem = -1; _scroll = 0; }
                _filterOpen = false; InvalidateVisual(); break;
            case HitKind.ItemRow: _selItem = _selItem == h.Index ? -1 : h.Index; InvalidateVisual(); break;
            case HitKind.CliRow: _filterOpen = false; _selCli = _selCli == h.Index ? -1 : h.Index; InvalidateVisual(); break;
            case HitKind.FooterLink: OpenUrl(AppInfo.SiteUrl); break;
        }
    }

    private static void OpenUrl(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // ------------------------------------------------------------------ Filtering

    private static bool MatchesKey(KeyFilter f, KeyCategory c) => f switch
    {
        KeyFilter.All or KeyFilter.Environments => true,
        KeyFilter.Ai => c == KeyCategory.Ai, KeyFilter.Cloud => c == KeyCategory.Cloud, KeyFilter.DevOps => c == KeyCategory.DevOps,
        KeyFilter.Payments => c == KeyCategory.Payments, KeyFilter.Messaging => c == KeyCategory.Messaging, KeyFilter.Database => c == KeyCategory.Database,
        _ => false,
    };

    private static int CountFor(ScanReport? r, KeyFilter f) => r is null ? 0 : f switch
    {
        KeyFilter.All => r.TotalCredentialCount, KeyFilter.Environments => r.Keys.Count, KeyFilter.Ai => r.Keys.Count(k => k.Category == KeyCategory.Ai),
        KeyFilter.Ssh => r.SshKeys.Count, KeyFilter.Certificates => r.Certificates.Count, KeyFilter.EnvFiles => r.EnvironmentFiles.Count,
        KeyFilter.Cloud => r.Keys.Count(k => k.Category == KeyCategory.Cloud), KeyFilter.DevOps => r.Keys.Count(k => k.Category == KeyCategory.DevOps),
        KeyFilter.Payments => r.Keys.Count(k => k.Category == KeyCategory.Payments), KeyFilter.Messaging => r.Keys.Count(k => k.Category == KeyCategory.Messaging),
        KeyFilter.Database => r.Keys.Count(k => k.Category == KeyCategory.Database), _ => 0,
    };

    private static Color FilterColor(KeyFilter f) => f switch
    {
        KeyFilter.All => T.Cyan, KeyFilter.Environments => Color.Parse("#9fb3d1"), KeyFilter.Ai => T.Cyan, KeyFilter.Ssh => T.SshColor,
        KeyFilter.Certificates => T.CertColor, KeyFilter.EnvFiles => T.EnvFileColor, KeyFilter.Cloud => T.CategoryColor(KeyCategory.Cloud),
        KeyFilter.DevOps => T.CategoryColor(KeyCategory.DevOps), KeyFilter.Payments => T.CategoryColor(KeyCategory.Payments),
        KeyFilter.Messaging => T.CategoryColor(KeyCategory.Messaging), KeyFilter.Database => T.CategoryColor(KeyCategory.Database), _ => T.Muted,
    };

    private static string FilterLabel(KeyFilter f) { foreach (var x in Filters) if (x.Filter == f) return x.Label; return "All types"; }

    private List<Item> BuildItems(ScanReport? r)
    {
        var list = new List<Item>();
        if (r is null) return list;
        for (int i = 0; i < r.Keys.Count; i++)
        {
            var k = r.Keys[i];
            if (!MatchesKey(_filter, k.Category)) continue;
            var sub = k.Provider ?? (k.Category == KeyCategory.Environment ? "Environment variable" : T.CategoryLabel(k.Category));
            var col = T.CategoryColor(k.Category);
            list.Add(new Item(ItemKind.EnvKey, i, k.Name, sub, T.ScopeLabel(k.Scope), T.CategoryLabel(k.Category), col, T.Muted, col));
        }
        if (_filter is KeyFilter.All or KeyFilter.Ssh)
            for (int i = 0; i < r.SshKeys.Count; i++)
            {
                var s = r.SshKeys[i];
                list.Add(new Item(ItemKind.SshKey, i, s.Name, s.Comment is null ? s.Algorithm : $"{s.Algorithm} · {s.Comment}",
                    s.HasPrivateKey ? "PRIVATE" : "PUBLIC", "SSH", T.SshColor, T.Muted, T.SshColor));
            }
        if (_filter is KeyFilter.All or KeyFilter.Certificates)
            for (int i = 0; i < r.Certificates.Count; i++)
            {
                var c = r.Certificates[i];
                string sub = c.Format == "PKCS#12" ? "PKCS#12 container · not unlocked"
                    : c.IsExpired ? $"EXPIRED · {ShortIssuer(c.Issuer)}" : $"{c.DaysRemaining ?? 0} days left · {ShortIssuer(c.Issuer)}";
                list.Add(new Item(ItemKind.Certificate, i, c.Name, sub, c.IsExpired ? "EXPIRED" : "VALID", "CERT", T.CertColor,
                    c.IsExpired ? T.Pink : T.Green, T.CertColor));
            }
        if (_filter is KeyFilter.All or KeyFilter.EnvFiles)
            for (int i = 0; i < r.EnvironmentFiles.Count; i++)
            {
                var e = r.EnvironmentFiles[i];
                list.Add(new Item(ItemKind.EnvFile, i, e.Name, e.Directory, $"{e.VariableCount} VARS", "ENV FILE", T.EnvFileColor, T.Muted, T.EnvFileColor));
            }
        return list;
    }

    private static string ShortIssuer(string issuer)
    {
        if (string.IsNullOrWhiteSpace(issuer)) return "Unknown issuer";
        var m = Regex.Match(issuer, @"CN=([^,]+)");
        return m.Success ? m.Groups[1].Value.Trim() : issuer;
    }

    private static string EmptyMessage(KeyFilter f, bool scanning) => scanning ? "Scanning environment…" : f switch
    {
        KeyFilter.Ssh => "No SSH keys found in ~/.ssh.",
        KeyFilter.Certificates => "No certificates found in your store or common folders.",
        KeyFilter.EnvFiles => "No .env files found in common project folders.",
        KeyFilter.Ai => "No AI provider keys found in your environment.",
        KeyFilter.All or KeyFilter.Environments => "No active keys found in your environment.",
        _ => $"No {FilterLabel(f).ToLowerInvariant()} keys found in your environment.",
    };

    // ------------------------------------------------------------------ Render

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        _hits.Clear();

        T.FillRoundGradient(ctx, new Rect(0, 0, w, h), 20, T.PanelTop, T.PanelBottom);
        double contentBottom = h - FooterH;

        using (ctx.PushClip(new Rect(0, ContentTop, w, contentBottom - ContentTop)))
        {
            double y = ContentTop + 10 - _scroll;
            double cardX = PadX, cardW = w - PadX * 2;
            DrawHero(ctx, ref y, cardX, cardW);

            var items = BuildItems(_report);
            _filterAnchorY = y;
            DrawKeysHeader(ctx, w, ref y, items.Count);

            if (items.Count == 0)
            {
                DrawEmpty(ctx, new Rect(cardX, y, cardW, 48), EmptyMessage(_filter, _scanning));
                y += 48 + 14;
            }
            else
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    bool sel = _selItem == i, hov = _hoverKind == HitKind.ItemRow && _hoverIndex == i;
                    var row = new Rect(cardX, y, cardW, 46);
                    DrawRowBg(ctx, row, sel, hov);
                    ctx.DrawEllipse(T.B(T.A(it.Color, 40)), null, new Point(row.X + 17, row.Y + 23), 6.5, 6.5);
                    ctx.DrawEllipse(T.B(it.Color), null, new Point(row.X + 17, row.Y + 23), 4, 4);

                    double chipBw = T.Measure(it.ChipB, 8.8, FontWeight.Bold) + 14;
                    double chipAw = T.Measure(it.ChipA, 8.8, FontWeight.Bold) + 14;
                    var chipB = new Rect(row.Right - 10 - chipBw, row.Y + 14, chipBw, 18);
                    T.FillRound(ctx, chipB, 9, T.A(it.ChipBColor, 24), T.A(it.ChipBColor, 90));
                    T.TextCentered(ctx, it.ChipB, 8.8, it.ChipBColor, chipB, FontWeight.Bold);
                    var chipA = new Rect(chipB.X - 6 - chipAw, row.Y + 14, chipAw, 18);
                    T.FillRound(ctx, chipA, 9, Color.Parse("#0c1426"), T.Stroke);
                    T.TextCentered(ctx, it.ChipA, 8.8, it.ChipAColor, chipA, FontWeight.Bold);

                    double textX = row.X + 30, textMax = chipA.X - 8 - textX;
                    bool monoTitle = it.Kind != ItemKind.Certificate;
                    T.Text(ctx, T.Ellipsize(it.Title, 12.2, Math.Max(48, textMax), FontWeight.Bold, monoTitle), 12.2, T.Ink, textX, row.Y + 7.5, FontWeight.Bold, monoTitle);
                    var subText = it.Kind == ItemKind.EnvFile ? T.EllipsizePath(it.Subtitle, 10.4, Math.Max(48, textMax)) : T.Ellipsize(it.Subtitle, 10.4, Math.Max(48, textMax));
                    T.Text(ctx, subText, 10.4, T.Muted, textX, row.Y + 24.5);

                    _hits.Add(new Hit(row, HitKind.ItemRow, i));
                    y += 46 + Gap;

                    if (sel && _report is not null)
                    {
                        double dh = DrawItemDetail(ctx, it, _report, cardX + 2, y, cardW - 4);
                        y += dh + Gap + 3;
                    }
                }
                y += 12;
            }

            var connectors = _report?.Connectors ?? Array.Empty<CliConnector>();
            int activeCli = connectors.Count(c => c.Active);
            DrawSectionHeader(ctx, w, ref y, "CLI CONNECTORS", $"{activeCli} ACTIVE · {connectors.Count} FOUND", T.Green);
            if (connectors.Count == 0)
            {
                DrawEmpty(ctx, new Rect(cardX, y, cardW, 48), _scanning ? "Looking for CLI connectors…" : "No CLI connectors detected on PATH.");
                y += 48 + 12;
            }
            else
            {
                for (int i = 0; i < connectors.Count; i++)
                {
                    var c = connectors[i];
                    bool sel = _selCli == i, hov = _hoverKind == HitKind.CliRow && _hoverIndex == i;
                    var row = new Rect(cardX, y, cardW, 44);
                    DrawRowBg(ctx, row, sel, hov);
                    var dotC = new Point(row.X + 20, row.Y + 22);
                    if (c.Active)
                    {
                        ctx.DrawEllipse(T.B(T.A(T.Green, 45)), null, dotC, 8, 8);
                        ctx.DrawEllipse(T.B(T.Green), null, dotC, 3.8, 3.8);
                    }
                    else ctx.DrawEllipse(null, T.P(T.Dim, 1.6), dotC, 3.8, 3.8);

                    double textX = row.X + 36, textMax = row.Right - 36 - textX;
                    T.Text(ctx, T.Ellipsize(c.Name, 12.4, textMax, FontWeight.Bold), 12.4, T.Ink, textX, row.Y + 6.5, FontWeight.Bold);
                    T.Text(ctx, T.Ellipsize(c.Status, 10.4, textMax), 10.4, c.Active ? Color.Parse("#a9c7dd") : T.Dim, textX, row.Y + 23.5);

                    double cx = row.Right - 20, cy = row.Y + 22;
                    var caret = T.P(sel ? T.Cyan : T.Muted, 1.6);
                    if (sel) ctx.DrawLine(caret, new Point(cx - 4.5, cy + 2.5), new Point(cx, cy - 2));
                    else ctx.DrawLine(caret, new Point(cx - 4.5, cy - 2.5), new Point(cx, cy + 2));
                    if (sel) ctx.DrawLine(caret, new Point(cx, cy - 2), new Point(cx + 4.5, cy + 2.5));
                    else ctx.DrawLine(caret, new Point(cx, cy + 2), new Point(cx + 4.5, cy - 2.5));

                    _hits.Add(new Hit(row, HitKind.CliRow, i));
                    y += 44 + Gap;
                    if (sel)
                    {
                        double dh = DrawCliDetail(ctx, c, cardX + 2, y, cardW - 4);
                        y += dh + Gap + 3;
                    }
                }
            }

            _maxScroll = Math.Max(0, y + _scroll + 10 - contentBottom);
            if (_scroll > _maxScroll) _scroll = _maxScroll;
        }

        // Header chrome
        ctx.DrawRectangle(T.B(T.PanelTop), null, new Rect(1, 1, w - 2, HeaderH - 1));
        DrawHeader(ctx, w);
        ctx.DrawLine(T.P(T.Stroke, 1), new Point(16, HeaderH), new Point(w - 16, HeaderH));

        // Footer chrome
        ctx.DrawRectangle(T.B(Color.Parse("#070b15")), null, new Rect(1, contentBottom, w - 2, FooterH - 1));
        ctx.DrawLine(T.P(T.Stroke, 1), new Point(16, contentBottom), new Point(w - 16, contentBottom));
        T.Text(ctx, $"Key-View v{AppInfo.Version} · MIT License · © 2026 Ionity Global (Pty) Ltd", 9.4, T.Dim, 18, contentBottom + 12);
        const string link = "key-scan.ionity.co.za";
        double lw = T.Measure(link, 9.6, FontWeight.Bold);
        double lx = w - 18 - lw;
        T.Text(ctx, link, 9.6, _hoverKind == HitKind.FooterLink ? Colors.White : T.Cyan, lx, contentBottom + 12, FontWeight.Bold);
        _hits.Add(new Hit(new Rect(lx - 6, contentBottom + 6, lw + 12, FooterH - 10), HitKind.FooterLink, 0));

        T.OutlineRound(ctx, new Rect(0.5, 0.5, w - 1, h - 1), 20, T.Stroke, 1);

        if (_filterOpen) DrawFilterMenu(ctx, w, contentBottom);
    }

    private void DrawHero(DrawingContext ctx, ref double y, double cardX, double cardW)
    {
        var hero = new Rect(cardX, y, cardW, 112);
        T.FillRoundGradient(ctx, hero, 16, Color.Parse("#111a30"), Color.Parse("#0b1224"), T.Stroke);
        using (ctx.PushClip(new RoundedRect(hero, 16)))
        {
            ctx.DrawEllipse(null, T.P(T.A(T.Cyan, 26), 1.2), new Point(hero.Right - 26, hero.Y + 26), 60, 60);
            ctx.DrawEllipse(null, T.P(T.A(T.Cyan, 26), 1.2), new Point(hero.Right - 23, hero.Y + 31), 31, 31);
            ctx.DrawEllipse(T.B(T.A(T.Violet, 120)), null, new Point(hero.Right - 21.5, hero.Y + 21.5), 2.5, 2.5);
        }

        var ringC = new Point(hero.X + 58, hero.Y + 56);
        ctx.DrawEllipse(null, T.P(Color.Parse("#182844"), 5), ringC, 34, 34);
        if (_report is not null)
        {
            var rb = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(T.Blue, 0), new GradientStop(T.Cyan, 1) },
            };
            ctx.DrawEllipse(null, new Pen(rb, 5), ringC, 34, 34);
        }
        ctx.DrawEllipse(T.B(Color.Parse("#0a1121")), null, ringC, 27.5, 27.5);
        var countFt = T.Ft(_report is null ? "—" : _report.TotalCredentialCount.ToString(), 26, T.Ink, FontWeight.Bold);
        ctx.DrawText(countFt, new Point(ringC.X - countFt.Width / 2, ringC.Y + 3 - countFt.Height / 2));

        double tx = hero.X + 112, avail = hero.Right - 16 - tx;
        T.Spaced(ctx, "ACTIVE KEYS", 10, Color.Parse("#7fe3ff"), tx, hero.Y + 14, 1.7);
        int total = _report?.TotalCredentialCount ?? 0;
        string big = _report is null ? (_scanning ? "Scanning…" : "No data yet") : $"{total} active key{(total == 1 ? "" : "s")}";
        T.Text(ctx, T.Ellipsize(big, 20, avail, FontWeight.Bold), 20, T.Ink, tx, hero.Y + 30, FontWeight.Bold);
        int ai = _report?.AiKeyCount ?? 0, ssh = _report?.SshKeyCount ?? 0, certs = _report?.CertificateCount ?? 0, ef = _report?.EnvironmentFileCount ?? 0;
        int act = _report?.ActiveConnectorCount ?? 0, inst = _report?.InstalledConnectorCount ?? 0;
        string sub = $"{ai} AI · {ssh} SSH · {certs} certs · {ef} env files · {act}/{inst} CLI active";
        T.Text(ctx, T.Ellipsize(sub, 11, avail), 11, T.Muted, tx, hero.Y + 58);
        string status; Color sc;
        if (_scanning) { status = "Smart scanning local environment…"; sc = T.Cyan; }
        else if (_error is not null) { status = _error; sc = T.Pink; }
        else if (_report is not null) { status = $"Smart scan {_report.ScannedAt:HH:mm:ss} · 100% local · values never shown"; sc = T.Dim; }
        else { status = "Waiting for first scan"; sc = T.Dim; }
        T.Text(ctx, T.Ellipsize(status, 10, avail), 10, sc, tx, hero.Y + 83);
        y += 112 + 18;
    }

    private void DrawKeysHeader(DrawingContext ctx, double w, ref double y, int shown)
    {
        T.Spaced(ctx, "KEYS & CREDENTIALS", 10, T.Muted, PadX + 2, y + 4, 1.5);
        string text = $"{FilterLabel(_filter)} · {shown} ▾";
        double pw = T.Measure(text, 9.4, FontWeight.Bold) + 20;
        var pr = new Rect(w - PadX - pw, y - 3, pw, 24);
        bool hot = _hoverKind == HitKind.FilterButton || _filterOpen;
        T.FillRound(ctx, pr, 12, hot ? Color.Parse("#152c4a") : Color.Parse("#111e38"), _filterOpen ? T.A(T.Cyan, 170) : Color.Parse("#223d66"));
        T.TextCentered(ctx, text, 9.4, _filterOpen ? Colors.White : T.Cyan, pr, FontWeight.Bold);
        _hits.Add(new Hit(new Rect(pr.X - 2, pr.Y - 2, pr.Width + 4, pr.Height + 4), HitKind.FilterButton, 0));
        y += 29;
    }

    private void DrawFilterMenu(DrawingContext ctx, double w, double contentBottom)
    {
        const double menuW = 214, itemH = 28, pad = 6;
        double menuH = pad * 2 + Filters.Length * itemH;
        double x = w - PadX - menuW;
        double y = Math.Clamp(_filterAnchorY + 26, ContentTop + 6, Math.Max(ContentTop + 6, contentBottom - menuH - 6));
        T.FillRound(ctx, new Rect(x - 3, y - 3, menuW + 6, menuH + 6), 15, T.A(T.Cyan, 16));
        T.FillRound(ctx, new Rect(x, y, menuW, menuH), 12, Color.Parse("#0c1529"), T.A(T.Cyan, 120));
        for (int i = 0; i < Filters.Length; i++)
        {
            var (filter, label) = Filters[i];
            var row = new Rect(x + pad, y + pad + i * itemH, menuW - pad * 2, itemH);
            bool selected = _filter == filter, hover = _hoverKind == HitKind.FilterOption && _hoverIndex == i;
            if (selected) T.FillRound(ctx, row, 8, T.RowSel, T.A(T.Cyan, 90));
            else if (hover) T.FillRound(ctx, row, 8, T.CardHi);
            ctx.DrawEllipse(T.B(FilterColor(filter)), null, new Point(row.X + 13.5, row.Y + 14), 3.5, 3.5);
            T.Text(ctx, label, 11, selected || hover ? T.Ink : Color.Parse("#c3d2e9"), row.X + 26, row.Y + 7, selected ? FontWeight.Bold : FontWeight.Normal);
            string ct = CountFor(_report, filter).ToString();
            double cw = T.Measure(ct, 10, FontWeight.Bold) + 14;
            var cr = new Rect(row.Right - 8 - cw, row.Y + 5, cw, 18);
            T.FillRound(ctx, cr, 9, Color.Parse("#111c34"), T.Stroke);
            T.TextCentered(ctx, ct, 10, selected ? T.Cyan : T.Muted, cr, FontWeight.Bold);
            _hits.Add(new Hit(row, HitKind.FilterOption, i));
        }
    }

    private static void DrawSectionHeader(DrawingContext ctx, double w, ref double y, string title, string pill, Color color)
    {
        T.Spaced(ctx, title, 10, T.Muted, PadX + 2, y + 3, 1.5);
        double pw = T.Measure(pill, 9.4, FontWeight.Bold) + 18;
        var pr = new Rect(w - PadX - pw, y - 1, pw, 21);
        T.FillRound(ctx, pr, 10.5, Color.Parse("#111e38"), Color.Parse("#223d66"));
        T.TextCentered(ctx, pill, 9.4, color, pr, FontWeight.Bold);
        y += 27;
    }

    private static void DrawEmpty(DrawingContext ctx, Rect r, string msg)
    {
        T.FillRound(ctx, r, 11, T.Card, T.Stroke);
        T.Text(ctx, msg, 11.4, T.Dim, r.X + 14, r.Y + 17);
    }

    private static void DrawRowBg(DrawingContext ctx, Rect row, bool sel, bool hover)
    {
        if (sel) T.FillRound(ctx, row, 11, T.RowSel, T.A(T.Cyan, 130));
        else if (hover) T.FillRound(ctx, row, 11, T.CardHi, T.StrokeHi);
        else T.FillRound(ctx, row, 11, T.Card, T.Stroke);
    }

    private static void DrawDetailCard(DrawingContext ctx, Rect det)
    {
        T.FillRound(ctx, det, 11, Color.Parse("#0b1324"), Color.Parse("#1f3a62"));
        T.Spaced(ctx, "WHERE", 8.8, T.Cyan, det.X + 14, det.Y + 10, 1.5);
    }

    private static void Kv(DrawingContext ctx, double x, double y, double right, string label, string value, bool mono = false)
    {
        T.Text(ctx, label, 10, T.Muted, x, y);
        double vx = x + 72;
        if (mono) T.Text(ctx, T.Ellipsize(value, 10.3, right - vx, null, true), 10.3, T.Ink, vx, y, null, true);
        else T.Text(ctx, T.Ellipsize(value, 10.2, right - vx), 10.2, T.Ink, vx, y);
    }

    private static double DrawItemDetail(DrawingContext ctx, Item it, ScanReport r, double x, double y, double width)
    {
        switch (it.Kind)
        {
            case ItemKind.EnvKey:
                var k = r.Keys[it.SourceIndex];
                bool hasP = !string.IsNullOrEmpty(k.Provider);
                double h = 104 + (hasP ? 17 : 0);
                DrawDetailCard(ctx, new Rect(x, y, width, h));
                double cx = x + 14, cy = y + 28, right = x + width - 12;
                Kv(ctx, cx, cy, right, "Location", k.Source, true); cy += 17;
                Kv(ctx, cx, cy, right, "Scope", T.ScopeDescription(k.Scope)); cy += 17;
                Kv(ctx, cx, cy, right, "Value", $"••••••••  {k.ValueLength} chars · fingerprint {k.Fingerprint}"); cy += 17;
                if (hasP) { Kv(ctx, cx, cy, right, "Detected", k.Provider!); cy += 17; }
                T.Text(ctx, "Values are never shown, stored or transmitted.", 9.5, T.Dim, cx, cy);
                return h;
            case ItemKind.SshKey:
                var s = r.SshKeys[it.SourceIndex];
                bool hasC = !string.IsNullOrEmpty(s.Comment);
                double sh = 104 + (hasC ? 17 : 0);
                DrawDetailCard(ctx, new Rect(x, y, width, sh));
                cx = x + 14; cy = y + 28; right = x + width - 12;
                Kv(ctx, cx, cy, right, "Location", s.Path, true); cy += 17;
                string keyLine = s.HasPrivateKey
                    ? $"{s.Algorithm} private key ({(s.Encrypted ? "encrypted" : "unencrypted")}) · {(s.HasPublicKey ? "public key present" : "no .pub file")}"
                    : $"{s.Algorithm} public key only";
                Kv(ctx, cx, cy, right, "Key", keyLine); cy += 17;
                Kv(ctx, cx, cy, right, "Fingerprint", string.IsNullOrEmpty(s.Fingerprint) ? "— (no public key to fingerprint)" : s.Fingerprint, true); cy += 17;
                if (hasC) { Kv(ctx, cx, cy, right, "Comment", s.Comment!); cy += 17; }
                T.Text(ctx, "Private key material is never read beyond its header or displayed.", 9.5, T.Dim, cx, cy);
                return sh;
            case ItemKind.Certificate:
                var c = r.Certificates[it.SourceIndex];
                DrawDetailCard(ctx, new Rect(x, y, width, 106));
                cx = x + 14; cy = y + 28; right = x + width - 12;
                Kv(ctx, cx, cy, right, "Store", c.Source == "Certificate file" ? "File" : "Certificate store"); cy += 17;
                Kv(ctx, cx, cy, right, "Location", c.Location, true); cy += 17;
                string valid = c.NotAfter is null ? "Container not unlocked — open in certificate manager"
                    : $"{c.NotBefore:yyyy-MM-dd} → {c.NotAfter:yyyy-MM-dd} · {(c.IsExpired ? "EXPIRED" : $"{c.DaysRemaining} days left")}";
                Kv(ctx, cx, cy, right, "Valid", valid); cy += 17;
                Kv(ctx, cx, cy, right, "Thumbprint", string.IsNullOrEmpty(c.Thumbprint) ? "—" : c.Thumbprint, true); cy += 17;
                T.Text(ctx, "Certificate metadata only — key material is never exported.", 9.5, T.Dim, cx, cy);
                return 106;
            default:
                var e = r.EnvironmentFiles[it.SourceIndex];
                DrawDetailCard(ctx, new Rect(x, y, width, 106));
                cx = x + 14; cy = y + 28; right = x + width - 12;
                Kv(ctx, cx, cy, right, "Location", e.Path, true); cy += 17;
                string vars = string.Join(", ", e.VariableNames) + (e.VariableCount > e.VariableNames.Count ? " …" : "");
                Kv(ctx, cx, cy, right, "Variables", vars); cy += 17;
                Kv(ctx, cx, cy, right, "Updated", e.Modified == DateTimeOffset.MinValue ? "—" : e.Modified.ToString("yyyy-MM-dd HH:mm")); cy += 17;
                T.Text(ctx, "Variable names only — values are never stored or shown.", 9.5, T.Dim, cx, cy);
                return 106;
        }
    }

    private static double DrawCliDetail(DrawingContext ctx, CliConnector c, double x, double y, double width)
    {
        double right = x + width - 12, textX = x + 14 + 72, wrapW = right - textX;
        var lines = WrapLines(c.Detail, 10.2, wrapW, 2);
        double height = Math.Max(102, 10 + 18 + 17 * 3 + 14 * lines.Count + 4);
        T.FillRound(ctx, new Rect(x, y, width, height), 11, Color.Parse("#0b1324"), Color.Parse("#1f3a62"));
        double cx = x + 14, cy = y + 10;
        T.Spaced(ctx, "WHERE", 8.8, T.Cyan, cx, cy, 1.5); cy += 18;
        T.Text(ctx, "Executable", 10, T.Muted, cx, cy);
        T.Text(ctx, T.EllipsizePath(c.ExecutablePath ?? "—", 10.2, wrapW), 10.2, T.Ink, textX, cy, null, true); cy += 17;
        T.Text(ctx, "Evidence", 10, T.Muted, cx, cy);
        T.Text(ctx, T.EllipsizePath(c.ConfigPath ?? "—", 10.2, wrapW), 10.2, T.Ink, textX, cy, null, true); cy += 17;
        T.Text(ctx, "Status", 10, T.Muted, cx, cy);
        T.Text(ctx, T.Ellipsize(c.Status, 10.2, wrapW), 10.2, c.Active ? T.Green : T.Muted, textX, cy); cy += 18;
        foreach (var line in lines) { T.Text(ctx, line, 10.2, T.Dim, cx, cy); cy += 14; }
        return height;
    }

    private static List<string> WrapLines(string text, double size, double maxWidth, int maxLines)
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
                if (T.Measure(cand, size) > maxWidth) break;
                line = cand; i++;
            }
            if (lines.Count == maxLines - 1 && i < words.Length) line = T.Ellipsize(line + " " + string.Join(" ", words[i..]), size, maxWidth);
            lines.Add(line);
        }
        return lines;
    }

    private void DrawHeader(DrawingContext ctx, double w)
    {
        try
        {
            var uri = new Uri("avares://keyview/Assets/keyview-orb-64.png");
            using var stream = AssetLoader.Open(uri);
            var bmp = new Bitmap(stream);
            ctx.DrawImage(bmp, new Rect(18, 21, 36, 36));
        }
        catch { ctx.DrawEllipse(T.B(T.Cyan), null, new Point(36, 39), 14, 14); }

        T.Text(ctx, "Key-View", 19, T.Ink, 64, 17, FontWeight.Bold);
        T.Text(ctx, "by Ionity Global", 10.8, T.Muted, 64.5, 43);

        double rcx = w - 66, rcy = 38;
        bool rh = _hoverKind == HitKind.Refresh;
        T.FillRound(ctx, new Rect(rcx - 14, rcy - 14, 28, 28), 14, rh ? T.CardHi : T.Card, rh ? T.StrokeHi : T.Stroke);
        var iconCol = _scanning ? T.Cyan : (rh ? Colors.White : T.Ink);
        ctx.DrawEllipse(null, T.P(iconCol, 1.7), new Point(rcx, rcy), 5.6, 5.6);
        ctx.DrawEllipse(T.B(iconCol), null, new Point(rcx + 3.8, rcy - 3.6), 2.2, 2.2);
        _hits.Add(new Hit(new Rect(rcx - 16, rcy - 16, 32, 32), HitKind.Refresh, 0));

        double xcx = w - 30, xcy = 38;
        bool xh = _hoverKind == HitKind.Close;
        T.FillRound(ctx, new Rect(xcx - 14, xcy - 14, 28, 28), 14, xh ? T.CardHi : T.Card, xh ? T.StrokeHi : T.Stroke);
        var xp = T.P(xh ? Colors.White : T.Ink, 1.7);
        ctx.DrawLine(xp, new Point(xcx - 4.2, xcy - 4.2), new Point(xcx + 4.2, xcy + 4.2));
        ctx.DrawLine(xp, new Point(xcx + 4.2, xcy - 4.2), new Point(xcx - 4.2, xcy + 4.2));
        _hits.Add(new Hit(new Rect(xcx - 16, xcy - 16, 32, 32), HitKind.Close, 0));
    }
}
