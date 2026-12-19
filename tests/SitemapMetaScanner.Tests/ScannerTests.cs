using System.Net;

namespace SitemapMetaScanner.Tests;

public class ScannerTests
{
    private sealed class FakeSite(Dictionary<string, string> pages) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(pages.TryGetValue(request.RequestUri!.ToString(), out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    [Fact]
    public void Extracts_title_description_open_graph_and_canonical()
    {
        const string html = """
            <html><head>
              <title>Ürünler &amp; Fiyatlar</title>
              <meta name="description" content="Tüm ürünler">
              <meta property="og:title" content="OG başlık" />
              <meta content="https://example.com/a.png" property="og:image">
              <link rel="canonical" href="https://example.com/urunler">
            </head></html>
            """;

        var page = Scanner.ParseHtml("https://example.com/urunler", 200, html);

        Assert.Equal("Ürünler & Fiyatlar", page.Title);
        Assert.Equal("Tüm ürünler", page.Meta["description"]);
        Assert.Equal("OG başlık", page.Meta["og:title"]);
        Assert.Equal("https://example.com/a.png", page.Meta["og:image"]);
        Assert.Equal("https://example.com/urunler", page.Meta["canonical"]);
    }

    [Fact]
    public async Task Follows_sitemap_index_and_scans_every_page()
    {
        var site = new FakeSite(new()
        {
            ["https://example.com/sitemap.xml"] = """
                <sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                  <sitemap><loc>https://example.com/pages.xml</loc></sitemap>
                </sitemapindex>
                """,
            ["https://example.com/pages.xml"] = """
                <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                  <url><loc>https://example.com/a</loc></url>
                  <url><loc>https://example.com/missing</loc></url>
                </urlset>
                """,
            ["https://example.com/a"] = "<title>A</title><meta name=\"description\" content=\"Page A\">",
        });

        var pages = await new Scanner(new HttpClient(site)).ScanAsync(new Uri("https://example.com/sitemap.xml"));

        Assert.Equal(2, pages.Count);
        Assert.Equal("Page A", pages.Single(p => p.Url.EndsWith("/a")).Meta["description"]);
        Assert.Equal(404, pages.Single(p => p.Url.EndsWith("/missing")).StatusCode);
    }

    [Fact]
    public void Csv_escapes_commas_and_quotes()
    {
        var csv = Report.ToCsv([new PageMeta("https://x", 200, "A, \"B\"", new Dictionary<string, string>())]);

        Assert.Contains("\"A, \"\"B\"\"\"", csv);
    }
}
