using CommunityToolkit.Mvvm.ComponentModel;

namespace TinyStudio.Models;

public partial class SelectableLogLevel : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public LogLevel Level { get; }

    public SelectableLogLevel(LogLevel level, bool isSelected = false)
    {
        Level = level;
        _isSelected = isSelected;
    }
}