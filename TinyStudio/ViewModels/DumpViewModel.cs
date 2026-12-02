using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;
using TinyStudio.Models;

namespace TinyStudio.ViewModels;

public partial class DumpViewModel : ObservableObject, IDisposable
{
    private const string EmptyText = "Select an asset to view its content";

    private CancellationTokenSource? _pending;
    private AssetWrapper? _requestedAsset;
    private long _version;

    [ObservableProperty]
    private TextDocument _dumpDocument = new();

    public DumpViewModel()
    {
        DumpDocument.UndoStack.SizeLimit = 0;
    }
    
    public void UpdateDumpContent(AssetWrapper? asset)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => UpdateDumpContent(asset));
            return;
        }

        if (ReferenceEquals(asset, _requestedAsset) && _pending is not null)
        {
            return;
        }

        var version = Interlocked.Increment(ref _version);
        _pending?.Cancel();
        _pending = null;
        _requestedAsset = asset;

        if (asset is null)
        {
            SetText(EmptyText);
            return;
        }

        SetText($"Dumping {asset.TypeName} ...");

        var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        _ = DumpAsync(asset, version, cancellation);
    }

    public void Dispose()
    {
        Interlocked.Increment(ref _version);
        _pending?.Cancel();
        _pending = null;
    }

    private async Task DumpAsync(AssetWrapper asset, long version, CancellationTokenSource cancellation)
    {
        try
        {
            var text = await Task.Run(() => asset.ToDump, cancellation.Token);

            if (version == Volatile.Read(ref _version))
            {
                SetText(text);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer selection owns the tab now.
        }
        catch (Exception ex)
        {
            if (version == Volatile.Read(ref _version))
            {
                SetText($"Error dumping asset: {ex.Message}");
            }
        }
        finally
        {
            if (ReferenceEquals(_pending, cancellation))
            {
                _pending = null;
            }

            cancellation.Dispose();
        }
    }

    private void SetText(string text)
    {
        var document = new TextDocument(text);

        document.UndoStack.SizeLimit = 0;
        DumpDocument = document;
    }
}