using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using KeyView.Core.Models;

namespace KeyView.App;

/// <summary>Shared Ionity Global visual language for Key-View (obsidian glass + sapphire/cyan orbit).</summary>
internal static class Theme
{
    // Brand palette (matches index.ionity.co.za official marks).
    public static readonly Color Bg = Color.FromArgb(0x07, 0x0A, 0x14);
    public static readonly Color PanelTop = Color.FromArgb(0x0E, 0x14, 0x27);
    public static readonly Color PanelBottom = Color.FromArgb(0x09, 0x0D, 0x1A);
    public static readonly Color Card = Color.FromArgb(0x0F, 0x17, 0x29);
    public static readonly Color CardHi = Color.FromArgb(0x15, 0x20, 0x38);
    public static readonly Color RowSel = Color.FromArgb(0x12, 0x24, 0x42);
    public static readonly Color Stroke = Color.FromArgb(0x20, 0x30, 0x4E);
    public static readonly Color StrokeHi = Color.FromArgb(0x2F, 0x4A, 0x78);
    public static readonly Color Ink = Color.FromArgb(0xEA, 0xF2, 0xFF);
    public static readonly Color Muted = Color.FromArgb(0x8F, 0xA3, 0xC4);
    public static readonly Color Dim = Color.FromArgb(0x5D, 0x70, 0x92);
    public static readonly Color Blue = Color.FromArgb(0x33, 0x66, 0xFF);
    public static readonly Color Cyan = Color.FromArgb(0x00, 0xD2, 0xFF);
    public static readonly Color Green = Color.FromArgb(0x2E, 0xE6, 0xA6);
    public static readonly Color Amber = Color.FromArgb(0xFF, 0xB4, 0x54);
    public static readonly Color Pink = Color.FromArgb(0xFF, 0x5C, 0x8A);
    public static readonly Color Violet = Color.FromArgb(0x9B, 0x7B, 0xFF);

    private static readonly ConcurrentDictionary<(string Family, float Px, FontStyle Style), Font> FontCache = new();
    private static readonly string MonoFamily = ResolveFamily("Cascadia Mono", "Consolas", "Courier New");
    private static readonly string UiFamily = ResolveFamily("Segoe UI", "Tahoma", "Arial");

    public static Font Ui(float px, FontStyle style = FontStyle.Regular) =>
        FontCache.GetOrAdd((UiFamily, px, style), k => new Font(k.Family, k.Px, k.Style, GraphicsUnit.Pixel));

    public static Font Mono(float px, FontStyle style = FontStyle.Regular) =>
        FontCache.GetOrAdd((MonoFamily, px, style), k => new Font(k.Family, k.Px, k.Style, GraphicsUnit.Pixel));

