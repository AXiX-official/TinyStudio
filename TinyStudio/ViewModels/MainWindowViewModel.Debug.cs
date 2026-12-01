using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Models;

namespace TinyStudio.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    public IReadOnlyList<SelectableLogLevel> AvailableLevels { get; } =
        Enum.GetValues<LogLevel>()
            .Select(l => new SelectableLogLevel(l))
            .ToList();
    
    [ObservableProperty]
    private SelectableLogLevel? _selectedLogLevel;
    
    partial void OnSelectedLogLevelChanged(SelectableLogLevel? value)
    {
        if (value is null) return;
        _consoleLogViewModel?.MinimumLevel = value.Level;
        Settings.ConsoleLogLevel = value.Level;
        _settingsService.SaveSettings(Settings);
    }

    private void InitSelectLogLevel()
    {
        SelectedLogLevel = AvailableLevels.FirstOrDefault(l => l.Level == Settings.ConsoleLogLevel)
                           ?? AvailableLevels.FirstOrDefault();
    }
    
    [RelayCommand]
    private void ToggleConsole()
    {
        if (_consoleTab == null) return;

        if (ViewTabs.Contains(_consoleTab))
        {
            ViewTabs.Remove(_consoleTab);
        }
        else
        {
            ViewTabs.Add(_consoleTab);
            SelectedViewTab = _consoleTab;
        }
    }
}