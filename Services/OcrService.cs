using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Drawing = System.Drawing;

namespace Kashaf.Services;

public sealed class OcrService
{
    private readonly Lock _engineLock = new();
    private string? _cachedLanguageTag;
    private OcrEngine? _cachedEngine;

    public IReadOnlyList<(string Tag, string DisplayName)> GetAvailableLanguages()
    {
        return OcrEngine.AvailableRecognizerLanguages
            .Select(lang => (lang.LanguageTag, lang.DisplayName))
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static SoftwareBitmap ToSoftwareBitmap(Drawing.Bitmap bitmap)
    {
        var rect = new Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var rowBytes = bitmap.Width * 4;
            var stride = Math.Abs(data.Stride);
            var bytes = new byte[rowBytes * bitmap.Height];

            if (data.Stride == rowBytes)
            {
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            }
            else
            {
                for (var y = 0; y < bitmap.Height; y++)
                {
                    var srcPtr = IntPtr.Add(data.Scan0, y * data.Stride);
                    Marshal.Copy(srcPtr, bytes, y * rowBytes, rowBytes);
                }
            }

            // Bgra8 + Premultiplied matches Format32bppPArgb.
            return SoftwareBitmap.CreateCopyFromBuffer(
                bytes.AsBuffer(),
                BitmapPixelFormat.Bgra8,
                bitmap.Width,
                bitmap.Height,
                BitmapAlphaMode.Premultiplied);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public void WarmUp(string languageTag)
    {
        try
        {
            _ = GetOrCreateEngine(languageTag);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("OcrService.WarmUp", ex);
        }
    }

    public async Task<string> RecognizeAsync(Drawing.Bitmap bitmap, string languageTag)
    {
        using var softwareBitmap = ToSoftwareBitmap(bitmap);
        return await RecognizeAsync(softwareBitmap, languageTag);
    }

    public async Task<string> RecognizeAsync(SoftwareBitmap softwareBitmap, string languageTag)
    {
        var engine = GetOrCreateEngine(languageTag);
        if (engine is null)
            throw new InvalidOperationException("No Windows OCR language pack is available.");

        var result = await engine.RecognizeAsync(softwareBitmap).AsTask();
        return result.Text?.Trim() ?? string.Empty;
    }

    private OcrEngine? GetOrCreateEngine(string languageTag)
    {
        lock (_engineLock)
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
