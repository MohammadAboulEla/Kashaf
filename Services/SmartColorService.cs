using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using Drawing = System.Drawing;

namespace Kashaf.Services;

public static class SmartColorService
{
    public static byte ExtractAlpha(string? hexColor, byte fallback = 0xF2)
    {
        if (!string.IsNullOrWhiteSpace(hexColor))
        {
            var raw = hexColor.Trim();
            if (raw.StartsWith('#') && raw.Length == 9 &&
                byte.TryParse(raw.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a))
            {
                return a;
            }
        }
        return fallback;
    }

    public static (string BackgroundHex, string TextHex) ExtractColors(Drawing.Bitmap bitmap, byte backgroundAlpha = 0xF2)
    {
        var (bg, fg) = ExtractRawColors(bitmap);
        return (
            $"#{backgroundAlpha:X2}{bg.R:X2}{bg.G:X2}{bg.B:X2}",
            $"#FF{fg.R:X2}{fg.G:X2}{fg.B:X2}");
    }

    public static (Drawing.Color Background, Drawing.Color Foreground) ExtractRawColors(Drawing.Bitmap bitmap)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        if (width <= 0 || height <= 0)
            return (Drawing.Color.FromArgb(0x20, 0x22, 0x25), Drawing.Color.White);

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
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), bytes, y * stride, stride);
                }
            }

            var totalPixels = (long)width * height;
            var step = Math.Max(1, (int)Math.Sqrt(totalPixels / 6000.0));

            var borderX = Math.Max(1, (int)(width * 0.12));
            var borderY = Math.Max(1, (int)(height * 0.12));

            // 1. Detect dominant background color from the outer perimeter ring.
            var bgBuckets = new Dictionary<int, (long SumR, long SumG, long SumB, int Count)>();
            for (var y = 0; y < height; y += step)
            {
                var rowOffset = y * stride;
                var inBorderY = y < borderY || y >= height - borderY;

                for (var x = 0; x < width; x += step)
                {
                    if (!inBorderY && x >= borderX && x < width - borderX)
                        continue;

                    var idx = rowOffset + x * 4;
                    var b = bytes[idx];
                    var g = bytes[idx + 1];
                    var r = bytes[idx + 2];

                    var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                    if (bgBuckets.TryGetValue(key, out var acc))
                        bgBuckets[key] = (acc.SumR + r, acc.SumG + g, acc.SumB + b, acc.Count + 1);
                    else
                        bgBuckets[key] = (r, g, b, 1);
                }
            }

            var bg = Drawing.Color.FromArgb(0x20, 0x22, 0x25);
            if (bgBuckets.Count > 0)
            {
                var bestBg = bgBuckets.Values.OrderByDescending(v => v.Count).First();
                bg = Drawing.Color.FromArgb(
                    (int)(bestBg.SumR / bestBg.Count),
                    (int)(bestBg.SumG / bestBg.Count),
                    (int)(bestBg.SumB / bestBg.Count));
            }

            var bgLum = RelativeLuminance(bg.R, bg.G, bg.B);

            // 2. Detect dominant high-contrast foreground (text) color from interior pixels.
            var fgBuckets = new Dictionary<int, (long SumR, long SumG, long SumB, double SumContrast, int Count)>();
            for (var y = 0; y < height; y += step)
            {
                var rowOffset = y * stride;
                for (var x = 0; x < width; x += step)
                {
                    var idx = rowOffset + x * 4;
                    var b = bytes[idx];
                    var g = bytes[idx + 1];
                    var r = bytes[idx + 2];

                    var contrast = ContrastRatio(bgLum, RelativeLuminance(r, g, b));
                    var dist = Math.Abs(r - bg.R) + Math.Abs(g - bg.G) + Math.Abs(b - bg.B);
                    if (contrast < 1.55 && dist < 75)
                        continue;

                    var key = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                    if (fgBuckets.TryGetValue(key, out var acc))
                        fgBuckets[key] = (acc.SumR + r, acc.SumG + g, acc.SumB + b, acc.SumContrast + contrast, acc.Count + 1);
                    else
                        fgBuckets[key] = (r, g, b, contrast, 1);
                }
            }

            Drawing.Color fg;
            if (fgBuckets.Count > 0)
            {
                var bestFg = fgBuckets.Values
                    .OrderByDescending(v => v.Count * (1.0 + (v.SumContrast / v.Count) * 0.35))
                    .First();

                fg = Drawing.Color.FromArgb(
                    (int)(bestFg.SumR / bestFg.Count),
                    (int)(bestFg.SumG / bestFg.Count),
                    (int)(bestFg.SumB / bestFg.Count));

                var fgContrast = ContrastRatio(bgLum, RelativeLuminance(fg.R, fg.G, fg.B));
                var fgDist = Math.Abs(fg.R - bg.R) + Math.Abs(fg.G - bg.G) + Math.Abs(fg.B - bg.B);
                if (fgContrast < 1.55 && fgDist < 80)
                    fg = bgLum > 0.45 ? Drawing.Color.FromArgb(0x1C, 0x1C, 0x1C) : Drawing.Color.FromArgb(0xF5, 0xF5, 0xF5);
            }
            else
            {
                fg = bgLum > 0.45 ? Drawing.Color.FromArgb(0x1C, 0x1C, 0x1C) : Drawing.Color.FromArgb(0xF5, 0xF5, 0xF5);
            }

            return (bg, fg);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static double ContrastRatio(double lum1, double lum2)
    {
        var hi = Math.Max(lum1, lum2);
        var lo = Math.Min(lum1, lum2);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double RelativeLuminance(byte r, byte g, byte b)
    {
        static double Linearize(byte c)
        {
            var s = c / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linearize(r) + 0.7152 * Linearize(g) + 0.0722 * Linearize(b);
    }
}
