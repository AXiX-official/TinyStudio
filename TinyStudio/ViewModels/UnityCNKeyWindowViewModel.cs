using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Models;
using TinyStudio.Service;
using TinyStudio.Views;

namespace TinyStudio.ViewModels;

public sealed class UnityCNKeyItem
{
    public UnityCNKeyItem(
        UnityCNKey model,
        bool isCurrent,
        Func<UnityCNKeyItem, Task> copy,
        Func<UnityCNKeyItem, Task> delete)
    {
        Model = model;
        IsCurrent = isCurrent;
        CopyCommand = new AsyncRelayCommand(() => copy(this));
        DeleteCommand = new AsyncRelayCommand(() => delete(this));
    }

    public UnityCNKey Model { get; }

    public string Name => Model.Name;

    public string Key => Model.Key;

    public bool IsCurrent { get; }

    public string ToolTip => $"{Name}\n{Key}";

    public IAsyncRelayCommand CopyCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }
}

public partial class UnityCNKeyWindowViewModel : ObservableObject
{
    private readonly string _jsonPath = "Keys.json";
    private UnityCNKey? _currentKey;
    private TaskCompletionSource<UnityCNKey?>? _completionSource;
    private Window? _window;
    private int _statusVersion;

    [ObservableProperty]
    private ObservableCollection<UnityCNKey> _keys = new();

    [ObservableProperty]
    private ObservableCollection<UnityCNKeyItem> _items = new();

