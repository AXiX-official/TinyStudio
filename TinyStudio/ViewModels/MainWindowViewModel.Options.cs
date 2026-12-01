using System;
using System.Collections.Generic;
using System.ComponentModel;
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
    private void TogglePreview()
    {
        if (_previewTab == null) return;

        if (ViewTabs.Contains(_previewTab))
        {
            ViewTabs.Remove(_previewTab);
        }
        else
        {
            ViewTabs.Add(_previewTab);
            SelectedViewTab = _previewTab;
        }
    }
    
    [RelayCommand]
    private void ToggleDump()
    {
        
        if (_dumpTab != null && ViewTabs.Contains(_dumpTab))
        {
            if (_dumpTab == null) return;
            ViewTabs.Remove(_dumpTab);
            _dumpViewModel?.SetText(string.Empty);
            _dumpViewModel = null;
            _dumpTab = null;
        }
        else
        {
            _dumpViewModel = new DumpViewModel();
            _dumpTab = new TabItemViewModel
            {
                Header = "Dump",
                Content = new DumpView { DataContext = _dumpViewModel }
            };
            ViewTabs.Add(_dumpTab);
            SelectedViewTab = _dumpTab;
            _dumpViewModel.UpdateDumpContent(SelectedAsset);
        }
    }
    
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
        }
    }

    private void OnGameTypeChanged(Game gameType)
    {
        _fileSystem = CreateFileSystem(gameType);
        _assetManager = new AssetManager(_fileSystem, options: UnitySessionOptions);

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