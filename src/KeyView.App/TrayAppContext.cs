using KeyView.App.UI;
using KeyView.Core.Scanning;

namespace KeyView.App;

/// <summary>Owns the orb, the panel, the tray icon and the periodic local scan loop.</summary>
internal sealed class TrayAppContext : ApplicationContext
{
    private readonly KeyViewScanner _scanner = new();
    private readonly AppStateStore _store = new();
    private readonly OrbForm _orb;
    private readonly PanelForm _panel;
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private AboutForm? _about;
    private bool _scanning;
    private bool _exiting;

    public TrayAppContext()
    {
        var state = _store.Load();
        Point? start = state.OrbX is int x && state.OrbY is int y ? new Point(x, y) : null;

        _orb = new OrbForm(start);
        _panel = new PanelForm();

        _orb.Clicked += (_, _) => TogglePanel();
        _orb.RescanRequested += (_, _) => _ = RunScanAsync();
        _orb.AboutRequested += (_, _) => ShowAbout();
        _orb.ExitRequested += (_, _) => ExitApp();
        _orb.Moved += (_, _) => _store.Save(new AppState { OrbX = _orb.Left, OrbY = _orb.Top });
        _panel.RescanRequested += (_, _) => _ = RunScanAsync();

        _tray = new NotifyIcon
        {
            Icon = BrandAssets.LoadAppIcon() ?? SystemIcons.Application,
            Text = "Key-View by Ionity Global",
            Visible = true,
            ContextMenuStrip = BuildTrayMenu(),
        };
        _tray.DoubleClick += (_, _) => TogglePanel();

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _refreshTimer.Tick += (_, _) => _ = RunScanAsync();
        _refreshTimer.Start();

        _orb.Show();
        _ = RunScanAsync();
    }

    private ContextMenuStrip BuildTrayMenu()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()),
            BackColor = Theme.Card,
            ForeColor = Theme.Ink,
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9f),
        };
        menu.Items.Add("Open Key-View", null, (_, _) => TogglePanel());
        menu.Items.Add("Rescan now", null, (_, _) => _ = RunScanAsync());
        menu.Items.Add("About Key-View", null, (_, _) => ShowAbout());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Key-View", null, (_, _) => ExitApp());
        return menu;
    }

    private void TogglePanel()
    {
        if (_panel.Visible)
        {
            _panel.Hide();
            return;
        }
        _panel.ShowNear(_orb.Bounds);
        _ = RunScanAsync();
    }

    private async Task RunScanAsync()
    {
        if (_scanning || _exiting) return;
        _scanning = true;
        try
        {
            _orb.SetScanning();
            _panel.SetScanning();
            var report = await Task.Run(() => _scanner.Scan());
            if (_exiting) return;
            _orb.SetReport(report);
            _panel.SetReport(report);
            var text = $"Key-View · {report.TotalCredentialCount} key{(report.TotalCredentialCount == 1 ? "" : "s")} · {report.ActiveConnectorCount} CLI active";
            _tray.Text = text.Length > 63 ? text[..63] : text;
        }
        catch (Exception ex)
        {
            if (_exiting) return;
            _orb.SetError();
            _panel.SetError("Scan failed: " + ex.Message);
        }
        finally
        {
            _scanning = false;
        }
    }

    private void ShowAbout()
    {
        if (_about is { IsDisposed: false })
        {
            _about.Show();
            _about.BringToFront();
            _about.Activate();
            return;
        }
        _about = new AboutForm();
        _about.FormClosed += (_, _) => _about = null;
        _about.Show();
        _about.BringToFront();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        _store.Save(new AppState { OrbX = _orb.Left, OrbY = _orb.Top });
        _refreshTimer.Stop();
        _refreshTimer.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _panel.Hide();
        _panel.CloseForExit();
        _about?.Close();
        _orb.Close();
        ExitThread();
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