    [ObservableProperty]
    private UnityCNKeyItem? _selectedItem;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _hasSearchText;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectionCommand))]
    private bool _hasSelection;

    [ObservableProperty]
    private bool _isEmpty;
    
    [ObservableProperty]
    private string _emptyText = string.Empty;

    [ObservableProperty]
    private string _countText = string.Empty;

    [ObservableProperty]
    private string _currentKeyText = string.Empty;

    [ObservableProperty]
    private string _selectionName = string.Empty;

    [ObservableProperty]
    private string _selectionKey = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCustomKeyCommand))]
    private string _customName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCustomKeyCommand))]
    private string _customKey = string.Empty;

    public bool HasStatusMessage => StatusMessage.Length > 0;

    public UnityCNKey? Result { get; private set; }

    private Settings _settings;

    public UnityCNKeyWindowViewModel(Settings settings)
    {
        _settings = settings;
        _currentKey = settings.UnityCNKey;
        CurrentKeyText = _currentKey is null 
            ? "Current：not set" 
            : $"Current：{_currentKey.Name}";

        LoadKeysFromJson();
        RefreshItems();
    }

    private void LoadKeysFromJson()
    {
        try
        {
            if (!File.Exists(_jsonPath)) return;

            var keys = JsonSerializer.Deserialize(
                File.ReadAllText(_jsonPath), AppJsonContext.Default.ListUnityCNKey);
            if (keys is null) return;

            foreach (var key in keys)
            {
                Keys.Add(key);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load Keys.json：{ex.Message}";
        }
    }

    private async Task SaveKeysToJson()
    {
        await using var fileStream = new FileStream(_jsonPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await JsonSerializer.SerializeAsync(fileStream, Keys, AppJsonContext.Default.ObservableCollectionUnityCNKey);
    }

    private void RefreshItems()
    {
        var query = SearchText.Trim();
        HasSearchText = SearchText.Length > 0;

        IEnumerable<UnityCNKey> matches = Keys;
        if (query.Length > 0)
        {
            matches = Keys.Where(key =>
                key.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                key.Key.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var selectedModel = SelectedItem?.Model;
        var rows = new ObservableCollection<UnityCNKeyItem>(
            matches.Select(key => new UnityCNKeyItem(key, IsCurrent(key), CopyKeyAsync, DeleteKeyAsync)));

        Items = rows;
        CountText = query.Length > 0 ? $"Find {rows.Count} / {Keys.Count}" : $"Total {Keys.Count} Keys";
        IsEmpty = rows.Count == 0;
        EmptyText = Keys.Count == 0
            ? "None exist key，add one below"
            : "no match key";

        SelectedItem = rows.FirstOrDefault(row => ReferenceEquals(row.Model, selectedModel))
                       ?? rows.FirstOrDefault(row => row.IsCurrent)
                       ?? rows.FirstOrDefault();
    }

    private bool IsCurrent(UnityCNKey key) =>
        _currentKey is not null &&
        string.Equals(key.Key, _currentKey.Key, StringComparison.OrdinalIgnoreCase);

    partial void OnSearchTextChanged(string value) => RefreshItems();

    partial void OnSelectedItemChanged(UnityCNKeyItem? value)
    {
        HasSelection = value is not null;
        SelectionName = value?.Name ?? "No Key Selected";
        SelectionKey = value?.Key ?? string.Empty;
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ApplySelection()
    {
        if (SelectedItem is null) return;
        Apply(SelectedItem.Model);
    }

    [RelayCommand(CanExecute = nameof(CanAddCustomKey))]
    private async Task AddCustomKey()
    {
        var name = CustomName.Trim();
        var key = CustomKey.Trim();
        if (name.Length == 0 || key.Length == 0) return;

        var newKey = Keys.FirstOrDefault(item =>
            string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.Name, name, StringComparison.Ordinal));

        if (newKey is null)
        {
            newKey = new UnityCNKey { Name = name, Key = key };
            Keys.Add(newKey);
            await SaveKeysToJson();
        }

        Apply(newKey);
    }

    private bool CanAddCustomKey() =>
        !string.IsNullOrWhiteSpace(CustomName) && !string.IsNullOrWhiteSpace(CustomKey);

    private async Task CopyKeyAsync(UnityCNKeyItem item)
    {
        if (_window?.Clipboard is null) return;

        try
        {
            await _window.Clipboard.SetTextAsync(item.Key);
            await ShowStatusAsync($"Copied “{item.Name}”'s key");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to copy：{ex.Message}";
        }
    }

    [RelayCommand]
    private Task CopyKey() => SelectedItem is { } item ? CopyKeyAsync(item) : Task.CompletedTask;

    private async Task DeleteKeyAsync(UnityCNKeyItem item)
    {
        var wasCurrent = item.IsCurrent;

        Keys.Remove(item.Model);

        try
        {
            await SaveKeysToJson();
        }
        catch (Exception ex)
        {
            Keys.Add(item.Model);
            StatusMessage = $"Failed to delete：{ex.Message}";
            return;
        }

        if (wasCurrent)
        {
            _currentKey = null;
            CurrentKeyText = "Current：not set";
            _settings.UnityCNKey = null;
            UnityAsset.NET.Setting.DefaultUnityCNKey = null;
        }

        RefreshItems();

        await ShowStatusAsync(wasCurrent
            ? $"Deleted “{item.Name}”，no key selected currently"
            : $"Deleted “{item.Name}”");
    }
    

    private async Task ShowStatusAsync(string message)
    {
        var version = ++_statusVersion;
        StatusMessage = message;

        await Task.Delay(2000);
        if (version == _statusVersion)
        {
            StatusMessage = string.Empty;
        }
    }

    private void Apply(UnityCNKey key)
    {
        Result = key;
        _settings.UnityCNKey = key;
        _completionSource?.TrySetResult(key);
        CloseWindow();
    }

    [RelayCommand]
    private void Cancel()
    {
        Result = null;
        _completionSource?.TrySetResult(null);
        CloseWindow();
    }

    private void CloseWindow()
    {
        _window?.Close();
    }

    public Task<UnityCNKey?> ShowDialogAsync(Window owner)
    {
        _completionSource = new TaskCompletionSource<UnityCNKey?>();
        var window = new UnityCNKeyWindow { DataContext = this };
        _window = window;
        window.Closed += (s, e) => _completionSource.TrySetResult(Result);
        window.ShowDialog(owner);
        return _completionSource.Task;
    }
}