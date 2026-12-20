using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using KeyView.Core.Scanning;

namespace KeyView.Avalonia;

/// <summary>Owns the orb window, panel window, About window, tray icon and the 30-second scan loop.</summary>
public sealed class DesktopController
{
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private readonly KeyViewScanner _scanner = new();
    private readonly OrbWindow _orbWindow;
    private readonly PanelWindow _panelWindow;
    private readonly DispatcherTimer _timer;
    private AboutWindow? _about;
    private bool _scanning;
    private bool _exiting;
    private readonly string _statePath;

    public OrbWindow OrbWindow => _orbWindow;

    public DesktopController(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _desktop = desktop;

        var statePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeyView", "state.json");
        _statePath = statePath;
        PixelPoint? start = null;
        try
        {
            if (File.Exists(statePath))
            {
                var st = JsonSerializer.Deserialize<AppState>(File.ReadAllText(statePath));
                if (st?.OrbX is int x && st.OrbY is int y) start = new PixelPoint(x, y);
            }
        }
        catch { /* ignore */ }

        _orbWindow = new OrbWindow(start);
        _panelWindow = new PanelWindow();

        _orbWindow.Orb.Clicked += (_, _) => TogglePanel();
        _orbWindow.Orb.RescanRequested += (_, _) => _ = RunScanAsync();
        _orbWindow.Orb.AboutRequested += (_, _) => ShowAbout();
        _orbWindow.Orb.ExitRequested += (_, _) => ExitApp();
        _orbWindow.Orb.Moved += (_, _) => SaveState();
        _panelWindow.Panel.RescanRequested += (_, _) => _ = RunScanAsync();
        _orbWindow.Closing += (_, e) => { if (!_exiting) { e.Cancel = true; _orbWindow.Hide(); } };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) => _ = RunScanAsync();
    }

    public void Start()
    {
        _orbWindow.Show();
        SetupTray();
        _timer.Start();
        _ = RunScanAsync();
    }

    private void SetupTray()
    {
        try
        {
            var menu = new NativeMenu();
            var open = new NativeMenuItem("Open Key-View");
            open.Click += (_, _) => TogglePanel();
            var rescan = new NativeMenuItem("Rescan now");
            rescan.Click += (_, _) => _ = RunScanAsync();
            var about = new NativeMenuItem("About Key-View");
            about.Click += (_, _) => ShowAbout();
            var exit = new NativeMenuItem("Exit Key-View");
            exit.Click += (_, _) => ExitApp();
            menu.Items.Add(open);
            menu.Items.Add(rescan);
            menu.Items.Add(about);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exit);

            var tray = new TrayIcon
            {
                ToolTipText = "Key-View by Ionity Global",
                Menu = menu,
                Icon = LoadWindowIcon(),
            };
            tray.Clicked += (_, _) => TogglePanel();
            var icons = new TrayIcons { tray };
            TrayIcon.SetIcons(Application.Current!, icons);
        }
        catch { /* tray is optional — orb still works */ }
    }

    private static WindowIcon? LoadWindowIcon()
    {
        try
        {
            using var s = AssetLoader.Open(new Uri("avares://keyview/Assets/keyview.ico"));
            return new WindowIcon(s);
        }
        catch
        {
            try
            {
                using var s = AssetLoader.Open(new Uri("avares://keyview/Assets/keyview-orb-64.png"));
                return new WindowIcon(s);
            }
            catch { return null; }
        }
    }

    private void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            var json = JsonSerializer.Serialize(new AppState { OrbX = _orbWindow.Position.X, OrbY = _orbWindow.Position.Y });
            File.WriteAllText(_statePath, json);
        }
        catch { /* best effort */ }
    }

    private void TogglePanel()
    {
        if (_panelWindow.IsVisible)
        {
            _panelWindow.Hide();
            return;
        }
        _panelWindow.Panel.ResetForShow();
        _panelWindow.ShowNear(_orbWindow);
        _ = RunScanAsync();
    }

    private async Task RunScanAsync()
    {
        if (_scanning || _exiting) return;
        _scanning = true;
        try
        {
            _orbWindow.Orb.SetScanning();
            _panelWindow.Panel.SetScanning();
            var report = await Task.Run(() => _scanner.Scan());
            if (_exiting) return;
            _orbWindow.Orb.SetReport(report);
            _panelWindow.Panel.SetReport(report);
        }
        catch (Exception ex)
        {
            if (_exiting) return;
            _orbWindow.Orb.SetError();
            _panelWindow.Panel.SetError("Scan failed: " + ex.Message);
        }
        finally { _scanning = false; }
    }

    private void ShowAbout()
    {
        if (_about is { IsVisible: true })
        {
            _about.Activate();
            return;
        }
        _about = new AboutWindow();
        _about.Closed += (_, _) => _about = null;
        _about.Show();
        _about.Activate();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        SaveState();
        _timer.Stop();
        _about?.Close();
        _panelWindow.CloseForExit();
        _orbWindow.Close();
        _desktop.Shutdown();
    }

    private sealed class AppState
    {
        public int? OrbX { get; set; }
        public int? OrbY { get; set; }
    }
}

