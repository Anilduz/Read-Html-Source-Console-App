using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SitemapMetaScanner;

public sealed record PageMeta(string Url, int StatusCode, string? Title, IReadOnlyDictionary<string, string> Meta);

/// <summary>Reads a sitemap (or sitemap index), downloads every page concurrently and extracts SEO meta tags.</summary>
public sealed partial class Scanner(HttpClient http, int maxConcurrency = 8, int maxPages = 1000)
{
    private static readonly XNamespace Sm = "http://www.sitemaps.org/schemas/sitemap/0.9";

    public async Task<IReadOnlyList<PageMeta>> ScanAsync(Uri sitemap, IProgress<PageMeta>? progress = null, CancellationToken ct = default)
    {
        var urls = await ReadSitemapAsync(sitemap, ct);
        using var gate = new SemaphoreSlim(maxConcurrency);

        var tasks = urls.Take(maxPages).Select(async url =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var page = await FetchAsync(url, ct);
                progress?.Report(page);
                return page;
            }
            finally
            {
                gate.Release();
            }
        });

        return await Task.WhenAll(tasks);
    }

    /// <summary>Follows nested sitemap indexes and returns page URLs.</summary>
    internal async Task<IReadOnlyList<Uri>> ReadSitemapAsync(Uri sitemap, CancellationToken ct)
    {
        var xml = XDocument.Parse(await http.GetStringAsync(sitemap, ct));
        var root = xml.Root ?? throw new InvalidDataException("Empty sitemap.");

        var locations = root.Descendants(Sm + "loc").Select(l => new Uri(l.Value.Trim())).ToList();
        if (root.Name.LocalName != "sitemapindex")
        {
            return locations;
        }

        var nested = await Task.WhenAll(locations.Select(l => ReadSitemapAsync(l, ct)));
        return nested.SelectMany(x => x).Distinct().ToList();
    }

    private async Task<PageMeta> FetchAsync(Uri url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                return new PageMeta(url.ToString(), (int)response.StatusCode, null, new Dictionary<string, string>());
            }

            var html = await response.Content.ReadAsStringAsync(ct);
            return ParseHtml(url.ToString(), (int)response.StatusCode, html);
        }
        catch (HttpRequestException ex)
        {
            return new PageMeta(url.ToString(), (int)(ex.StatusCode ?? 0), null, new Dictionary<string, string>());
        }
    }

    /// <summary>Extracts &lt;title&gt;, description, canonical and Open Graph / Twitter meta tags.</summary>
    internal static PageMeta ParseHtml(string url, int status, string html)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match tag in MetaTag().Matches(html))
        {
            var attributes = Attribute().Matches(tag.Value)
                .ToDictionary(a => a.Groups["name"].Value.ToLowerInvariant(), a => WebUtility.HtmlDecode(a.Groups["value"].Value));
            var key = attributes.GetValueOrDefault("property") ?? attributes.GetValueOrDefault("name");
            if (key is not null && attributes.TryGetValue("content", out var content)
                && (key.StartsWith("og:", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("twitter:", StringComparison.OrdinalIgnoreCase)
                    || key is "description" or "robots" or "keywords"))
            {
                meta.TryAdd(key, content);
            }
        }

        if (CanonicalTag().Match(html) is { Success: true } canonical)
        {
            meta.TryAdd("canonical", canonical.Groups["href"].Value);
        }

        var title = TitleTag().Match(html) is { Success: true } t ? WebUtility.HtmlDecode(t.Groups["title"].Value.Trim()) : null;
        return new PageMeta(url, status, title, meta);
    }

    [GeneratedRegex(@"<meta\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTag();

    [GeneratedRegex(@"(?<name>[\w:-]+)\s*=\s*[""'](?<value>[^""']*)[""']")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"<link\b[^>]*rel\s*=\s*[""']canonical[""'][^>]*href\s*=\s*[""'](?<href>[^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex CanonicalTag();

    [GeneratedRegex(@"<title[^>]*>(?<title>.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleTag();
}
