using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kashaf.Services.Translators;

public sealed partial class LocalLlmTranslationProvider : ITranslationProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _model;
    private readonly string _systemPrompt;
    private readonly double _temperature;

    public string Id => $"local_llm:{_baseUrl}:{_model}";

    public LocalLlmTranslationProvider(
        HttpClient httpClient,
        string baseUrl,
        string model,
        string systemPrompt,
        double temperature)
    {
        _httpClient = httpClient;
        _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "http://127.0.0.1:8080/v1" : baseUrl.Trim().TrimEnd('/');
        _model = string.IsNullOrWhiteSpace(model) ? "local-model" : model.Trim();
        _systemPrompt = string.IsNullOrWhiteSpace(systemPrompt)
            ? "You are a professional translator. Translate the user's text into natural, concise {target}. Output only the translation with no explanation."
            : systemPrompt.Trim();
        _temperature = Math.Clamp(temperature, 0.0, 2.0);
    }

    public async Task<string> TranslateAsync(string text, string targetLang, string sourceLang, CancellationToken ct)
    {
        var targetName = ResolveLanguageName(targetLang);
        var prompt = _systemPrompt.Replace("{target}", targetName, StringComparison.OrdinalIgnoreCase);
        if (text.Contains("<span id=\"k", StringComparison.OrdinalIgnoreCase))
            prompt += " Preserve any <span id=\"k...\">...</span> tags around the corresponding translated words.";

        var endpoint = _baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? _baseUrl
            : $"{_baseUrl}/chat/completions";

        var payload = new
        {
            model = _model,
            temperature = _temperature,
            stream = false,
            messages = new[]
            {
                new { role = "system", content = prompt },
                new { role = "user", content = text }
            }
        };

        var json = JsonSerializer.Serialize(payload);
        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        using var resp = await _httpClient.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        if (!root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("Local LLM returned empty choices.");
        }

        var content = choices[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        content = ThinkBlockRegex().Replace(content, string.Empty).Trim();
        return content;
    }

    private static string ResolveLanguageName(string code) => code switch
    {
        "ar" => "Arabic",
        "en" => "English",
        "fr" => "French",
        "de" => "German",
        "es" => "Spanish",
        "tr" => "Turkish",
        "it" => "Italian",
        "ru" => "Russian",
        "zh-CN" or "zh-Hans" => "Chinese Simplified",
        "ja" => "Japanese",
        _ => code
    };

    [GeneratedRegex(@"<think>[\s\S]*?</think>\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ThinkBlockRegex();
}