    private static string ResolveFamily(params string[] candidates)
    {
        try
        {
            var installed = FontFamily.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var c in candidates)
                if (installed.Contains(c)) return c;
        }
        catch { /* fall through */ }
        return SystemFonts.DefaultFont.FontFamily.Name;
    }

    public static Color Alpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c.R, c.G, c.B);

    public static readonly Color SshColor = Color.FromArgb(0xB1, 0x8C, 0xFF);
    public static readonly Color CertColor = Color.FromArgb(0xFF, 0xB4, 0x54);
    public static readonly Color EnvFileColor = Color.FromArgb(0x2E, 0xE6, 0xA6);

    public static Color CategoryColor(KeyCategory category) => category switch
    {
        KeyCategory.Ai => Cyan,
        KeyCategory.Cloud => Color.FromArgb(0x4D, 0x8D, 0xFF),
        KeyCategory.DevOps => Violet,
        KeyCategory.Payments => Amber,
        KeyCategory.Messaging => Pink,
        KeyCategory.Database => Green,
        _ => Color.FromArgb(0x9F, 0xB3, 0xD1),
    };

    public static string CategoryLabel(KeyCategory category) => category switch
    {
        KeyCategory.Ai => "AI",
        KeyCategory.Cloud => "CLOUD",
        KeyCategory.DevOps => "DEV",
        KeyCategory.Payments => "PAY",
        KeyCategory.Messaging => "MSG",
        KeyCategory.Database => "DB",
        _ => "ENV",
    };

    public static string ScopeLabel(KeyScope scope) => scope switch
    {
        KeyScope.User => "USER",
        KeyScope.Machine => "MACHINE",
        _ => "SESSION",
    };

    public static string ScopeDescription(KeyScope scope) => scope switch
    {
        KeyScope.User => "User environment — persisted for this Windows account",
        KeyScope.Machine => "Machine environment — persisted for all users",
        _ => "Session only — inherited by this process, not persisted",
    };

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, RectangleF r, float radius, Color fill, Color? border = null, float borderWidth = 1f)
    {
        using var path = RoundRect(r, radius);
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (border is { } bc && borderWidth > 0)
        {
            using var p = new Pen(bc, borderWidth);
            g.DrawPath(p, path);
        }
    }

    public static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color top, Color bottom, Color? border = null, float borderWidth = 1f)
    {
        using var path = RoundRect(r, radius);
        using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f)) g.FillPath(b, path);
        if (border is { } bc && borderWidth > 0)
        {
            using var p = new Pen(bc, borderWidth);
            g.DrawPath(p, path);
        }
    }

    public static void DrawRoundOutline(Graphics g, RectangleF r, float radius, Color color, float width)
    {
        using var path = RoundRect(r, radius);
        using var p = new Pen(color, width);
        g.DrawPath(p, path);
    }

    private static readonly StringFormat Typo = new(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces,
        Trimming = StringTrimming.None,
    };

    public static void Text(Graphics g, string? text, Font font, Color color, float x, float y)
    {
        if (string.IsNullOrEmpty(text)) return;
        using var b = new SolidBrush(color);
        g.DrawString(text, font, b, x, y, Typo);
    }

    public static void TextCentered(Graphics g, string? text, Font font, Color color, RectangleF area)
    {
        if (string.IsNullOrEmpty(text)) return;
        var size = g.MeasureString(text, font, 10000, Typo);
        float lineHeight = font.GetHeight(g);
        using var b = new SolidBrush(color);
        g.DrawString(text, font, b, area.X + (area.Width - size.Width) / 2f, area.Y + (area.Height - lineHeight) / 2f, Typo);
    }

    public static void TextRight(Graphics g, string? text, Font font, Color color, float rightX, float y)
    {
        if (string.IsNullOrEmpty(text)) return;
        var w = Measure(g, text, font);
        Text(g, text, font, color, rightX - w, y);
    }

    public static float Measure(Graphics g, string text, Font font)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return g.MeasureString(text, font, 10000, Typo).Width;
    }

    /// <summary>Letter-spaced small-caps style label. Returns the width drawn.</summary>
    public static float Spaced(Graphics g, string text, Font font, Color color, float x, float y, float spacing)
    {
        using var b = new SolidBrush(color);
        float cx = x;
        foreach (var ch in text)
        {
            var s = ch.ToString();
            g.DrawString(s, font, b, cx, y, Typo);
            cx += Measure(g, s, font) + spacing;
        }
        return cx - x;
    }

    public static float SpacedWidth(Graphics g, string text, Font font, float spacing)
    {
        float w = 0;
        foreach (var ch in text) w += Measure(g, ch.ToString(), font) + spacing;
        return Math.Max(0, w - spacing);
    }

    public static string Ellipsize(Graphics g, string text, Font font, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || Measure(g, text, font) <= maxWidth) return text;
        const string dots = "…";
        if (maxWidth <= Measure(g, dots, font)) return dots;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            var candidate = text[..mid].TrimEnd() + dots;
            if (Measure(g, candidate, font) <= maxWidth) lo = mid; else hi = mid - 1;
        }
        return text[..lo].TrimEnd() + dots;
    }

    /// <summary>Middle-ellipsis for paths so the drive and file name stay visible.</summary>
    public static string EllipsizePath(Graphics g, string path, Font font, float maxWidth)
    {
        if (string.IsNullOrEmpty(path) || Measure(g, path, font) <= maxWidth) return path;
        var root = Path.GetPathRoot(path) ?? string.Empty;
        var name = Path.GetFileName(path);
        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        if (root.Length > 0 && dir.Length > root.Length) dir = dir[root.Length..].TrimStart('\\', '/');
        var parts = dir.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return Ellipsize(g, path, font, maxWidth);
        for (int keep = parts.Length - 1; keep >= 0; keep--)
        {
            var tail = keep == 0 ? name : string.Join("\\", parts[^keep..]) + "\\" + name;
            var candidate = root + "…\\" + tail;
            if (Measure(g, candidate, font) <= maxWidth) return candidate;
        }
        return root + "…\\" + Ellipsize(g, name, font, Math.Max(10, maxWidth - Measure(g, root + "…\\", font)));
    }

    public static LinearGradientBrush AccentBrush(RectangleF r) =>
        new(new RectangleF(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height)), Blue, Cyan, 45f);
}
