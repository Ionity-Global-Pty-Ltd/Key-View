using Avalonia;
using KeyView.Core.Scanning;

namespace KeyView.Avalonia;

internal static class AppInfo
{
    public const string Name = "Key-View";
    public const string Publisher = "Ionity Global (Pty) Ltd";
    public const string Version = "1.3.0";
    public const string Codename = "Shadow AI & Posture";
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

        if (args.Any(a => a.Equals("--mcp", StringComparison.OrdinalIgnoreCase)))
        {
            string? line;
            while ((line = Console.In.ReadLine()) is not null)
            {
                var response = KeyView.Mcp.McpHandler.HandleLine(line, () => new KeyViewScanner().Scan());
                if (response is not null) { Console.Out.WriteLine(response); Console.Out.Flush(); }
            }
            return 0;
        }

        var reportArg = Array.FindIndex(args, a => a.Equals("--report", StringComparison.OrdinalIgnoreCase));
        if (reportArg >= 0)
        {
            var report = new KeyViewScanner().Scan();
            var md = KeyView.Core.Reporting.ReportWriter.BuildMarkdown(report);
            if (reportArg + 1 < args.Length) { var path = args[reportArg + 1]; File.WriteAllText(path, md); Console.WriteLine($"Report written to {path}"); }
            else Console.WriteLine(md);
            return 0;
        }

        var sftArg = Array.FindIndex(args, a => a.Equals("--export-sft", StringComparison.OrdinalIgnoreCase));
        if (sftArg >= 0)
        {
            var report = new KeyViewScanner().Scan();
            var dir = sftArg + 1 < args.Length ? args[sftArg + 1] : null;
            var (path, count) = KeyView.Core.Intelligence.NeuromathwayEngine.ExportDeidentifiedSftDataset(report, dir);
            Console.WriteLine($"Exported {count} POPIA de-identified SFT/LoRA records to {path}");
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