/// <summary>Transparent, borderless, always-on-top window hosting the panel control.</summary>
public sealed class PanelWindow : Window
{
    public PanelControl Panel { get; }
    private bool _allowClose;

    public PanelWindow()
    {
        Width = PanelControl.LogicalW;
        Height = PanelControl.LogicalH;
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None };
        WindowStartupLocation = WindowStartupLocation.Manual;
        Panel = new PanelControl();
        Content = Panel;
        Closing += (_, e) =>
        {
            if (!_allowClose) { e.Cancel = true; Hide(); }
        };
    }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    public void ShowNear(Window orb)
    {
        var screen = orb.Screens.ScreenFromWindow(orb) ?? orb.Screens.Primary;
        if (screen is null) { Show(); return; }
        var wa = screen.WorkingArea;
        double scaling = screen.Scaling <= 0 ? 1 : screen.Scaling;
        int w = (int)(PanelControl.LogicalW * scaling);
        int h = (int)(PanelControl.LogicalH * scaling);
        int gap = (int)(12 * scaling);
        int x = orb.Position.X - w - gap;
        if (x < wa.X + 8) x = orb.Position.X + (int)(96 * scaling) + gap;
        x = Math.Clamp(x, wa.X + 8, Math.Max(wa.X + 8, wa.Right - w - 8));
        int y = orb.Position.Y + (int)(48 * scaling) - h / 2;
        y = Math.Clamp(y, wa.Y + 8, Math.Max(wa.Y + 8, wa.Bottom - h - 8));
        Position = new PixelPoint(x, y);
        Show();
        Activate();
    }
}

/// <summary>Small About card (custom painted) for the Avalonia build.</summary>
public sealed class AboutWindow : Window
{
    public AboutWindow()
    {
        Width = 440;
        Height = 452;
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None };
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new AboutControl();
    }
}

public sealed class AboutControl : Control
{
    private readonly record struct Hit(Rect Rect, int Kind, string? Url); // 0 = link, 1 = close
    private static readonly (string Label, string Url)[] Links =
    {
        ("key-scan.ionity.co.za", AppInfo.SiteUrl),
        ("GitHub repository", AppInfo.RepoUrl),
        ("Open Source Certificate", AppInfo.CertificateUrl),
        ("MIT License", AppInfo.LicenseUrl),
    };
    private readonly List<Hit> _hits = new();
    private int _hover = -1;
    private Bitmap? _orb;

    public AboutControl()
    {
        Cursor = new Cursor(StandardCursorType.Arrow);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        int hover = -1;
        for (int i = 0; i < _hits.Count; i++) if (_hits[i].Rect.Contains(p)) { hover = i; break; }
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = new Cursor(hover >= 0 ? StandardCursorType.Hand : StandardCursorType.Arrow);
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetPosition(this);
        for (int i = 0; i < _hits.Count; i++)
        {
            if (!_hits[i].Rect.Contains(p)) continue;
            if (_hits[i].Kind == 1) (TopLevel.GetTopLevel(this) as Window)?.Close();
            else if (_hits[i].Url is { } url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }
            return;
        }
    }

