using System;
using System.IO;
using System.Text.Json;
using TinyStudio.Models;

namespace TinyStudio.Service;

public class SettingsService
{
    private readonly string _settingsFilePath;

    public SettingsService()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var appFolderPath = Path.Combine(appDataPath, "TinyStudio");
        if (!Directory.Exists(appFolderPath))
        {
            Directory.CreateDirectory(appFolderPath);
        }
        _settingsFilePath = Path.Combine(appFolderPath, "settings.json");
    }

    public Settings LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new Settings();
            }

            var json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize(json, AppJsonContext.Default.SettingsFile)?.ToSettings() ?? new Settings();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogService.Warning($"Failed to load settings, using defaults: {ex.Message}");
            return new Settings();
        }
    }

    public void SaveSettings(Settings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(SettingsFile.From(settings), AppJsonContext.Default.SettingsFile);
            var temporaryPath = _settingsFilePath + ".tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _settingsFilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogService.Warning($"Failed to save settings: {ex.Message}");
        }
    }
}
