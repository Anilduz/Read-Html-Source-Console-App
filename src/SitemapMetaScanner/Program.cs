using System.Text;
using System.Text.Json;
using SitemapMetaScanner;

// Usage: dotnet run --project src/SitemapMetaScanner -- <sitemap-url> [output.csv|output.json] [--concurrency 8]
if (args.Length == 0 || !Uri.TryCreate(args[0], UriKind.Absolute, out var sitemap))
{
    Console.Error.WriteLine("Usage: SitemapMetaScanner <sitemap-url> [output.csv|output.json] [--concurrency N]");
    return 1;
}

var output = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : "meta-report.csv";
var concurrency = args.SkipWhile(a => a != "--concurrency").Skip(1).Select(int.Parse).FirstOrDefault(8);

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("SitemapMetaScanner/1.0");

var scanner = new Scanner(http, concurrency);
var done = 0;
var progress = new Progress<PageMeta>(p => Console.WriteLine($"[{Interlocked.Increment(ref done),4}] {p.StatusCode} {p.Url}"));

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var pages = await scanner.ScanAsync(sitemap, progress, cts.Token);

if (output.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
{
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(pages, new JsonSerializerOptions { WriteIndented = true }));
}
else
{
    await File.WriteAllTextAsync(output, Report.ToCsv(pages), Encoding.UTF8);
}

var missing = pages.Count(p => p.StatusCode == 200 && !p.Meta.ContainsKey("description"));
Console.WriteLine($"\n{pages.Count} pages scanned, {missing} without a meta description. Report: {Path.GetFullPath(output)}");
return 0;
