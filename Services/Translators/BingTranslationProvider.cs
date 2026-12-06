using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kashaf.Services.Translators;

public sealed partial class BingTranslationProvider : ITranslationProvider, IDisposable
{
    private const string HostUrl = "https://www.bing.com/Translator";
    private const string TranslateUrl = "https://www.bing.com/ttranslatev3";
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private sealed record BingSession(string Key, string Token, string? Ig, string? Iid);

    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _sessionLock = new(1, 1);
    private BingSession? _session;

    public string Id => "bing";

    public BingTranslationProvider()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = true,
            CookieContainer = new CookieContainer(),
            AllowAutoRedirect = false,
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
            ConnectTimeout = TimeSpan.FromSeconds(4),
            AutomaticDecompression = DecompressionMethods.All
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    public async Task WarmUpAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await GetSessionAsync(force: false, cts.Token);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("BingTranslationProvider.WarmUpAsync", ex);
        }
    }

    public async Task<string> TranslateAsync(string text, string targetLang, string sourceLang, CancellationToken ct)
    {
        var sess = await GetSessionAsync(force: false, ct);
        try
        {
            return await PostTranslateAsync(sess, text, targetLang, sourceLang, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Token/IG may have expired; refresh session once and retry.
            sess = await GetSessionAsync(force: true, ct);
            return await PostTranslateAsync(sess, text, targetLang, sourceLang, ct);
        }
    }

    private async Task<BingSession> GetSessionAsync(bool force, CancellationToken ct)
    {
        await _sessionLock.WaitAsync(ct);
        try
        {
            if (_session is not null && !force)
                return _session;

            using var req = new HttpRequestMessage(HttpMethod.Get, HostUrl);
            req.Headers.UserAgent.ParseAdd(BrowserUserAgent);

            using var resp = await _httpClient.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();
            var html = await resp.Content.ReadAsStringAsync(ct);

            var abuseMatch = AbuseTokenRegex().Match(html);
            if (!abuseMatch.Success)
                throw new InvalidOperationException("Bing init: missing abuse prevention token.");

            using var tokenDoc = JsonDocument.Parse(abuseMatch.Groups[1].Value);
            var arr = tokenDoc.RootElement;
            if (arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() < 2)
                throw new InvalidOperationException("Bing init: invalid token payload.");

            var key = arr[0].ValueKind switch
            {
                JsonValueKind.String => arr[0].GetString() ?? string.Empty,
                JsonValueKind.Number => arr[0].GetInt64().ToString(CultureInfo.InvariantCulture),
                _ => arr[0].ToString()
            };
            var token = arr[1].ValueKind == JsonValueKind.String ? arr[1].GetString() ?? string.Empty : string.Empty;

            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(token))
                throw new InvalidOperationException("Bing init: empty key or token.");

            var igMatch = IgRegex().Match(html);
            var iidMatch = IidRegex().Match(html);

            _session = new BingSession(
                key,
                token,
                igMatch.Success ? igMatch.Groups[1].Value : null,
                iidMatch.Success ? iidMatch.Groups[1].Value : null);

            return _session;
        }
        finally
        {
            _sessionLock.Release();
        }
    }

    private async Task<string> PostTranslateAsync(
        BingSession sess,
        string text,
        string targetLang,
        string sourceLang,
        CancellationToken ct)
    {
        var from = string.IsNullOrWhiteSpace(sourceLang) || string.Equals(sourceLang, "auto", StringComparison.OrdinalIgnoreCase)
            ? "auto-detect"
            : MapLanguageCode(sourceLang);
        var to = MapLanguageCode(string.IsNullOrWhiteSpace(targetLang) ? "ar" : targetLang);

        var query = "?isVertical=1";
        if (!string.IsNullOrEmpty(sess.Ig))
            query += "&IG=" + Uri.EscapeDataString(sess.Ig);
        if (!string.IsNullOrEmpty(sess.Iid))
            query += "&IID=" + Uri.EscapeDataString(sess.Iid);

        var endpoint = TranslateUrl + query;
        var pairs = new KeyValuePair<string, string>[]
        {
            new("text", text),
            new("fromLang", from),
            new("to", to),
            new("tryFetchingGenderDebiasedTranslations", "true"),
            new("key", sess.Key),
            new("token", sess.Token)
        };

        using var resp = await SendPostAsync(endpoint, pairs, ct);
        HttpResponseMessage activeResp = resp;
        HttpResponseMessage? redirectedResp = null;

        try
        {
            if ((activeResp.StatusCode == HttpStatusCode.Found || activeResp.StatusCode == HttpStatusCode.MovedPermanently) &&
                activeResp.Headers.Location is { } loc)
            {
                var nextUrl = loc.IsAbsoluteUri ? loc.ToString() : new Uri(new Uri(endpoint), loc).ToString();
                redirectedResp = await SendPostAsync(nextUrl, pairs, ct);
                activeResp = redirectedResp;
            }

            if (activeResp.StatusCode == HttpStatusCode.TooManyRequests)
                throw new InvalidOperationException("Bing rate-limited (HTTP 429).");

            activeResp.EnsureSuccessStatusCode();

            await using var stream = await activeResp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
                throw new InvalidOperationException("Bing returned empty response.");

            var first = root[0];
            if (!first.TryGetProperty("translations", out var translations) ||
                translations.ValueKind != JsonValueKind.Array ||
                translations.GetArrayLength() == 0)
            {
                throw new InvalidOperationException("Bing response missing translations.");
            }

            var translated = translations[0].GetProperty("text").GetString();
            return translated?.Trim() ?? string.Empty;
        }
        finally
        {
            redirectedResp?.Dispose();
        }
    }

    private async Task<HttpResponseMessage> SendPostAsync(
        string url,
        KeyValuePair<string, string>[] formFields,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(formFields)
        };
        req.Headers.UserAgent.ParseAdd(BrowserUserAgent);
        req.Headers.Referrer = new Uri(HostUrl);
        return await _httpClient.SendAsync(req, ct);
    }

    private static string MapLanguageCode(string code) => code switch
    {
        "zh-CN" or "zh-cn" => "zh-Hans",
        _ => code
    };

    [GeneratedRegex(@"var params_AbusePreventionHelper\s*=\s*(\[[^\]]+\]);")]
    private static partial Regex AbuseTokenRegex();

    [GeneratedRegex(@"IG:""([^""]+)""")]
    private static partial Regex IgRegex();

    [GeneratedRegex(@"<div\s+id=""tta_outGDCont""\s+data-iid=""([^""]+)""")]
    private static partial Regex IidRegex();

    public void Dispose()
    {
        _httpClient.Dispose();
        _sessionLock.Dispose();
    }
}
