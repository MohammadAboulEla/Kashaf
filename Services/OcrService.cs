using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Drawing = System.Drawing;

namespace Kashaf.Services;

public sealed record OcrRecognitionResult(
    string Text,
    bool IsCentered,
    string? TaggedText = null,
    IReadOnlyList<string>? HighlightPalette = null);

public sealed partial class OcrService
{
    [GeneratedRegex(@"^\s*(\d+[\.\)\:]|[-•*·▪▸►–—])\s+")]
    private static partial Regex ListItemRegex();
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
        var detailed = await RecognizeDetailedAsync(softwareBitmap, languageTag);
        return detailed.Text;
    }

    public async Task<OcrRecognitionResult> RecognizeDetailedAsync(
        SoftwareBitmap softwareBitmap,
        string languageTag,
        Drawing.Bitmap? sourceBitmap = null,
        bool detectHighlights = false)
    {
        var engine = GetOrCreateEngine(languageTag);
        if (engine is null)
            throw new InvalidOperationException("No Windows OCR language pack is available.");

        var result = await engine.RecognizeAsync(softwareBitmap).AsTask();
        return FormatOcrLines(result, softwareBitmap.PixelWidth, sourceBitmap, detectHighlights);
    }

    private static OcrRecognitionResult FormatOcrLines(
        OcrResult result,
        double imageWidth,
        Drawing.Bitmap? sourceBitmap,
        bool detectHighlights)
    {
        if (result.Lines is null || result.Lines.Count == 0)
            return new OcrRecognitionResult(result.Text?.Trim() ?? string.Empty, false);

        var lines = new List<(string Text, IReadOnlyList<OcrWord> Words, double Left, double Right, double Top, double Bottom, double Width, double Height)>(result.Lines.Count);
        foreach (var line in result.Lines)
        {
            var text = line.Text?.Trim();
            if (string.IsNullOrEmpty(text))
                continue;

            double minLeft = double.MaxValue;
            double minTop = double.MaxValue;
            double maxRight = double.MinValue;
            double maxBottom = double.MinValue;

            if (line.Words is { Count: > 0 })
            {
                foreach (var word in line.Words)
                {
                    var r = word.BoundingRect;
                    if (r.Left < minLeft) minLeft = r.Left;
                    if (r.Top < minTop) minTop = r.Top;
                    if (r.Right > maxRight) maxRight = r.Right;
                    if (r.Bottom > maxBottom) maxBottom = r.Bottom;
                }
            }
            else
            {
                minLeft = minTop = 0;
                maxRight = maxBottom = 0;
            }

            var width = Math.Max(0, maxRight - minLeft);
            var height = Math.Max(1, maxBottom - minTop);
            lines.Add((text, line.Words ?? [], minLeft, maxRight, minTop, maxBottom, width, height));
        }

        if (lines.Count == 0)
            return new OcrRecognitionResult(result.Text?.Trim() ?? string.Empty, false);

        string plainText;
        bool isCentered;
        var formattedLines = new List<OcrFormattedLine>(lines.Count);

        if (lines.Count == 1)
        {
            var single = lines[0];
            plainText = single.Text;
            formattedLines.Add(new OcrFormattedLine(single.Text, single.Words, BreakAfter: false));

            if (imageWidth <= 0 || single.Width >= imageWidth * 0.85)
            {
                isCentered = true;
            }
            else
            {
                var leftMargin = single.Left;
                var rightMargin = Math.Max(0, imageWidth - single.Right);
                isCentered = Math.Abs(leftMargin - rightMargin) <= imageWidth * 0.14;
            }
        }
        else
        {
            var maxWidth = lines.Max(l => l.Width);
            var avgHeight = lines.Average(l => l.Height);

            var sb = new StringBuilder(lines[0].Text);
            for (var i = 1; i < lines.Count; i++)
            {
                var prev = lines[i - 1];
                var curr = lines[i];

                var prevLast = prev.Text[^1];
                var isListStart = ListItemRegex().IsMatch(curr.Text);
                var endsClause = prevLast is ';' or ':';
                var endsShortSentence = prevLast is '.' or '!' or '?' && maxWidth > 0 && prev.Width < maxWidth * 0.78;
                var hasParagraphGap = avgHeight > 0 && (curr.Top - prev.Bottom) > avgHeight * 0.65;
                var breakAfter = isListStart || endsClause || endsShortSentence || hasParagraphGap;

                formattedLines.Add(new OcrFormattedLine(prev.Text, prev.Words, breakAfter));
                sb.Append(breakAfter ? '\n' : ' ');
                sb.Append(curr.Text);
            }
            formattedLines.Add(new OcrFormattedLine(lines[^1].Text, lines[^1].Words, BreakAfter: false));
            plainText = sb.ToString();

            isCentered = false;
            if (maxWidth > 0 && lines.Any(l => l.Width < maxWidth * 0.88))
            {
                var leftSpread = lines.Max(l => l.Left) - lines.Min(l => l.Left);
                var centers = lines.Select(l => (l.Left + l.Right) * 0.5).ToList();
                var centerSpread = centers.Max() - centers.Min();
                isCentered = centerSpread < leftSpread * 0.65;
            }
        }

        string? taggedText = null;
        IReadOnlyList<string>? palette = null;
        if (detectHighlights && sourceBitmap is not null)
        {
            var (tagged, pal) = HighlightColorService.BuildTaggedText(sourceBitmap, formattedLines);
            if (pal.Count > 0)
            {
                taggedText = tagged;
                palette = pal;
            }
        }

        return new OcrRecognitionResult(plainText, isCentered, taggedText, palette);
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
