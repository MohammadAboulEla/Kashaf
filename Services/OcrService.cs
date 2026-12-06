using System.Drawing.Imaging;
using System.IO;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Drawing = System.Drawing;

namespace Ocri.Services;

public sealed class OcrService
{
    private string? _cachedLanguageTag;
    private OcrEngine? _cachedEngine;

    public IReadOnlyList<(string Tag, string DisplayName)> GetAvailableLanguages()
    {
        return OcrEngine.AvailableRecognizerLanguages
            .Select(lang => (lang.LanguageTag, lang.DisplayName))
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<string> RecognizeAsync(Drawing.Bitmap bitmap, string languageTag)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Bmp);
        ms.Position = 0;

        var decoder = await BitmapDecoder.CreateAsync(ms.AsRandomAccessStream()).AsTask();
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync().AsTask();

        var engine = GetOrCreateEngine(languageTag);
        if (engine is null)
            throw new InvalidOperationException("No Windows OCR language pack is available.");

        var result = await engine.RecognizeAsync(softwareBitmap).AsTask();
        return result.Text?.Trim() ?? string.Empty;
    }

    private OcrEngine? GetOrCreateEngine(string languageTag)
    {
        if (_cachedEngine is not null &&
            string.Equals(_cachedLanguageTag, languageTag, StringComparison.OrdinalIgnoreCase))
        {
            return _cachedEngine;
        }

        _cachedEngine = TryCreateEngine(languageTag);
        _cachedLanguageTag = languageTag;
        return _cachedEngine;
    }

    private static OcrEngine? TryCreateEngine(string languageTag)
    {
        if (!string.IsNullOrWhiteSpace(languageTag) && Language.IsWellFormed(languageTag))
        {
            var lang = new Language(languageTag);
            var engine = OcrEngine.TryCreateFromLanguage(lang);
            if (engine is not null)
                return engine;
        }

        return OcrEngine.TryCreateFromUserProfileLanguages();
    }
}