    public override void Render(DrawingContext ctx)
    {
        double w = 440, h = 452;
        _hits.Clear();
        T.FillRoundGradient(ctx, new Rect(0, 0, w, h), 20, T.PanelTop, T.PanelBottom);

        try
        {
            _orb ??= new Bitmap(AssetLoader.Open(new Uri("avares://keyview/Assets/keyview-orb-64.png")));
            ctx.DrawImage(_orb, new Rect(24, 22, 52, 52));
        }
        catch { ctx.DrawEllipse(T.B(T.Cyan), null, new Point(50, 48), 22, 22); }

        T.Text(ctx, "Key-View", 22, T.Ink, 90, 22, FontWeight.Bold);
        T.Text(ctx, "by Ionity Global", 11.4, T.Muted, 91, 51);
        string pill = $"v{AppInfo.Version} · MIT";
        double pw = T.Measure(pill, 9.5, FontWeight.Bold) + 20;
        var pr = new Rect(w - 24 - pw, 32, pw, 22);
        T.FillRound(ctx, pr, 11, Color.Parse("#111e38"), Color.Parse("#223d66"));
        T.TextCentered(ctx, pill, 9.5, T.Cyan, pr, FontWeight.Bold);
        ctx.DrawLine(T.P(T.Stroke, 1), new Point(22, 88), new Point(w - 22, 88));

        const string desc = "A floating KEYS orb for your Windows or Linux desktop that shows how many API, AI and token environment keys, SSH keys, certificates and .env files are on your machine — and which CLI connectors are connected. Click any row to see where it lives.";
        double dy = 102;
        foreach (var line in Wrap(desc, 12.6, w - 48)) { T.Text(ctx, line, 12.6, Color.Parse("#d5e1f5"), 24, dy); dy += 18; }

        var bullets = new (string Text, Color Dot)[]
        {
            ("Smart detection: env keys, AI keys, SSH keys, certificates & .env files", T.Cyan),
            ("100% local — values are never shown, stored or transmitted", T.Green),
            ("CLI connectors detected offline — no commands are executed", T.Violet),
            ($"Open source under the MIT License · {AppInfo.Codename}", T.Amber),
        };
        double by = 214;
        foreach (var (text, dot) in bullets)
        {
            ctx.DrawEllipse(T.B(dot), null, new Point(31, by + 7), 3, 3);
            T.Text(ctx, T.Ellipsize(text, 11.6, w - 68), 11.6, T.Muted, 44, by);
            by += 25;
        }

        T.Spaced(ctx, "LINKS", 9.4, T.Muted, 26, 330, 1.5);
        const double gap = 8, bw = (440 - 48 - gap) / 2, bh = 30;
        for (int i = 0; i < Links.Length; i++)
        {
            int col = i % 2, row = i / 2;
            var rect = new Rect(24 + col * (bw + gap), 350 + row * (bh + gap), bw, bh);
            bool hot = _hover == _hits.Count;
            T.FillRound(ctx, rect, 9, hot ? T.RowSel : T.Card, hot ? T.A(T.Cyan, 150) : T.Stroke);
            T.TextCentered(ctx, Links[i].Label, 10.6, hot ? Colors.White : T.Cyan, rect, FontWeight.Bold);
            _hits.Add(new Hit(rect, 0, Links[i].Url));
        }

        T.Text(ctx, "© 2018–2026 Antwerp Designs | Ionity Global (Pty) Ltd", 9.4, T.Dim, 24, 436);
        var closeRect = new Rect(w - 24 - 78, 428, 78, 30);
        bool ch = _hover == _hits.Count;
        T.FillRound(ctx, closeRect, 15, ch ? T.RowSel : T.Card, ch ? T.A(T.Cyan, 150) : T.Stroke);
        T.TextCentered(ctx, "Close", 10.6, T.Ink, closeRect, FontWeight.Bold);
        _hits.Add(new Hit(closeRect, 1, null));

        T.OutlineRound(ctx, new Rect(0.5, 0.5, w - 1, h - 1), 20, T.Stroke, 1);
    }

    private static List<string> Wrap(string text, double size, double maxWidth)
    {
        var lines = new List<string>();
        string line = "";
        foreach (var wd in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var cand = line.Length == 0 ? wd : line + " " + wd;
            if (T.Measure(cand, size) <= maxWidth) { line = cand; continue; }
            if (line.Length > 0) lines.Add(line);
            line = wd;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }
}
