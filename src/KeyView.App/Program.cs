using KeyView.Core.Scanning;

namespace KeyView.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--version", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine($"{AppInfo.Name} by {AppInfo.Publisher} v{AppInfo.Version} ({AppInfo.Codename}) — MIT License");
            return 0;
        }

        if (args.Any(a => a.Equals("--scan", StringComparison.OrdinalIgnoreCase)))
        {
            // Headless entry point: prints the metadata-only ScanReport as JSON. No secret values.
            var report = new KeyViewScanner().Scan();
            Console.WriteLine(KeyViewScanner.ToJson(report));
            return 0;
        }

        if (args.Any(a => a.Equals("--mcp", StringComparison.OrdinalIgnoreCase)))
        {
            // MCP server over stdio (JSON-RPC lines) — lets AI agents query Key-View metadata safely.
            string? line;
            while ((line = Console.In.ReadLine()) is not null)
            {
                var response = KeyView.Mcp.McpHandler.HandleLine(line, () => new KeyViewScanner().Scan());
                if (response is not null) { Console.Out.WriteLine(response); Console.Out.Flush(); }
            }
            return 0;
        }

        var reportIdx = Array.FindIndex(args, a => a.Equals("--report", StringComparison.OrdinalIgnoreCase));
        if (reportIdx >= 0)
        {
            // Writes a sanitised Markdown posture / audit report and exits.
            var report = new KeyViewScanner().Scan();
            var md = KeyView.Core.Reporting.ReportWriter.BuildMarkdown(report);
            if (reportIdx + 1 < args.Length)
            {
                var path = args[reportIdx + 1];
                File.WriteAllText(path, md);
                Console.WriteLine($"Report written to {path}");
            }
            else Console.WriteLine(md);
            return 0;
        }

        var sftIdx = Array.FindIndex(args, a => a.Equals("--export-sft", StringComparison.OrdinalIgnoreCase));
        if (sftIdx >= 0)
        {
            var report = new KeyViewScanner().Scan();
            var dir = sftIdx + 1 < args.Length ? args[sftIdx + 1] : null;
            var (path, count) = KeyView.Core.Intelligence.NeuromathwayEngine.ExportDeidentifiedSftDataset(report, dir);
            Console.WriteLine($"Exported {count} POPIA de-identified SFT/LoRA records to {path}");
            return 0;
        }

        ApplicationConfiguration.Initialize();

        var previewIndex = Array.FindIndex(args, a => a.Equals("--preview", StringComparison.OrdinalIgnoreCase));
        if (previewIndex >= 0)
        {
            // Offline visual smoke test with sample data: KeyView.App.exe --preview <outputDir>
            var dir = previewIndex + 1 < args.Length ? args[previewIndex + 1] : Path.Combine(Path.GetTempPath(), "keyview-preview");
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try
            {
                PreviewRenderer.Render(dir);
                Console.WriteLine($"Preview screenshots written to {dir}");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        using var single = new Mutex(initiallyOwned: true, "Ionity.KeyView.SingleInstance", out bool isFirst);
        if (!isFirst) return 0;

        Application.Run(new TrayAppContext());
        return 0;
    }
}
