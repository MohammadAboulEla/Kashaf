using System.IO;
using System.Text.Json;
using Kashaf.Services;

namespace Kashaf.Models;

public sealed record WidgetTheme
{
    public string Id { get; init; } = "midnight";
    public string Name { get; init; } = "Midnight Card";
    public string Background { get; init; } = "#F2202225";
    public string BorderBrush { get; init; } = "#33FFFFFF";
    public double BorderThickness { get; init; } = 1.0;
    public double CornerRadius { get; init; } = 10.0;
    public string SourceForeground { get; init; } = "#FF9EA4B0";
    public string TranslationForeground { get; init; } = "#FFFFFFFF";
    public string ButtonForeground { get; init; } = "#FFE4E6EB";
    public string ButtonBackground { get; init; } = "#22FFFFFF";
    public string? AccentBarBrush { get; init; }
    public string Padding { get; init; } = "14,10";
    public double ShadowOpacity { get; init; } = 0.45;
    public double ShadowBlur { get; init; } = 16.0;
    public bool ShowActionButtons { get; init; } = true;
}

public static class WidgetThemeRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<WidgetTheme> BuiltInThemes { get; } =
    [
        new WidgetTheme
        {
            Id = "midnight",
            Name = "Midnight Card (Default)",
            Background = "#F2202225",
            BorderBrush = "#33FFFFFF",
            BorderThickness = 1.0,
            CornerRadius = 10.0,
            SourceForeground = "#FF9EA4B0",
            TranslationForeground = "#FFFFFFFF",
            ButtonForeground = "#FFE4E6EB",
            ButtonBackground = "#22FFFFFF",
            AccentBarBrush = null,
            Padding = "14,10",
            ShadowOpacity = 0.45,
            ShadowBlur = 16.0
        },
        new WidgetTheme
        {
            Id = "frosted-light",
            Name = "Frosted Light",
            Background = "#F4FFFFFF",
            BorderBrush = "#24000000",
            BorderThickness = 1.0,
            CornerRadius = 12.0,
            SourceForeground = "#FF667085",
            TranslationForeground = "#FF181A1F",
            ButtonForeground = "#FF344054",
            ButtonBackground = "#14000000",
            AccentBarBrush = null,
            Padding = "14,10",
            ShadowOpacity = 0.25,
            ShadowBlur = 14.0
        },
        new WidgetTheme
        {
            Id = "gaming-hud",
            Name = "Gaming HUD",
            Background = "#EB0D1117",
            BorderBrush = "#CC00D4FF",
            BorderThickness = 1.5,
            CornerRadius = 4.0,
            SourceForeground = "#FF7DD3FC",
            TranslationForeground = "#FFE6F7FF",
            ButtonForeground = "#FFE6F7FF",
            ButtonBackground = "#2200D4FF",
            AccentBarBrush = "#FF00D4FF",
            Padding = "14,10",
            ShadowOpacity = 0.55,
            ShadowBlur = 14.0
        },
        new WidgetTheme
        {
            Id = "emerald-glass",
            Name = "Emerald Accent",
            Background = "#F0121C1B",
            BorderBrush = "#4034D399",
            BorderThickness = 1.0,
            CornerRadius = 12.0,
            SourceForeground = "#FF86EFAC",
            TranslationForeground = "#FFECFDF5",
            ButtonForeground = "#FFECFDF5",
            ButtonBackground = "#2234D399",
            AccentBarBrush = "#FF34D399",
            Padding = "14,10",
            ShadowOpacity = 0.45,
            ShadowBlur = 16.0
        },
        new WidgetTheme
        {
            Id = "minimal-pill",
            Name = "Minimal Pill",
            Background = "#E8141416",
            BorderBrush = "#26FFFFFF",
            BorderThickness = 1.0,
            CornerRadius = 20.0,
            SourceForeground = "#FF9EA4B0",
            TranslationForeground = "#FFFFFFFF",
            ButtonForeground = "#FFE4E6EB",
            ButtonBackground = "#20FFFFFF",
            AccentBarBrush = null,
            Padding = "14,7",
            ShadowOpacity = 0.40,
            ShadowBlur = 12.0
        },
        new WidgetTheme
        {
            Id = "warm-paper",
            Name = "Warm Paper",
            Background = "#F7FBF7EF",
            BorderBrush = "#3D8B6F47",
            BorderThickness = 1.0,
            CornerRadius = 10.0,
            SourceForeground = "#FF7A6855",
            TranslationForeground = "#FF2C241B",
            ButtonForeground = "#FF4A3B2C",
            ButtonBackground = "#188B6F47",
            AccentBarBrush = "#FFD97706",
            Padding = "14,10",
            ShadowOpacity = 0.25,
            ShadowBlur = 14.0
        }
    ];

    private static readonly Lock CacheLock = new();
    private static IReadOnlyList<WidgetTheme>? _cachedThemes;
    private static bool _cachedFileExisted;
    private static DateTime _cachedLastWriteUtc;

    public static IReadOnlyList<WidgetTheme> GetAllThemes()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var customPath = Path.Combine(appData, "Kashaf", "themes.json");
        var exists = File.Exists(customPath);
        var lastWriteUtc = exists ? File.GetLastWriteTimeUtc(customPath) : DateTime.MinValue;

        lock (CacheLock)
        {
            if (_cachedThemes is not null &&
                _cachedFileExisted == exists &&
                _cachedLastWriteUtc == lastWriteUtc)
            {
                return _cachedThemes;
            }

            var merged = BuiltInThemes.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

            try
            {
                if (exists)
                {
                    var json = File.ReadAllText(customPath);
                    var customThemes = JsonSerializer.Deserialize<List<WidgetTheme>>(json, JsonOptions);
                    if (customThemes is not null)
                    {
                        foreach (var theme in customThemes)
                        {
                            if (!string.IsNullOrWhiteSpace(theme.Id))
                                merged[theme.Id] = theme;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("WidgetThemeRegistry.GetAllThemes", ex);
            }

            _cachedThemes = merged.Values.ToList();
            _cachedFileExisted = exists;
            _cachedLastWriteUtc = lastWriteUtc;
            return _cachedThemes;
        }
    }

    public static WidgetTheme GetById(string? id)
    {
        var all = GetAllThemes();
        if (!string.IsNullOrWhiteSpace(id))
        {
            var match = all.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return BuiltInThemes[0];
    }
}
