using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using KeyView.Core.Models;

namespace KeyView.Avalonia;

/// <summary>Key-View obsidian / sapphire-cyan palette + drawing helpers for the Avalonia build.</summary>
internal static class T
{
    public static readonly Color Bg = Color.Parse("#05070e");
    public static readonly Color PanelTop = Color.Parse("#0e1427");
    public static readonly Color PanelBottom = Color.Parse("#090d1a");
    public static readonly Color Card = Color.Parse("#0f1729");
    public static readonly Color CardHi = Color.Parse("#152038");
    public static readonly Color RowSel = Color.Parse("#122442");
    public static readonly Color Stroke = Color.Parse("#20304e");
    public static readonly Color StrokeHi = Color.Parse("#2f4a78");
    public static readonly Color Ink = Color.Parse("#eaf2ff");
    public static readonly Color Muted = Color.Parse("#8fa3c4");
    public static readonly Color Dim = Color.Parse("#5d7092");
    public static readonly Color Blue = Color.Parse("#3366ff");
    public static readonly Color Cyan = Color.Parse("#00d2ff");
    public static readonly Color Green = Color.Parse("#2ee6a6");
    public static readonly Color Amber = Color.Parse("#ffb454");
    public static readonly Color Pink = Color.Parse("#ff5c8a");
    public static readonly Color Violet = Color.Parse("#9b7bff");
    public static readonly Color SshColor = Color.Parse("#b18cff");
    public static readonly Color CertColor = Color.Parse("#ffb454");
    public static readonly Color EnvFileColor = Color.Parse("#2ee6a6");

    public static Color A(Color c, int alpha) => Color.FromArgb((byte)Math.Clamp(alpha, 0, 255), c.R, c.G, c.B);
    public static IBrush B(Color c) => new ImmutableSolidColorBrush(c);
    public static IPen P(Color c, double width) => new Pen(new ImmutableSolidColorBrush(c), width);

    private static readonly FontFamily MonoFamily = new("Cascadia Mono, Consolas, DejaVu Sans Mono, Liberation Mono, monospace");
    private static readonly FontFamily UiFamily = FontFamily.Default;

    public static FormattedText Ft(string text, double size, Color color, FontWeight? weight = null, bool mono = false) =>
        new(text ?? string.Empty, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(mono ? MonoFamily : UiFamily, FontStyle.Normal, weight ?? FontWeight.Normal), size, B(color));

    public static double Measure(string text, double size, FontWeight? weight = null, bool mono = false) =>
        string.IsNullOrEmpty(text) ? 0 : Ft(text, size, Ink, weight, mono).Width;

    public static void Text(DrawingContext ctx, string? text, double size, Color color, double x, double y, FontWeight? weight = null, bool mono = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        ctx.DrawText(Ft(text, size, color, weight, mono), new Point(x, y));
    }

    public static void TextCentered(DrawingContext ctx, string? text, double size, Color color, Rect area, FontWeight? weight = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        var ft = Ft(text, size, color, weight);
        ctx.DrawText(ft, new Point(area.X + (area.Width - ft.Width) / 2, area.Y + (area.Height - ft.Height) / 2));
    }

    public static void TextRight(DrawingContext ctx, string? text, double size, Color color, double rightX, double y, FontWeight? weight = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        var ft = Ft(text, size, color, weight);
        ctx.DrawText(ft, new Point(rightX - ft.Width, y));
    }

    /// <summary>Letter-spaced small-caps label; returns the width drawn.</summary>
    public static double Spaced(DrawingContext ctx, string text, double size, Color color, double x, double y, double spacing, FontWeight? weight = null)
    {
        double cx = x;
        foreach (var ch in text)
        {
            var s = ch.ToString();
            var ft = Ft(s, size, color, weight ?? FontWeight.Bold);
            ctx.DrawText(ft, new Point(cx, y));
            cx += ft.Width + spacing;
        }
        return cx - x;
    }

    public static string Ellipsize(string text, double size, double maxWidth, FontWeight? weight = null, bool mono = false)
    {
        if (string.IsNullOrEmpty(text) || Measure(text, size, weight, mono) <= maxWidth) return text;
        const string dots = "…";
        if (maxWidth <= Measure(dots, size, weight, mono)) return dots;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            var candidate = text[..mid].TrimEnd() + dots;
            if (Measure(candidate, size, weight, mono) <= maxWidth) lo = mid; else hi = mid - 1;
        }
        return text[..lo].TrimEnd() + dots;
    }

    public static string EllipsizePath(string path, double size, double maxWidth)
    {
        if (string.IsNullOrEmpty(path) || Measure(path, size, null, true) <= maxWidth) return path;
        var root = Path.GetPathRoot(path) ?? string.Empty;
        var name = Path.GetFileName(path);
        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        if (root.Length > 0 && dir.Length > root.Length) dir = dir[root.Length..].TrimStart('\\', '/');
        var parts = dir.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return Ellipsize(path, size, maxWidth, null, true);
        for (int keep = parts.Length - 1; keep >= 0; keep--)
        {
            var tail = keep == 0 ? name : string.Join("/", parts[^keep..]) + "/" + name;
            var candidate = root + "…/" + tail;
            if (Measure(candidate, size, null, true) <= maxWidth) return candidate;
        }
        return root + "…/" + name;
    }

    public static void FillRound(DrawingContext ctx, Rect r, double radius, Color fill, Color? border = null, double borderWidth = 1)
    {
        var brush = B(fill);
        IPen? pen = border is { } bc && borderWidth > 0 ? P(bc, borderWidth) : null;
        ctx.DrawRectangle(brush, pen, new RoundedRect(r, radius, radius));
    }

    public static void FillRoundGradient(DrawingContext ctx, Rect r, double radius, Color top, Color bottom, Color? border = null, double borderWidth = 1)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(top, 0),
                new GradientStop(bottom, 1),
            },
        };
        IPen? pen = border is { } bc && borderWidth > 0 ? P(bc, borderWidth) : null;
        ctx.DrawRectangle(brush, pen, new RoundedRect(r, radius, radius));
    }

    public static void OutlineRound(DrawingContext ctx, Rect r, double radius, Color color, double width) =>
        ctx.DrawRectangle(null, P(color, width), new RoundedRect(r, radius, radius));

    public static Color CategoryColor(KeyCategory c) => c switch
    {
        KeyCategory.Ai => Cyan,
        KeyCategory.Cloud => Color.Parse("#4d8dff"),
        KeyCategory.DevOps => Violet,
        KeyCategory.Payments => Amber,
        KeyCategory.Messaging => Pink,
        KeyCategory.Database => Green,
        _ => Color.Parse("#9fb3d1"),
    };

    public static string CategoryLabel(KeyCategory c) => c switch
    {
        KeyCategory.Ai => "AI",
        KeyCategory.Cloud => "CLOUD",
        KeyCategory.DevOps => "DEV",
        KeyCategory.Payments => "PAY",
        KeyCategory.Messaging => "MSG",
        KeyCategory.Database => "DB",
        _ => "ENV",
    };

    public static string ScopeLabel(KeyScope s) => s switch { KeyScope.User => "USER", KeyScope.Machine => "MACHINE", _ => "SESSION" };
    public static string ScopeDescription(KeyScope s) => s switch
    {
        KeyScope.User => "User environment — persisted for this Windows/Linux account",
        KeyScope.Machine => "Machine environment — persisted for all users",
        _ => "Session only — inherited by this process, not persisted",
    };
}
