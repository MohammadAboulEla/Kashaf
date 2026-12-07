using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;
using Drawing = System.Drawing;

namespace Kashaf.Services;

public sealed record StyledTextSegment(string Text, string? ColorHex);

public sealed record OcrFormattedLine(
    string Text,
    IReadOnlyList<OcrWord> Words,
    bool BreakAfter);

public static partial class HighlightColorService
{
    [GeneratedRegex(@"<span\s+id\s*=\s*[""']?k(\d+)[""']?\s*>(.*?)</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex SpanTagRegex();

    [GeneratedRegex(@"</?span\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex StraySpanRegex();

    public static (string TaggedText, IReadOnlyList<string> Palette) BuildTaggedText(
        Drawing.Bitmap bitmap,
        IReadOnlyList<OcrFormattedLine> lines)
    {
        if (lines.Count == 0 || bitmap.Width <= 0 || bitmap.Height <= 0)
            return (string.Empty, []);

        var (bg, baseFg) = SmartColorService.ExtractRawColors(bitmap);
        var width = bitmap.Width;
        var height = bitmap.Height;
        var rect = new Drawing.Rectangle(0, 0, width, height);
        var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);

        try
        {
            var stride = Math.Abs(data.Stride);
            var bytes = new byte[stride * height];
            if (data.Stride > 0)
            {
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            }
            else
            {
                for (var y = 0; y < height; y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), bytes, y * stride, stride);
            }

            var totalWords = 0;
            var highlightedWords = 0;
            var lineWordColors = new List<List<(string Text, Drawing.Color? HighlightColor)>>(lines.Count);

            foreach (var line in lines)
            {
                var wordsList = new List<(string Text, Drawing.Color? HighlightColor)>(line.Words.Count);
                foreach (var word in line.Words)
                {
                    var wText = word.Text?.Trim();
                    if (string.IsNullOrEmpty(wText))
                        continue;

                    totalWords++;
                    var wordFg = SampleWordForegroundColor(bytes, stride, width, height, word.BoundingRect, bg);
                    if (wordFg is { } fg)
                    {
                        var distFromBase = ColorDistance(fg, baseFg);
                        var distFromBg = ColorDistance(fg, bg);
                        if (distFromBase >= 110 && distFromBg >= 75)
                        {
                            highlightedWords++;
                            wordsList.Add((wText, fg));
                            continue;
                        }
                    }

                    wordsList.Add((wText, null));
                }

                lineWordColors.Add(wordsList);
            }

            if (highlightedWords == 0 || totalWords == 0 || highlightedWords >= totalWords * 0.8)
            {
                var plain = JoinPlainLines(lines);
                return (plain, []);
            }

            var palette = new List<string>();
            var sb = new StringBuilder();

            for (var li = 0; li < lines.Count; li++)
            {
                var wordColors = lineWordColors[li];
                if (wordColors.Count == 0)
                {
                    sb.Append(lines[li].Text);
                }
                else
                {
                    var wi = 0;
                    while (wi < wordColors.Count)
                    {
                        if (wi > 0)
                            sb.Append(' ');

                        var current = wordColors[wi];
                        if (current.HighlightColor is { } startColor)
                        {
                            var spanIdx = palette.Count;
                            palette.Add($"#FF{startColor.R:X2}{startColor.G:X2}{startColor.B:X2}");

                            sb.Append($"<span id=\"k{spanIdx}\">").Append(current.Text);
                            while (wi + 1 < wordColors.Count &&
                                   wordColors[wi + 1].HighlightColor is { } nextColor &&
                                   ColorDistance(startColor, nextColor) < 75)
                            {
                                wi++;
                                sb.Append(' ').Append(wordColors[wi].Text);
                            }
                            sb.Append("</span>");
                        }
                        else
                        {
                            sb.Append(current.Text);
                        }

                        wi++;
                    }
                }

                if (li < lines.Count - 1)
                    sb.Append(lines[li].BreakAfter ? '\n' : ' ');
            }

            return (sb.ToString(), palette);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public static (string PlainText, IReadOnlyList<StyledTextSegment> Segments) ParseTranslatedText(
        string translatedText,
        IReadOnlyList<string> palette)
    {
        if (string.IsNullOrEmpty(translatedText))
            return (string.Empty, []);

        if (palette.Count == 0)
        {
            var cleaned = StraySpanRegex().Replace(translatedText, string.Empty);
            return (cleaned, [new StyledTextSegment(cleaned, null)]);
        }

        var segments = new List<StyledTextSegment>();
        var plainSb = new StringBuilder(translatedText.Length);
        var lastIdx = 0;

        foreach (Match match in SpanTagRegex().Matches(translatedText))
        {
            if (match.Index > lastIdx)
            {
                var before = StraySpanRegex().Replace(translatedText[lastIdx..match.Index], string.Empty);
                if (before.Length > 0)
                {
                    segments.Add(new StyledTextSegment(before, null));
                    plainSb.Append(before);
                }
            }

            var inner = StraySpanRegex().Replace(match.Groups[2].Value, string.Empty);
            string? colorHex = null;
            if (int.TryParse(match.Groups[1].Value, out var id) && id >= 0 && id < palette.Count)
                colorHex = palette[id];

            if (inner.Length > 0)
            {
                segments.Add(new StyledTextSegment(inner, colorHex));
                plainSb.Append(inner);
            }

            lastIdx = match.Index + match.Length;
        }

        if (lastIdx < translatedText.Length)
        {
            var tail = StraySpanRegex().Replace(translatedText[lastIdx..], string.Empty);
            if (tail.Length > 0)
            {
                segments.Add(new StyledTextSegment(tail, null));
                plainSb.Append(tail);
            }
        }

        var plainText = plainSb.ToString();
        if (segments.Count == 0)
            segments.Add(new StyledTextSegment(plainText, null));

        return (plainText, segments);
    }

    private static Drawing.Color? SampleWordForegroundColor(
        byte[] bytes,
        int stride,
        int imgWidth,
        int imgHeight,
        Windows.Foundation.Rect wordRect,
        Drawing.Color bg)
    {
        var x0 = Math.Clamp((int)Math.Floor(wordRect.Left), 0, imgWidth - 1);
        var y0 = Math.Clamp((int)Math.Floor(wordRect.Top), 0, imgHeight - 1);
        var x1 = Math.Clamp((int)Math.Ceiling(wordRect.Right), x0 + 1, imgWidth);
        var y1 = Math.Clamp((int)Math.Ceiling(wordRect.Bottom), y0 + 1, imgHeight);

        var buckets = new Dictionary<int, (long SumR, long SumG, long SumB, int Score, int Count)>();
        for (var y = y0; y < y1; y++)
        {
            var rowOffset = y * stride;
            for (var x = x0; x < x1; x++)
            {
                var idx = rowOffset + x * 4;
                var b = bytes[idx];
                var g = bytes[idx + 1];
                var r = bytes[idx + 2];

                var dist = Math.Abs(r - bg.R) + Math.Abs(g - bg.G) + Math.Abs(b - bg.B);
                if (dist < 65)
                    continue;

                var key = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                if (buckets.TryGetValue(key, out var acc))
                    buckets[key] = (acc.SumR + r, acc.SumG + g, acc.SumB + b, acc.Score + dist, acc.Count + 1);
                else
                    buckets[key] = (r, g, b, dist, 1);
            }
        }

        if (buckets.Count == 0)
            return null;

        var best = buckets.Values.OrderByDescending(v => v.Score).First();
        return Drawing.Color.FromArgb(
            (int)(best.SumR / best.Count),
            (int)(best.SumG / best.Count),
            (int)(best.SumB / best.Count));
    }

    private static int ColorDistance(Drawing.Color a, Drawing.Color b)
    {
        return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    }

    private static string JoinPlainLines(IReadOnlyList<OcrFormattedLine> lines)
    {
        var sb = new StringBuilder(lines[0].Text);
        for (var i = 0; i < lines.Count - 1; i++)
        {
            sb.Append(lines[i].BreakAfter ? '\n' : ' ');
            sb.Append(lines[i + 1].Text);
        }
        return sb.ToString();
    }
}
