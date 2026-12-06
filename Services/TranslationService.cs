using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Ocri.Services;

public sealed class TranslationService : IDisposable
{
    private readonly HttpClient _httpClient;

    public TranslationService()
    {
        _httpClient = new HttpClient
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
        CancellationToken ct = default)
    {
        var url =
            $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={Uri.EscapeDataString(sourceLang)}&tl={Uri.EscapeDataString(targetLang)}&dt=t&q={Uri.EscapeDataString(text)}";

        using var response = await _httpClient.GetAsync(url, ct);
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

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
