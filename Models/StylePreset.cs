namespace Kashaf.Models;

public sealed record StylePreset
{
    public string Id { get; init; } = "midnight";
    public string Name { get; init; } = "Midnight Card (Default)";
    public WidgetTheme Widget { get; init; } = new();
    public SelectionStyle Selection { get; init; } = new();
}

public static class StylePresetRegistry
{
    public static IReadOnlyList<StylePreset> BuiltInPresets { get; } = BuildBuiltInPresets();

    private static IReadOnlyList<StylePreset> BuildBuiltInPresets()
    {
        var midnightWidget = WidgetThemeRegistry.GetById("midnight");
        var frostedWidget = WidgetThemeRegistry.GetById("frosted-light");
        var gamingWidget = WidgetThemeRegistry.GetById("gaming-hud");
        var emeraldWidget = WidgetThemeRegistry.GetById("emerald-glass");
        var minimalWidget = WidgetThemeRegistry.GetById("minimal-pill");

        var oceanSelection = SelectionStyleRegistry.GetById("ocean-blue");
        var neonSelection = SelectionStyleRegistry.GetById("neon-cyan");
        var emeraldSelection = SelectionStyleRegistry.GetById("emerald-focus");

        var petitWidget = new WidgetTheme
        {
            Id = "petit-planet",
            Name = "Petit Planet",
            Background = "#FFDFC07E",
            BorderBrush = "#FFDFC07E",
            BorderThickness = 0.0,
            CornerRadius = 24.0,
            SourceForeground = "#FF7A6855",
            TranslationForeground = "#FF715A39",
            ButtonForeground = "#FF4A3B2C",
            ButtonBackground = "#188B6F47",
            AccentBarBrush = null,
            Padding = "14,10",
            ShadowOpacity = 0.25,
            ShadowBlur = 14.0,
            ShowActionButtons = false
        };

        var petitSelection = new SelectionStyle
        {
            Id = "petit-planet",
            Name = "Petit Planet",
            FillColor = "#DFC182",
            FillOpacity = 15,
            BorderColor = "#715A39",
            BorderOpacity = 100,
            BorderThickness = 2.0,
            CornerRadius = 3.0,
            DashedBorder = true
        };

        return
        [
            new StylePreset { Id = "midnight", Name = "Midnight Card (Default)", Widget = midnightWidget, Selection = oceanSelection },
            new StylePreset { Id = "frosted-light", Name = "Frosted Light", Widget = frostedWidget, Selection = oceanSelection },
            new StylePreset { Id = "gaming-hud", Name = "Gaming HUD", Widget = gamingWidget, Selection = neonSelection },
            new StylePreset { Id = "emerald-glass", Name = "Emerald Accent", Widget = emeraldWidget, Selection = emeraldSelection },
            new StylePreset { Id = "minimal-pill", Name = "Minimal Pill", Widget = minimalWidget, Selection = oceanSelection },
            new StylePreset { Id = "petit-planet", Name = "Petit Planet", Widget = petitWidget, Selection = petitSelection }
        ];
    }

    public static StylePreset GetById(string? id, IReadOnlyList<StylePreset>? saved = null)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            if (saved is not null)
            {
                foreach (var preset in saved)
                {
                    if (string.Equals(preset.Id, id, StringComparison.OrdinalIgnoreCase))
                        return preset;
                }
            }

            foreach (var preset in BuiltInPresets)
            {
                if (string.Equals(preset.Id, id, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }
        }

        return BuiltInPresets[0];
    }

    public static bool IsBuiltIn(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        foreach (var preset in BuiltInPresets)
        {
            if (string.Equals(preset.Id, id, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
