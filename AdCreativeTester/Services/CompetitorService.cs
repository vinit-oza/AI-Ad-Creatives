using System.Net.Http;
using System.Text.RegularExpressions;
using AdCreativeTester.Models;

namespace AdCreativeTester.Services;

/// <summary>
/// Fetches a landing page and extracts title / meta / og:image for prompt context.
/// Does not render a full page screenshot (no headless browser) — visual compare is text/meta guided.
/// </summary>
public sealed class CompetitorService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<CompetitorSnapshot> FetchAsync(string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("Enter a competitor URL first.");
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("URL must start with http:// or https://");
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, uri);
        req.Headers.TryAddWithoutValidation("User-Agent", "AdCreativeTester/1.0 (portfolio; +local)");
        using var res = await _http.SendAsync(req, cancellationToken);
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync(cancellationToken);
        if (html.Length > 500_000)
        {
            html = html[..500_000];
        }

        return new CompetitorSnapshot
        {
            Url = uri.ToString(),
            Title = Decode(Extract(html, @"<title[^>]*>(.*?)</title>") ??
                           Extract(html, @"property=[""']og:title[""'][^>]*content=[""'](.*?)[""']") ??
                           uri.Host),
            Description = Decode(Extract(html, @"name=[""']description[""'][^>]*content=[""'](.*?)[""']") ??
                                 Extract(html, @"property=[""']og:description[""'][^>]*content=[""'](.*?)[""']") ??
                                 string.Empty),
            OgImageUrl = Extract(html, @"property=[""']og:image[""'][^>]*content=[""'](.*?)[""']") ??
                         Extract(html, @"content=[""'](.*?)[""'][^>]*property=[""']og:image[""']")
        };
    }

    private static string? Extract(string html, string pattern)
    {
        var m = Regex.Match(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static string Decode(string value) =>
        System.Net.WebUtility.HtmlDecode(value).Replace('\n', ' ').Trim();
}
