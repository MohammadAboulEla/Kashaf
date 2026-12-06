using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Kashaf.Services.Translators;

public sealed class GoogleTranslationProvider : ITranslationProvider
{
    private const int MaxChunkLength = 4000;
    private readonly HttpClient _httpClient;

    public string Id => "google";

    public GoogleTranslationProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> TranslateAsync(string text, string targetLang, string sourceLang, CancellationToken ct)
    {
        if (text.Length <= MaxChunkLength)
            return await TranslateSingleAsync(text, targetLang, sourceLang, ct);

        var chunks = SplitIntoChunks(text, MaxChunkLength);
        var combined = new StringBuilder();

        foreach (var chunk in chunks)
        {
            var part = await TranslateSingleAsync(chunk, targetLang, sourceLang, ct);
            if (combined.Length > 0 && part.Length > 0)
                combined.Append(' ');
            combined.Append(part);
        }

        return combined.ToString().Trim();
    }

    private async Task<string> TranslateSingleAsync(string text, string targetLang, string sourceLang, CancellationToken ct)
    {
        var url =
            $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={Uri.EscapeDataString(sourceLang)}&tl={Uri.EscapeDataString(targetLang)}&dt=t";

        using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]);
        using var response = await _httpClient.PostAsync(url, content, ct);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Google rate-limited (HTTP 429). Please wait a moment and try again.");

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

        return sb.ToString().Trim();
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
}
