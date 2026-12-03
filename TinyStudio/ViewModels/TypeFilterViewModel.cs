using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Models;

namespace TinyStudio.ViewModels;

public partial class TypeFilterViewModel : ObservableObject
{
    private readonly List<SelectableType> _types = new();
    private readonly Action<HashSet<string>, bool> _onSelectionChanged;

    private bool _suspendNotifications;

    public ObservableCollection<SelectableType> VisibleTypes { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    public TypeFilterViewModel(Action<HashSet<string>, bool> onSelectionChanged)
    {
        _onSelectionChanged = onSelectionChanged;
        UpdateSummary(selectedCount: 0, allSelected: false);
    }

    partial void OnSearchTextChanged(string value) => RebuildVisibleTypes();

    public void Reset(IEnumerable<string> typeNames)
    {
        foreach (var type in _types)
        {
            type.PropertyChanged -= OnTypePropertyChanged;
        }

        _types.Clear();
        foreach (var typeName in typeNames.Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            AddCore(typeName);
        }

        RebuildVisibleTypes();
        NotifySelectionChanged();
    }

    public void Add(string typeName)
    {
        if (_types.Any(t => t.TypeName == typeName))
        {
            return;
        }

        AddCore(typeName);
        RebuildVisibleTypes();
        NotifySelectionChanged();
    }

    public void Remove(string typeName)
    {
        var type = _types.FirstOrDefault(t => t.TypeName == typeName);
        if (type is null)
        {
            return;
        }

        type.PropertyChanged -= OnTypePropertyChanged;
        _types.Remove(type);
        RebuildVisibleTypes();
        NotifySelectionChanged();
    }

    [RelayCommand]
    private void SelectAllTypes() => SetSelection(VisibleTypes, selected: true);

    [RelayCommand]
    private void ClearTypes() => SetSelection(VisibleTypes, selected: false);

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    private void AddCore(string typeName)
    {
        var type = new SelectableType(typeName, isSelected: true);
        type.PropertyChanged += OnTypePropertyChanged;
        _types.Add(type);
    }

    private void SetSelection(IEnumerable<SelectableType> types, bool selected)
    {
        _suspendNotifications = true;
        try
        {
            foreach (var type in types.ToList())
            {
                type.IsSelected = selected;
            }
        }
        finally
        {
            _suspendNotifications = false;
        }

        NotifySelectionChanged();
    }

    private void OnTypePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_suspendNotifications || e.PropertyName != nameof(SelectableType.IsSelected))
        {
            return;
        }

        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        var selected = _types.Where(t => t.IsSelected).Select(t => t.TypeName).ToHashSet(StringComparer.Ordinal);
        var allSelected = _types.Count > 0 && selected.Count == _types.Count;

        _onSelectionChanged(selected, allSelected);
        UpdateSummary(selected.Count, allSelected);
    }

    private void UpdateSummary(int selectedCount, bool allSelected)
    {
        Summary = _types.Count switch
        {
            0 => "No types",
            _ when allSelected => $"All {_types.Count} types",
            _ => $"{selectedCount} of {_types.Count} types – only the ticked ones are listed"
        };
    }

    private void RebuildVisibleTypes()
    {
        var search = SearchText.Trim();

        VisibleTypes.Clear();
        foreach (var type in _types)
        {
            if (search.Length == 0 || type.TypeName.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                VisibleTypes.Add(type);
            }
        }
    }
}