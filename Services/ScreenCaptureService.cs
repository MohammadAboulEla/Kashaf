using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Ocri.Services;

public static class ScreenCaptureService
{
    private const int PaddingPx = 6;
    private const int MinDimensionPx = 36;

    public static Drawing.Rectangle ComputeCaptureRect(Drawing.Point start, Drawing.Point end)
    {
        var left = Math.Min(start.X, end.X) - PaddingPx;
        var top = Math.Min(start.Y, end.Y) - PaddingPx;
        var right = Math.Max(start.X, end.X) + PaddingPx;
        var bottom = Math.Max(start.Y, end.Y) + PaddingPx;

        var width = right - left;
        var height = bottom - top;

        if (width < MinDimensionPx)
        {
            var expand = (MinDimensionPx - width) / 2;
            left -= expand;
            width = MinDimensionPx;
        }

        if (height < MinDimensionPx)
        {
            var expand = (MinDimensionPx - height) / 2;
            top -= expand;
            height = MinDimensionPx;
        }

        var virtualScreen = Forms.SystemInformation.VirtualScreen;
        var clamped = Drawing.Rectangle.Intersect(
            new Drawing.Rectangle(left, top, width, height),
            virtualScreen);

        return clamped;
    }

    public static Drawing.Bitmap CaptureRegion(Drawing.Rectangle rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            throw new ArgumentException("Capture rectangle must have positive dimensions.", nameof(rect));

        var raw = new Drawing.Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppPArgb);
        using (var g = Drawing.Graphics.FromImage(raw))
        {
            g.CopyFromScreen(rect.Location, Drawing.Point.Empty, rect.Size, Drawing.CopyPixelOperation.SourceCopy);
        }

        // Upscale small captures (e.g. single words) 2x so Windows OCR recognizes small UI fonts reliably.
        if (rect.Width < 300 || rect.Height < 100)
        {
            var upscaled = new Drawing.Bitmap(rect.Width * 2, rect.Height * 2, PixelFormat.Format32bppPArgb);
            using (var g = Drawing.Graphics.FromImage(upscaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(raw, new Drawing.Rectangle(0, 0, upscaled.Width, upscaled.Height));
            }
            raw.Dispose();
            return upscaled;
        }

        return raw;
    }
}
