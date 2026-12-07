using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kashaf.Models;

namespace Kashaf.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsPath;

    public SettingsService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _settingsPath = Path.Combine(appData, "Kashaf", "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
                return Normalize(new AppSettings());

            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            return Normalize(settings);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("SettingsService.Load", ex);
            try
            {
                if (File.Exists(_settingsPath))
                    File.Copy(_settingsPath, _settingsPath + ".bad", overwrite: true);
            }
            catch (Exception backupEx)
            {
                AppLogger.LogError("SettingsService.BackupBad", backupEx);
            }
            return Normalize(new AppSettings());
        }
    }

    public void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var tmpPath = _settingsPath + ".tmp";
        File.WriteAllText(tmpPath, json);
        File.Move(tmpPath, _settingsPath, overwrite: true);
    }

    public static void ExportTo(string filePath, AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public static AppSettings ImportFrom(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid settings file.");
        return Normalize(settings);
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        if (settings.TriggerVirtualKeys is null || settings.TriggerVirtualKeys.Count == 0)
        {
            settings.TriggerVirtualKeys = TriggerKeyHelper.FromLegacyOption(settings.TriggerKey);
        }
        else
        {
            settings.TriggerVirtualKeys = settings.TriggerVirtualKeys
                .Select(TriggerKeyHelper.NormalizeVk)
                .Distinct()
                .ToList();
        }

        settings.ScopedApps = settings.ScopedApps is null
            ? []
            : settings.ScopedApps
                .Select(a => a?.Trim() ?? string.Empty)
                .Where(a => a.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        settings.SavedWidgetThemes ??= [];
        settings.SavedSelectionStyles ??= [];
        settings.SavedStylePresets ??= [];
        settings.CollapsedSections ??= [];
        settings.DismissMode ??= settings.GetEffectiveDismissMode();

        // Migrate legacy WidgetThemes to unified StylePresets when not already present.
        foreach (var legacyWidget in settings.SavedWidgetThemes)
        {
            if (string.IsNullOrWhiteSpace(legacyWidget.Id))
                continue;
            if (settings.SavedStylePresets.Any(p => string.Equals(p.Id, legacyWidget.Id, StringComparison.OrdinalIgnoreCase)) ||
                StylePresetRegistry.IsBuiltIn(legacyWidget.Id))
            {
                continue;
            }

            var matchingSelection = settings.SavedSelectionStyles.FirstOrDefault(
                s => string.Equals(s.Id, settings.SelectionStyleId, StringComparison.OrdinalIgnoreCase))
                ?? SelectionStyleRegistry.GetById(settings.SelectionStyleId);

            settings.SavedStylePresets.Add(new StylePreset
            {
                Id = legacyWidget.Id,
                Name = legacyWidget.Name,
                Widget = legacyWidget,
                Selection = matchingSelection with { Id = legacyWidget.Id, Name = legacyWidget.Name }
            });
        }

        settings.Profiles ??= [];
        if (!settings.Profiles.Any(p => string.Equals(p.Id, ProfileRegistry.DefaultProfileId, StringComparison.OrdinalIgnoreCase)))
        {
            var defaultProfile = ProfileRegistry.CreateDefaultProfile();
            defaultProfile.CopyFromSettings(settings);
            settings.Profiles.Insert(0, defaultProfile);
        }

        if (!settings.Profiles.Any(p => string.Equals(p.Id, ProfileRegistry.PetitPlanetProfileId, StringComparison.OrdinalIgnoreCase)))
        {
            settings.Profiles.Add(ProfileRegistry.CreatePetitPlanetProfile());
        }

        if (!settings.Profiles.Any(p => string.Equals(p.Id, ProfileRegistry.WebBrowsersProfileId, StringComparison.OrdinalIgnoreCase)))
        {
            settings.Profiles.Add(ProfileRegistry.CreateWebBrowsersProfile());
        }

        if (!settings.Profiles.Any(p => string.Equals(p.Id, ProfileRegistry.ReadingPdfProfileId, StringComparison.OrdinalIgnoreCase)))
        {
            settings.Profiles.Add(ProfileRegistry.CreateReadingPdfProfile());
        }

        foreach (var profile in settings.Profiles)
        {
            profile.TriggerVirtualKeys = profile.TriggerVirtualKeys is { Count: > 0 }
                ? profile.TriggerVirtualKeys.Select(TriggerKeyHelper.NormalizeVk).Distinct().ToList()
                : [TriggerKeyHelper.VK_SHIFT];
            profile.LinkedApps = profile.LinkedApps is null
                ? []
                : profile.LinkedApps
                    .Select(a => a?.Trim() ?? string.Empty)
                    .Where(a => a.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
        }

        var activeProfile = settings.Profiles.FirstOrDefault(
            p => string.Equals(p.Id, settings.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
            ?? settings.Profiles[0];
        settings.ActiveProfileId = activeProfile.Id;
        activeProfile.ApplyToSettings(settings);

        return settings;
    }
}
