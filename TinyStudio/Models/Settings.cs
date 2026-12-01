using CommunityToolkit.Mvvm.ComponentModel;

namespace TinyStudio.Models;

public partial class Settings : ObservableObject
{
    [ObservableProperty]
    private string _theme = "Default";
    [ObservableProperty]
    private Game _gameType = Game.Normal;
    [ObservableProperty]
    private UnityCNKey? _unityCNKey;
    [ObservableProperty]
    private bool _enableLogCompression = true;
    [ObservableProperty]
    private int _logFilesToKeep = 2;
    [ObservableProperty]
    private bool _enableDump;
    [ObservableProperty]
    private bool _enablePreview = true;
    [ObservableProperty]
    private bool _enableConsole = true;
    [ObservableProperty]
    private LogLevel _consoleLogLevel = LogLevel.Info;
}
