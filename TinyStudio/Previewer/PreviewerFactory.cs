using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using TinyStudio.Models;
using UnityAsset.NET;

namespace TinyStudio.Previewer;

public static class PreviewerFactory
{
    private static readonly List<IPreviewer> Previewers = 
    [
        new TexturePreviewer(),
        new TextPreviewer(),
        new MeshPreviewer(),
        // Add other previewers here
        new DefaultPreviewer()
    ];

    private static long _currentVersion;

    internal static long CurrentVersion => Interlocked.Read(ref _currentVersion);

    public static Control GetPreview(AssetWrapper? asset, AssetManager assetManager)
    {
        var request = new PreviewRequest(Interlocked.Increment(ref _currentVersion));

        if (asset == null)
        {
            foreach (var previewer in Previewers)
            {
                previewer.CleanContext();
            }
            return new TextBlock { Text = "Select an asset to see the preview." };
        }

        var selected = Previewers.First(p => p.CanHandle(asset));
        foreach (var other in Previewers)
        {
            if (other != selected)
            {
                other.CleanContext();
            }
        }
        return selected.CreatePreview(asset, assetManager, request);
    }
}