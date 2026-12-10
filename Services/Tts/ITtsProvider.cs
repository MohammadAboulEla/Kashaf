namespace Kashaf.Services.Tts;

public sealed record TtsAudioData(byte[] Bytes, string FileExtension, bool SpeedAppliedByProvider);

public sealed record TtsVoiceChoice(string VoiceId, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public interface ITtsProvider
{
    Task<TtsAudioData?> SynthesizeAsync(
        string text,
        string languageTag,
        string? preferredVoice,
        double speed,
        CancellationToken ct);
}
