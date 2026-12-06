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
                return new AppSettings();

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
            return new AppSettings();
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
        settings.CollapsedSections ??= [];
        return settings;
    }
}
