using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Models;
using TinyStudio.Service;
using TinyStudio.Views;
using UnityAsset.NET;
using UnityAsset.NET.BundleFiles;

namespace TinyStudio.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    [RelayCommand]
    private async Task SetUnityCnKey()
    {
        var viewModel = new UnityCNKeyWindowViewModel(Settings);
        var result = await viewModel.ShowDialogAsync(_window!);
    
        if (result != null)
        {
            UnityAsset.NET.Setting.DefaultUnityCNKey = result.Key;
        }
    }
    
    [ObservableProperty] 
    private string _defaultUnityVersion = string.Empty;
    
    partial void OnDefaultUnityVersionChanged(string value)
    {
        UnityAsset.NET.Setting.DefaultUnityVerion = value;
        LogService.Info($"Default Unity Version set to {value}");
    }
    
    [RelayCommand]
    private void Setting()
    {
        
    }
    
    public IReadOnlyList<Game> AvailableGames { get; } = Enum.GetValues<Game>();
    
    [RelayCommand]
    private void TogglePreview() => Settings.EnablePreview = !Settings.EnablePreview;

    [RelayCommand]
    private void ToggleDump() => Settings.EnableDump = !Settings.EnableDump;
    
    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _settingsService.SaveSettings(Settings);

        switch (e.PropertyName)
        {
            case nameof(Settings.GameType):
            {
                OnGameTypeChanged(Settings.GameType);
                break;
            }
            case nameof(Settings.UnityCNKey):
            {
                OnUnityCNKeyChanged(Settings.UnityCNKey);
                break;
            }
            case nameof(Settings.EnablePreview):
            {
                ApplyPreviewTabState();
                break;
            }
            case nameof(Settings.EnableDump):
            {
                ApplyDumpTabState();
                break;
            }
            case nameof(Settings.EnableConsole):
            {
                ApplyConsoleTabState();
                break;
            }
        }
    }
    
    private void ApplyViewTabState(TabItemViewModel? tab, bool visible)
    {
        if (tab is null)
        {
            return;
        }

        if (visible)
        {
            if (ViewTabs.Contains(tab))
            {
                return;
            }

            ViewTabs.Add(tab);
            SelectedViewTab = tab;
            return;
        }

        if (!ViewTabs.Remove(tab))
        {
            return;
        }

        if (ReferenceEquals(SelectedViewTab, tab))
        {
            SelectedViewTab = ViewTabs.FirstOrDefault();
        }
    }

    private void ApplyPreviewTabState()
    {
        ApplyViewTabState(_previewTab, Settings.EnablePreview);
        UpdatePreviewControl(CurrentSelectedAsset);
    }

    private void ApplyDumpTabState()
    {
        if (!Settings.EnableDump)
        {
            if (_dumpTab is not null)
            {
                ApplyViewTabState(_dumpTab, false);
            }

            // A dump still running would otherwise outlive the tab and write into a view model nobody can see.
            _dumpViewModel?.Dispose();
            _dumpViewModel = null;
            _dumpTab = null;
            return;
        }

        if (_dumpTab is null)
        {
            _dumpViewModel = new DumpViewModel();
            _dumpTab = new TabItemViewModel
            {
                Header = "Dump",
                Content = new DumpView { DataContext = _dumpViewModel }
            };
        }

        ApplyViewTabState(_dumpTab, true);
        RefreshDump();
    }

    private void ApplyConsoleTabState()
    {
        ApplyViewTabState(_consoleTab, Settings.EnableConsole);
    }

    private void OnGameTypeChanged(Game gameType)
    {
        _fileSystem = CreateFileSystem(gameType);
        _assetManager = new AssetManager(_fileSystem, options: UnitySessionOptions);

        ApplyGameProfile(gameType);
    }
    
    private void ApplyGameProfile(Game gameType)
    {
        switch (gameType)
        {
            case Game.AzurPromilia:
            {
                Settings.UnityCNKey = new UnityCNKey()
                {
                    Name = "AzurPromilia",
                    Key = "7A346C32336268352333356826333231"
                };
                UnityCN.Signature = "#$manjuuunity*!@";
                DefaultUnityVersion = "2022.3.62f3";
                break;
            }
            default:
            {
                UnityCN.Signature = "#$unity3dchina!@";
                break;
            }
        }

        LogService.Info($"Game type set to {gameType}.");
    }

    private void OnUnityCNKeyChanged(UnityCNKey? unityCNKey)
    {
        UnityAsset.NET.Setting.DefaultUnityCNKey = unityCNKey?.Key;
    }
}