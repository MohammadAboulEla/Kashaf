using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Kashaf.Services.Tts;

public sealed class CustomOpenAiTtsProvider : ITtsProvider, IDisposable
{
    private readonly HttpClient _http;
    private string _baseUrl = "http://127.0.0.1:8880/v1";
    private string _apiKey = string.Empty;
    private string _model = "kokoro";
    private string _defaultVoice = "af_heart";

    public CustomOpenAiTtsProvider()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public void Configure(string baseUrl, string apiKey, string model, string defaultVoice)
    {
        _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "http://127.0.0.1:8880/v1" : baseUrl.Trim().TrimEnd('/');
        _apiKey = apiKey?.Trim() ?? string.Empty;
        _model = string.IsNullOrWhiteSpace(model) ? "kokoro" : model.Trim();
        _defaultVoice = string.IsNullOrWhiteSpace(defaultVoice) ? "af_heart" : defaultVoice.Trim();
    }

    public async Task<TtsAudioData?> SynthesizeAsync(
        string text,
        string languageTag,
        string? preferredVoice,
        double speed,
        CancellationToken ct)
    {
        var endpoint = _baseUrl.EndsWith("/audio/speech", StringComparison.OrdinalIgnoreCase)
            ? _baseUrl
            : $"{_baseUrl}/audio/speech";

        var voice = string.IsNullOrWhiteSpace(preferredVoice) ? _defaultVoice : preferredVoice.Trim();
        var payload = new
        {
            model = _model,
            input = text,
            voice,
            speed = Math.Clamp(speed, 0.5, 2.0),
            response_format = "mp3"
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(_apiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        if (bytes.Length == 0)
            return null;

        var isWav = bytes.Length >= 4 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F';
        return new TtsAudioData(bytes, isWav ? ".wav" : ".mp3", SpeedAppliedByProvider: true);
    }

    public void Dispose() => _http.Dispose();
}
