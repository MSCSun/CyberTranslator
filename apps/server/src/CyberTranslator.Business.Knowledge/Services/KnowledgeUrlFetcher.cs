using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Services.Parsers;
using System.Net;
using CyberTranslator.Business.Knowledge.Options;
using HtmlAgilityPack;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class KnowledgeUrlFetcher : IKnowledgeUrlFetcher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeUrlFetcher> _logger;

    public KnowledgeUrlFetcher(
        IHttpClientFactory httpClientFactory,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeUrlFetcher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<FetchedPage> FetchAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("URL 必须是 http/https 绝对地址。");

        EnsureHostAllowed(uri.Host);
        return await DownloadAsync(uri, ct);
    }

    public async Task<IReadOnlyList<FetchedPage>> CrawlAsync(
        string seedUrl, string allowedHost, int maxDepth, int maxPages, CancellationToken ct)
    {
        allowedHost = allowedHost.Trim().ToLowerInvariant();
        EnsureHostAllowed(allowedHost);

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<FetchedPage>();
        var queue = new Queue<(Uri Uri, int Depth)>();
        if (!Uri.TryCreate(seedUrl, UriKind.Absolute, out var seed))
            throw new InvalidOperationException("无效 SeedUrl。");
        queue.Enqueue((seed, 0));

        while (queue.Count > 0 && results.Count < maxPages)
        {
            ct.ThrowIfCancellationRequested();
            var (uri, depth) = queue.Dequeue();
            var key = uri.GetLeftPart(UriPartial.Path).TrimEnd('/').ToLowerInvariant();
            if (!visited.Add(key)) continue;
            if (!string.Equals(uri.Host, allowedHost, StringComparison.OrdinalIgnoreCase))
                continue;

            FetchedPage page;
            try
            {
                page = await DownloadAsync(uri, ct);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Crawl skip {Url}", uri);
                continue;
            }

            results.Add(page);
            if (depth >= maxDepth) continue;

            foreach (var link in ExtractLinks(page.Html, uri))
            {
                if (!string.Equals(link.Host, allowedHost, StringComparison.OrdinalIgnoreCase))
                    continue;
                var linkKey = link.GetLeftPart(UriPartial.Path).TrimEnd('/').ToLowerInvariant();
                if (visited.Contains(linkKey)) continue;
                queue.Enqueue((link, depth + 1));
            }
        }

        return results;
    }

    private async Task<FetchedPage> DownloadAsync(Uri uri, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(nameof(KnowledgeUrlFetcher));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.TryAddWithoutValidation("User-Agent", "CyberTranslator-KnowledgeBot/1.0");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectKeepVerb
            or HttpStatusCode.RedirectMethod or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
        {
            // HttpClient should follow redirects by default; keep for clarity
        }

        response.EnsureSuccessStatusCode();
        var media = response.Content.Headers.ContentType?.MediaType ?? "";
        if (!media.Contains("html", StringComparison.OrdinalIgnoreCase) &&
            !media.Contains("text", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(media))
            throw new InvalidOperationException($"不支持的内容类型：{media}");

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var limited = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
        {
            total += read;
            if (total > _options.UrlMaxBytes)
                throw new InvalidOperationException($"页面超过体积上限 {_options.UrlMaxBytes} 字节。");
            limited.Write(buffer, 0, read);
        }

        var html = System.Text.Encoding.UTF8.GetString(limited.ToArray());
        // 验证可抽正文
        var parsed = HtmlDocumentParser.ParseHtml(html, uri.Host);
        var finalUrl = response.RequestMessage?.RequestUri?.AbsoluteUri ?? uri.AbsoluteUri;
        return new FetchedPage(finalUrl, parsed.Title, html);
    }

    private static IEnumerable<Uri> ExtractLinks(string html, Uri baseUri)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var nodes = doc.DocumentNode.SelectNodes("//a[@href]") ?? Enumerable.Empty<HtmlNode>();
        foreach (var a in nodes)
        {
            var href = a.GetAttributeValue("href", "");
            if (string.IsNullOrWhiteSpace(href)) continue;
            if (href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!Uri.TryCreate(baseUri, href, out var abs)) continue;
            if (abs.Scheme is not ("http" or "https")) continue;
            yield return abs;
        }
    }

    private void EnsureHostAllowed(string host)
    {
        host = host.Trim().ToLowerInvariant();
        var allow = (_options.UrlHostAllowlist ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(h => h.ToLowerInvariant())
            .ToList();
        if (allow.Count == 0) return;
        if (!allow.Any(a => host == a || host.EndsWith("." + a, StringComparison.Ordinal)))
            throw new InvalidOperationException($"主机 {host} 不在 UrlHostAllowlist 白名单中。");
    }
}
