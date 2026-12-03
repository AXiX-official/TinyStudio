using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Models;
using TinyStudio.Views;

namespace TinyStudio.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    private string _searchTextWorkspace = string.Empty;
    
    [ObservableProperty]
    private DataGridCollectionView _filteredAssetsWorkspace;
    
    private List<AssetWrapper> _assetsWorkspace;

    public TypeFilterViewModel TypeFilterWorkspace { get; }

    private readonly AssetFilter _assetFilterWorkspace = new();

    private readonly Debouncer _searchWorkspaceDebouncer = new(TimeSpan.FromMilliseconds(150));

    [ObservableProperty]
    private bool _useRegexWorkspace;
    
    [ObservableProperty]
    private AssetWrapper? _selectedAssetWorkspace;

    [ObservableProperty] 
    private ObservableCollection<AssetWrapper> _selectedAssetsWorkspace = new();

    private void ResetWorkspace()
    {
        SelectedAssetWorkspace = null;
        SearchTextWorkspace = string.Empty;
        TypeFilterWorkspace.Reset(Array.Empty<string>());
        _assetsWorkspace = new();
        _assetFilterWorkspace.Reset();
        SelectedAssetsWorkspace = new();
        FilteredAssetsWorkspace = new DataGridCollectionView(Array.Empty<AssetWrapper>())
        {
            Filter = FilterAssetsWorkspace
        };
    }
    
    private bool FilterAssetsWorkspace(object item)
    {
        return item is AssetWrapper asset && _assetFilterWorkspace.Matches(asset);
    }
    
    partial void OnSearchTextWorkspaceChanged(string value) => ScheduleWorkspaceSearchRefresh();

    partial void OnUseRegexWorkspaceChanged(bool value) => ScheduleWorkspaceSearchRefresh();
    
    private void ScheduleWorkspaceSearchRefresh()
    {
        _searchWorkspaceDebouncer.Run(() =>
        {
            _assetFilterWorkspace.UpdateSearchFilter(SearchTextWorkspace, UseRegexWorkspace);
            FilteredAssetsWorkspace.Refresh();
        });
    }
    
    [RelayCommand]
    private void RemoveFromWorkspace(AssetWrapper asset)
    {
        _assetsWorkspace.Remove(asset);
        FilteredAssetsWorkspace = new(_assetsWorkspace)
        {
            Filter = FilterAssetsWorkspace
        };
        var type = asset.TypeName;
        if (_assetsWorkspace.All(a => a.TypeName != type))
        {
            TypeFilterWorkspace.Remove(type);
        }
    }
    
    partial void OnSelectedAssetWorkspaceChanged(AssetWrapper? value)
    {
        if (SelectedFileTab?.Content is not Workspace)
        {
            return;
        }

        RefreshDump();
        SelectedAsset?.OnPropertyChanged(nameof(AssetWrapper.Name));
        UpdatePreviewControl(value);
    }
}