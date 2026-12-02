namespace TinyStudio.Models;

public sealed class SettingsFile
{
    public string Theme { get; set; } = "Default";
    public Game GameType { get; set; } = Game.Normal;
    public UnityCNKey? UnityCNKey { get; set; }
    public bool EnableLogCompression { get; set; } = true;
    public int LogFilesToKeep { get; set; } = 2;
    public bool EnableDump { get; set; }
    public bool EnablePreview { get; set; } = true;
    public bool EnableConsole { get; set; } = true;
    public LogLevel ConsoleLogLevel { get; set; } = LogLevel.Info;

    public static SettingsFile From(Settings settings) => new()
    {
        Theme = settings.Theme,
        GameType = settings.GameType,
        UnityCNKey = settings.UnityCNKey,
        EnableLogCompression = settings.EnableLogCompression,
        LogFilesToKeep = settings.LogFilesToKeep,
        EnableDump = settings.EnableDump,
        EnablePreview = settings.EnablePreview,
        EnableConsole = settings.EnableConsole,
        ConsoleLogLevel = settings.ConsoleLogLevel
    };

    public Settings ToSettings() => new()
    {
        Theme = Theme,
        GameType = GameType,
        UnityCNKey = UnityCNKey,
        EnableLogCompression = EnableLogCompression,
        LogFilesToKeep = LogFilesToKeep,
        EnableDump = EnableDump,
        EnablePreview = EnablePreview,
        EnableConsole = EnableConsole,
        ConsoleLogLevel = ConsoleLogLevel
    };
}