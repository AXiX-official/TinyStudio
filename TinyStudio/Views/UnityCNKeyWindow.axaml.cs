using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TinyStudio.ViewModels;

namespace TinyStudio.Views;

public partial class UnityCNKeyWindow : Window
{
    private UnityCNKeyWindowViewModel? _viewModel;

    public UnityCNKeyWindow()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        Closed += OnWindowClosed;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        SearchBox.Focus();
        ScrollSelectionIntoView();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as UnityCNKeyWindowViewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UnityCNKeyWindowViewModel.Items))
        {
            ScrollSelectionIntoView();
        }
    }

    private void ScrollSelectionIntoView()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_viewModel?.SelectedItem is { } selected)
            {
                KeysGrid.ScrollIntoView(selected, null);
            }
        }, DispatcherPriority.Background);
    }

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
    }

    private void KeysGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control source ||
            source.FindAncestorOfType<DataGridRow>(includeSelf: true) is null)
        {
            return;
        }

        if (DataContext is not UnityCNKeyWindowViewModel viewModel) return;

        if (viewModel.ApplySelectionCommand.CanExecute(null))
        {
            viewModel.ApplySelectionCommand.Execute(null);
        }
    }
}