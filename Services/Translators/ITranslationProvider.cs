namespace Kashaf.Services.Translators;

public interface ITranslationProvider
{
    string Id { get; }
    Task<string> TranslateAsync(string text, string targetLang, string sourceLang, CancellationToken ct);
}
