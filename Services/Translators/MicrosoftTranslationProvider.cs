using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kashaf.Services.Translators;

public sealed class MicrosoftTranslationProvider : ITranslationProvider
{
    private const string EndpointHost = "api.cognitive.microsofttranslator.com";

    private static readonly byte[] PrivateKey =
    [
        0xa2, 0x29, 0x3a, 0x3d, 0xd0, 0xdd, 0x32, 0x73,
        0x97, 0x7a, 0x64, 0xdb, 0xc2, 0xf3, 0x27, 0xf5,
        0xd7, 0xbf, 0x87, 0xd9, 0x45, 0x9d, 0xf0, 0x5a,
        0x09, 0x66, 0xc6, 0x30, 0xc6, 0x6a, 0xaa, 0x84,
        0x9a, 0x41, 0xaa, 0x94, 0x3a, 0xa8, 0xd5, 0x1a,
        0x6e, 0x4d, 0xaa, 0xc9, 0xa3, 0x70, 0x12, 0x35,
        0xc7, 0xeb, 0x12, 0xf6, 0xe8, 0x23, 0x07, 0x9e,
        0x47, 0x10, 0x95, 0x91, 0x88, 0x55, 0xd8, 0x17
    ];

    private readonly HttpClient _httpClient;

    public string Id => "microsoft";

    public MicrosoftTranslationProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> TranslateAsync(string text, string targetLang, string sourceLang, CancellationToken ct)
    {
        var to = MapLanguageCode(string.IsNullOrWhiteSpace(targetLang) ? "ar" : targetLang);
        var path = $"{EndpointHost}/translate?api-version=3.0&to={Uri.EscapeDataString(to)}";

        if (!string.IsNullOrWhiteSpace(sourceLang) &&
            !string.Equals(sourceLang, "auto", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(sourceLang, "auto-detect", StringComparison.OrdinalIgnoreCase))
        {
            path += "&from=" + Uri.EscapeDataString(MapLanguageCode(sourceLang));
        }

        if (text.Contains("<span id=\"k", StringComparison.OrdinalIgnoreCase))
            path += "&textType=html";

        var signature = BuildSignature(path);
        var payloadJson = JsonSerializer.Serialize(new[] { new { Text = text } });

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://" + path)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
        };
        req.Headers.TryAddWithoutValidation("X-MT-Signature", signature);

        using var resp = await _httpClient.SendAsync(req, ct);
        if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Microsoft Translator rate-limited (HTTP 429).");

        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
            throw new InvalidOperationException("Microsoft Translator returned empty response.");

        var translations = root[0].GetProperty("translations");
        if (translations.ValueKind != JsonValueKind.Array || translations.GetArrayLength() == 0)
            throw new InvalidOperationException("Microsoft Translator response missing translations.");

        return translations[0].GetProperty("text").GetString()?.Trim() ?? string.Empty;
    }

    private static string BuildSignature(string rawPathAndQuery)
    {
        var escapedUrl = Uri.EscapeDataString(rawPathAndQuery);
        var dateStr = DateTime.UtcNow.ToString("ddd, dd MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture) + " GMT";
        var guid = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var msg = $"mstranslatorandroidapp{escapedUrl}{dateStr}{guid}".ToLowerInvariant();

        using var hmac = new HMACSHA256(PrivateKey);
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(msg)));
        return $"MSTranslatorAndroidApp::{sig}::{dateStr}::{guid}";
    }

    private static string MapLanguageCode(string code) => code switch
    {
        "zh-CN" or "zh-cn" => "zh-Hans",
        _ => code
    };
}
