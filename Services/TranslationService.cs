using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Ocri.Services;

public sealed class TranslationService : IDisposable
{
    private const int MaxChunkLength = 4000;
    private const int MaxCacheEntries = 64;

    private readonly record struct CacheKey(string Text, string TargetLang, string SourceLang);

    private readonly HttpClient _httpClient;
    private readonly Lock _cacheLock = new();
    private readonly Dictionary<CacheKey, LinkedListNode<(CacheKey Key, string Translated, string? DetectedSource)>> _cacheMap = [];
    private readonly LinkedList<(CacheKey Key, string Translated, string? DetectedSource)> _cacheLru = [];

    public TranslationService()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
            ConnectTimeout = TimeSpan.FromSeconds(3),
            AutomaticDecompression = DecompressionMethods.All
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    }

    public async Task<(string TranslatedText, string? DetectedSourceLang)> TranslateAsync(
        string text,
        string targetLang = "ar",
        string sourceLang = "auto",
        CancellationToken ct = default,
        bool bypassCache = false)
    {
        var key = new CacheKey(text, targetLang, sourceLang);
        if (!bypassCache && TryGetFromCache(key, out var cached))
            return cached;

        (string TranslatedText, string? DetectedSourceLang) result;
        if (text.Length <= MaxChunkLength)
        {
            result = await TranslateSingleAsync(text, targetLang, sourceLang, ct);
        }
        else
        {
            var chunks = SplitIntoChunks(text, MaxChunkLength);
            var combined = new StringBuilder();
            string? firstDetectedSource = null;

            foreach (var chunk in chunks)
            {
                var (part, detected) = await TranslateSingleAsync(chunk, targetLang, sourceLang, ct);
                firstDetectedSource ??= detected;
                if (combined.Length > 0 && part.Length > 0)
                    combined.Append(' ');
                combined.Append(part);
            }

            result = (combined.ToString().Trim(), firstDetectedSource);
        }

        if (!string.IsNullOrWhiteSpace(result.TranslatedText))
            AddToCache(key, result.TranslatedText, result.DetectedSourceLang);

        return result;
    }

    private async Task<(string TranslatedText, string? DetectedSourceLang)> TranslateSingleAsync(
        string text,
        string targetLang,
        string sourceLang,
        CancellationToken ct)
    {
        var url =
            $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={Uri.EscapeDataString(sourceLang)}&tl={Uri.EscapeDataString(targetLang)}&dt=t";

        using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]);
        using var response = await _httpClient.PostAsync(url, content, ct);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Translation rate-limited (HTTP 429). Please wait a moment and try again.");

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var root = doc.RootElement;
        var sb = new StringBuilder();

        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
        {
            var segments = root[0];
            if (segments.ValueKind == JsonValueKind.Array)
            {
                foreach (var segment in segments.EnumerateArray())
                {
                    if (segment.ValueKind == JsonValueKind.Array &&
                        segment.GetArrayLength() > 0 &&
                        segment[0].ValueKind == JsonValueKind.String)
                    {
                        sb.Append(segment[0].GetString());
                    }
                }
            }
        }

        string? detectedSource = null;
        if (root.ValueKind == JsonValueKind.Array &&
            root.GetArrayLength() > 2 &&
            root[2].ValueKind == JsonValueKind.String)
        {
            detectedSource = root[2].GetString();
        }

        return (sb.ToString().Trim(), detectedSource);
    }

    private static List<string> SplitIntoChunks(string text, int maxLength)
    {
        var chunks = new List<string>();
        var start = 0;

        while (start < text.Length)
        {
            var remaining = text.Length - start;
            if (remaining <= maxLength)
            {
                chunks.Add(text[start..]);
                break;
            }

            var end = start + maxLength;
            var splitAt = text.LastIndexOf('\n', end - 1, maxLength);
            if (splitAt <= start)
                splitAt = text.LastIndexOf(". ", end - 1, maxLength);
            if (splitAt <= start)
                splitAt = text.LastIndexOf(' ', end - 1, maxLength);
            if (splitAt <= start)
                splitAt = end;
            else
                splitAt++;

            chunks.Add(text[start..splitAt].Trim());
            start = splitAt;
        }

        return chunks;
    }

    private bool TryGetFromCache(CacheKey key, out (string TranslatedText, string? DetectedSourceLang) value)
    {
        lock (_cacheLock)
        {
            if (_cacheMap.TryGetValue(key, out var node))
            {
                _cacheLru.Remove(node);
                _cacheLru.AddFirst(node);
                value = (node.Value.Translated, node.Value.DetectedSource);
                return true;
            }
        }

        value = default;
        return false;
    }

    private void AddToCache(CacheKey key, string translated, string? detectedSource)
    {
        lock (_cacheLock)
        {
            if (_cacheMap.TryGetValue(key, out var existing))
            {
                _cacheLru.Remove(existing);
                existing.Value = (key, translated, detectedSource);
                _cacheLru.AddFirst(existing);
                return;
            }

            if (_cacheMap.Count >= MaxCacheEntries && _cacheLru.Last is { } oldest)
            {
                _cacheMap.Remove(oldest.Value.Key);
                _cacheLru.RemoveLast();
            }

            var node = new LinkedListNode<(CacheKey, string, string?)>((key, translated, detectedSource));
            _cacheLru.AddFirst(node);
            _cacheMap[key] = node;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
