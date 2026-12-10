using System.IO;
using System.Net.Http;

namespace Kashaf.Services.Tts;

public sealed class GoogleTtsProvider : ITtsProvider, IDisposable
{
    private const int MaxChunkChars = 180;
    private readonly HttpClient _http;

    public GoogleTtsProvider()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    }

    public async Task<TtsAudioData?> SynthesizeAsync(
        string text,
        string languageTag,
        string? preferredVoice,
        double speed,
        CancellationToken ct)
    {
        var tl = NormalizeLanguageTag(languageTag);
        var chunks = SplitIntoChunks(text.Trim(), MaxChunkChars);
        if (chunks.Count == 0)
            return null;

        using var ms = new MemoryStream();
        foreach (var chunk in chunks)
        {
            var url = $"https://translate.google.com/translate_tts?ie=UTF-8&client=tw-ob&tl={Uri.EscapeDataString(tl)}&q={Uri.EscapeDataString(chunk)}";
            using var resp = await _http.GetAsync(url, ct);
            resp.EnsureSuccessStatusCode();
            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > 0)
                ms.Write(bytes, 0, bytes.Length);
        }

        var combined = ms.ToArray();
        return combined.Length > 0 ? new TtsAudioData(combined, ".mp3", SpeedAppliedByProvider: false) : null;
    }

    private static string NormalizeLanguageTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return "en";

        var trimmed = tag.Trim();
        if (trimmed.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var dash = trimmed.IndexOf('-');
        return dash > 0 ? trimmed[..dash].ToLowerInvariant() : trimmed.ToLowerInvariant();
    }

    private static List<string> SplitIntoChunks(string text, int maxLen)
    {
        var chunks = new List<string>();
        var idx = 0;
        while (idx < text.Length)
        {
            if (text.Length - idx <= maxLen)
            {
                chunks.Add(text[idx..].Trim());
                break;
            }

            var splitAt = text.LastIndexOfAny(['.', '!', '?', '؟', ',', '،', ' '], idx + maxLen, maxLen);
            if (splitAt <= idx)
                splitAt = idx + maxLen;

            var part = text[idx..splitAt].Trim();
            if (part.Length > 0)
                chunks.Add(part);

            idx = splitAt;
            while (idx < text.Length && char.IsWhiteSpace(text[idx]))
                idx++;
        }
        return chunks;
    }

    public void Dispose() => _http.Dispose();
}
