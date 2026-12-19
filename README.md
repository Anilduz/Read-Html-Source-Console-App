# SitemapMetaScanner

[![CI](https://github.com/Anilduz/Read-Html-Source-Console-App/actions/workflows/ci.yml/badge.svg)](https://github.com/Anilduz/Read-Html-Source-Console-App/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)

A small SEO audit tool: give it a sitemap, it downloads every page concurrently and reports titles,
meta descriptions, canonical URLs and Open Graph tags as CSV or JSON.

```bash
dotnet run --project src/SitemapMetaScanner -- https://example.com/sitemap.xml report.csv --concurrency 8
```

```text
[   1] 200 https://example.com/
[   2] 200 https://example.com/products
[   3] 404 https://example.com/old-page
…
128 pages scanned, 7 without a meta description. Report: /home/me/report.csv
```

## What it does

- Reads `urlset` sitemaps and follows nested `sitemapindex` files
- Fetches pages in parallel with a configurable concurrency limit (`SemaphoreSlim`) and graceful Ctrl+C cancellation
- Extracts `<title>`, `description`, `robots`, `canonical`, `og:*` and `twitter:*` tags
- Writes an Excel-friendly CSV (properly escaped) or JSON
- Prints a summary of pages missing a meta description

## Test

```bash
dotnet test
```

Tests use a fake `HttpMessageHandler`, so no network is needed.

## History

This started as an experiment with `async`/`await` and raw `HttpWebRequest` for reading HTML sources, and was later
rewritten with `HttpClient`, `XDocument` and source-generated regular expressions.
