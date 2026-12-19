using System.Text;

namespace SitemapMetaScanner;

public static class Report
{
    private static readonly string[] Columns = ["description", "canonical", "og:title", "og:description", "og:image", "robots"];

    public static string ToCsv(IEnumerable<PageMeta> pages)
    {
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(',', new[] { "url", "status", "title" }.Concat(Columns)));
        foreach (var page in pages)
        {
            var cells = new[] { page.Url, page.StatusCode.ToString(), page.Title ?? "" }
                .Concat(Columns.Select(c => page.Meta.GetValueOrDefault(c) ?? ""));
            csv.AppendLine(string.Join(',', cells.Select(Escape)));
        }

        return csv.ToString();
    }

    private static string Escape(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
