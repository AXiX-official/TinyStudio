using Avalonia.Controls;
using TinyStudio.Models;
using TinyStudio.ViewModels;
using TinyStudio.Views;
using UnityAsset.NET;

namespace TinyStudio.Previewer;

public class TextPreviewer : IPreviewer
{
    private TextPreviewView? _textPreview;
    
    public bool CanHandle(AssetWrapper asset)
    {
        return asset.TypeName == "TextAsset";
    }

    public Control CreatePreview(AssetWrapper asset, AssetManager assetManager, PreviewRequest request)
    {
        _textPreview ??= new TextPreviewView();

        _textPreview.DataContext = new TextPreviewViewModel(asset);

        return _textPreview;
    }
    
    public void CleanContext()
    {
        if (_textPreview != null)
        {
            _textPreview.DataContext = null;
        }
    }
}