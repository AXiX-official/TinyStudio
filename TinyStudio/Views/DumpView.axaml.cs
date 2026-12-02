using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AvaloniaEdit;

namespace TinyStudio.Views;

public partial class DumpView : UserControl
{
    private readonly TextEditor? _editor;

    private bool _scrollToHomePending;

    public DumpView()
    {
        InitializeComponent();

        _editor = this.FindControl<TextEditor>("Editor");
        if (_editor is not null)
        {
            _editor.PropertyChanged += OnEditorPropertyChanged;
        }
    }

    private void OnEditorPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextEditor.DocumentProperty)
        {
            _scrollToHomePending = true;
            ScrollToHomeWhenReady();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // A document that arrived while the tab was closed could not be scrolled yet.
        if (_scrollToHomePending)
        {
            ScrollToHomeWhenReady();
        }
    }
    
    private void ScrollToHomeWhenReady()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_scrollToHomePending || _editor?.TextArea is null)
            {
                return;
            }

            _scrollToHomePending = false;
            _editor.CaretOffset = 0;
            _editor.ScrollToHome();
        }, DispatcherPriority.Loaded);
    }
}
