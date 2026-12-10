using System.IO;
using Windows.Media.SpeechSynthesis;

namespace Kashaf.Services.Tts;

public sealed class WindowsTtsProvider : ITtsProvider
{
    public static IReadOnlyList<TtsVoiceChoice> GetInstalledVoices()
    {
        var voices = SpeechSynthesizer.AllVoices;
        if (voices is null || voices.Count == 0)
            return [];

        return voices
            .Select(v => new TtsVoiceChoice(v.DisplayName, $"{v.DisplayName} ({v.Language})"))
            .OrderBy(v => v.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<TtsAudioData?> SynthesizeAsync(
        string text,
        string languageTag,
        string? preferredVoice,
        double speed,
        CancellationToken ct)
    {
        var voice = ResolveVoice(languageTag, preferredVoice);
        if (voice is null)
            return null;

        using var synth = new SpeechSynthesizer { Voice = voice };
        synth.Options.SpeakingRate = Math.Clamp(speed, 0.5, 2.0);

        using var winrtStream = await synth.SynthesizeTextToStreamAsync(text).AsTask(ct);
        ct.ThrowIfCancellationRequested();

        using var ms = new MemoryStream();
        await using (var src = winrtStream.AsStreamForRead())
            await src.CopyToAsync(ms, ct);

        var bytes = ms.ToArray();
        return bytes.Length > 0 ? new TtsAudioData(bytes, ".wav", SpeedAppliedByProvider: true) : null;
    }

    private static VoiceInformation? ResolveVoice(string? languageTag, string? preferredVoice)
    {
        var voices = SpeechSynthesizer.AllVoices;
        if (voices is null || voices.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(preferredVoice))
        {
            var named = voices.FirstOrDefault(
                v => string.Equals(v.DisplayName, preferredVoice.Trim(), StringComparison.OrdinalIgnoreCase)
                  || string.Equals(v.Id, preferredVoice.Trim(), StringComparison.OrdinalIgnoreCase));
            if (named is not null)
                return named;
        }

        if (string.IsNullOrWhiteSpace(languageTag))
            return SpeechSynthesizer.DefaultVoice;

        var normalized = languageTag.Trim();
        var exact = voices.FirstOrDefault(
            v => string.Equals(v.Language, normalized, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return exact;

        var dash = normalized.IndexOf('-');
        var baseLang = dash > 0 ? normalized[..dash] : normalized;
        return voices.FirstOrDefault(v =>
        {
            var vDash = v.Language.IndexOf('-');
            var vBase = vDash > 0 ? v.Language[..vDash] : v.Language;
            return string.Equals(vBase, baseLang, StringComparison.OrdinalIgnoreCase);
        });
    }
}
