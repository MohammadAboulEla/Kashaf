using System.Globalization;
using System.Windows.Media;
using WpfColor = System.Windows.Media.Color;

namespace Kashaf.Models;

public sealed record SelectionStyle
{
    public string Id { get; init; } = "ocean-blue";
    public string Name { get; init; } = "Ocean Blue (Default)";
    public string FillColor { get; init; } = "#0078D4";
    public int FillOpacity { get; init; } = 16;
    public string BorderColor { get; init; } = "#0078D4";
    public int BorderOpacity { get; init; } = 100;
    public double BorderThickness { get; init; } = 1.5;
    public double CornerRadius { get; init; } = 3.0;
    public bool DashedBorder { get; init; }

    public SolidColorBrush CreateFillBrush() => CreateBrush(FillColor, FillOpacity, WpfColor.FromRgb(0x00, 0x78, 0xD4));

    public SolidColorBrush CreateBorderBrush() => CreateBrush(BorderColor, BorderOpacity, WpfColor.FromRgb(0x00, 0x78, 0xD4));

    private static SolidColorBrush CreateBrush(string hex, int opacityPercent, WpfColor fallback)
    {
        var baseColor = ParseHexRgb(hex, fallback);
        var alpha = (byte)Math.Clamp(Math.Round(opacityPercent / 100.0 * 255.0), 0, 255);
        var brush = new SolidColorBrush(WpfColor.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B));
        brush.Freeze();
        return brush;
    }

    public static WpfColor ParseHexRgb(string? text, WpfColor fallback)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            var raw = text.Trim();
            if (!raw.StartsWith('#'))
                raw = "#" + raw;

            if (raw.Length == 7 &&
                byte.TryParse(raw.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
                byte.TryParse(raw.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
                byte.TryParse(raw.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
            {
                return WpfColor.FromRgb(r, g, b);
            }

            if (raw.Length == 9 &&
                byte.TryParse(raw.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
                byte.TryParse(raw.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
                byte.TryParse(raw.AsSpan(7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
            {
                return WpfColor.FromRgb(r, g, b);
            }
        }
        return fallback;
    }
}

public static class SelectionStyleRegistry
{
    public static IReadOnlyList<SelectionStyle> BuiltInStyles { get; } =
    [
        new SelectionStyle
        {
            Id = "ocean-blue",
            Name = "Ocean Blue (Default)",
            FillColor = "#0078D4",
            FillOpacity = 16,
            BorderColor = "#0078D4",
            BorderOpacity = 100,
            BorderThickness = 1.5,
            CornerRadius = 3.0,
            DashedBorder = false
        },
        new SelectionStyle
        {
            Id = "neon-cyan",
            Name = "Neon Cyan",
            FillColor = "#00D4FF",
            FillOpacity = 14,
            BorderColor = "#00D4FF",
            BorderOpacity = 95,
            BorderThickness = 2.0,
            CornerRadius = 4.0,
            DashedBorder = false
        },
        new SelectionStyle
        {
            Id = "emerald-focus",
            Name = "Emerald Focus",
            FillColor = "#10B981",
            FillOpacity = 15,
            BorderColor = "#34D399",
            BorderOpacity = 95,
            BorderThickness = 1.5,
            CornerRadius = 6.0,
            DashedBorder = false
        },
        new SelectionStyle
        {
            Id = "amber-gold",
            Name = "Amber Gold",
            FillColor = "#F59E0B",
            FillOpacity = 15,
            BorderColor = "#FBBF24",
            BorderOpacity = 100,
            BorderThickness = 2.0,
            CornerRadius = 3.0,
            DashedBorder = false
        },
        new SelectionStyle
        {
            Id = "crimson-frame",
            Name = "Crimson Frame",
            FillColor = "#EF4444",
            FillOpacity = 14,
            BorderColor = "#F87171",
            BorderOpacity = 100,
            BorderThickness = 1.5,
            CornerRadius = 4.0,
            DashedBorder = false
        },
        new SelectionStyle
        {
            Id = "minimal-outline",
            Name = "Minimal Dashed",
            FillColor = "#FFFFFF",
            FillOpacity = 4,
            BorderColor = "#FFFFFF",
            BorderOpacity = 85,
            BorderThickness = 1.5,
            CornerRadius = 2.0,
            DashedBorder = true
        }
    ];

    public static SelectionStyle GetById(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var match = BuiltInStyles.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }
        return BuiltInStyles[0];
    }
}
