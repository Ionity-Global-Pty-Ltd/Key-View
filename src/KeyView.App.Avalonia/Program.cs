using Avalonia;
using KeyView.Core.Scanning;

namespace KeyView.Avalonia;

internal static class AppInfo
{
    public const string Name = "Key-View";
    public const string Publisher = "Ionity Global (Pty) Ltd";
    public const string Version = "1.1.0";
    public const string Codename = "Smart Detection";
    public const string SiteUrl = "https://key-scan.ionity.co.za";
    public const string RepoUrl = "https://github.com/Ionity-Global-Pty-Ltd/Key-View";
    public const string CertificateUrl = RepoUrl + "/blob/main/OPEN-SOURCE-CERTIFICATE.md";
    public const string LicenseUrl = RepoUrl + "/blob/main/LICENSE";
}

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--version", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine($"{AppInfo.Name} by {AppInfo.Publisher} v{AppInfo.Version} ({AppInfo.Codename}) — Linux/cross-platform build — MIT License");
            return 0;
        }

        if (args.Any(a => a.Equals("--scan", StringComparison.OrdinalIgnoreCase)))
        {
            var report = new KeyViewScanner().Scan();
            Console.WriteLine(KeyViewScanner.ToJson(report));
            return 0;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
