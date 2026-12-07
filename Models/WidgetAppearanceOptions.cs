namespace Kashaf.Models;

public sealed record WidgetAppearanceOptions
{
    public required WidgetTheme Theme { get; init; }
    public string FontFamily { get; init; } = "Rubik";
    public int FontSize { get; init; } = 17;
    public string FontWeight { get; init; } = "Medium";
    public double LineHeightMultiplier { get; init; } = 1.35;
    public PopupTextAlignmentOption TextAlignment { get; init; } = PopupTextAlignmentOption.Smart;
    public bool ShowOriginalText { get; init; } = true;
    public bool ShowShadow { get; init; } = true;
    public int MaxWidth { get; init; } = 420;

    public static WidgetAppearanceOptions FromSettings(AppSettings settings, WidgetTheme theme)
    {
        return new WidgetAppearanceOptions
        {
            Theme = theme,
            FontFamily = settings.PopupFontFamily,
            FontSize = settings.PopupFontSize,
            FontWeight = settings.PopupFontWeight,
            LineHeightMultiplier = settings.PopupLineHeight,
            TextAlignment = settings.PopupTextAlignment,
            ShowOriginalText = settings.ShowOriginalText,
            ShowShadow = settings.ShowWidgetShadow,
            MaxWidth = settings.PopupMaxWidth
        };
    }
}
