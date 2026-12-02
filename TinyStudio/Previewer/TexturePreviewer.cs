using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using TinyStudio.Models;
using TinyStudio.Views;
using UnityAsset.NET;
using UnityAsset.NET.AssetHelper;
using UnityAsset.NET.Enums;
using UnityAsset.NET.Types.PreDefined.Interfaces;

namespace TinyStudio.Previewer;

public class TexturePreviewer : IPreviewer
{
    private ZoomableImageView? _zoomableImageView;

    public bool CanHandle(AssetWrapper asset)
    {
        return asset.TypeName is "Texture2D" or "Sprite";
    }

    public Control CreatePreview(AssetWrapper asset, AssetManager assetManager, PreviewRequest request)
    {
        _zoomableImageView ??= new ZoomableImageView();

        _ = FillAsync(asset, assetManager, _zoomableImageView, request);

        return _zoomableImageView;
    }
    
    public void CleanContext()
    {
        _zoomableImageView?.CleanContext();
    }

    private readonly record struct Decoded(byte[]? Pixels, int Width, int Height, SKBitmap? Sprite, string Info);

    private static async Task FillAsync(AssetWrapper asset, AssetManager assetManager, ZoomableImageView view, PreviewRequest request)
    {
        if (!request.IsCurrent)
        {
            return;
        }

        view.SetInfo($"Decoding {asset.TypeName} ...");

        try
        {
            var decoded = await Task.Run(() => Decode(asset, assetManager));

            if (!request.IsCurrent)
            {
                decoded.Sprite?.Dispose();
                return;
            }

            if (decoded.Sprite is { } sprite)
            {
                using (sprite)
                {
                    await LoadImageAsync(sprite, view);
                }
            }
            else
            {
                await LoadImageAsync(decoded.Pixels ?? [], decoded.Width, decoded.Height, view);
            }

            view.SetInfo(decoded.Info);
        }
        catch (Exception ex)
        {
            if (request.IsCurrent)
            {
                view.SetInfo($"Failed to decode {asset.TypeName}: {ex.Message}");
            }
        }
    }

    private static Decoded Decode(AssetWrapper asset, AssetManager assetManager)
    {
        _ = asset.GetVirtualFile(out var src);

        if (asset.Value is ITexture2D texture2D)
        {
            var data = assetManager.DecodeTexture2D(texture2D, src);
            FlipVertical(data, texture2D.m_Width, texture2D.m_Height, 4);
            var info = $"Width: {texture2D.m_Width}\nHeight: {texture2D.m_Height}\nFormat: {((TextureFormat)texture2D.m_TextureFormat).ToString()}";
            return new Decoded(data, texture2D.m_Width, texture2D.m_Height, null, info);
        }

        if (asset.Value is ISprite sprite)
        {
            var image = assetManager.DecodeSpriteToImage(sprite, src);
            var info = $"Width: {image.Width}\nHeight: {image.Height}";
            return new Decoded(null, image.Width, image.Height, image, info);
        }

        throw new InvalidOperationException($"Not a texture or a sprite: {asset.TypeName}.");
    }

    private static Task LoadImageAsync(SKBitmap image, ZoomableImageView zoomableImageView)
    {
        var writeableBitmap = new WriteableBitmap(
            new PixelSize(image.Width, image.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);

        // Straight from the decoded pixels into the framebuffer: encoding a PNG only to decode it again was the whole
        // cost of this path, and the buffer the decoder already produced is the thing the control draws.
        using (var framebuffer = writeableBitmap.Lock())
        {
            var pixels = image.GetPixelSpan();
            var rowBytes = Math.Min(image.RowBytes, framebuffer.RowBytes);
            for (var y = 0; y < image.Height; y++)
            {
                Marshal.Copy(pixels.Slice(y * image.RowBytes, rowBytes).ToArray(), 0,
                    IntPtr.Add(framebuffer.Address, y * framebuffer.RowBytes), rowBytes);
            }
        }

        zoomableImageView.SetImage(writeableBitmap);
        return Task.CompletedTask;
    }
    
    private static Task LoadImageAsync(byte[] data, int width, int height, ZoomableImageView zoomableImageView)
    {
        if (data.Length == 0)
        {
            return Task.CompletedTask;
        }
        
        var writeableBitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            // Unity stores straight alpha; declaring it premultiplied darkened the edges of every translucent pixel.
            AlphaFormat.Unpremul);

        using (var framebuffer = writeableBitmap.Lock())
        {
            Marshal.Copy(data, 0, framebuffer.Address, data.Length);
        }
        
        zoomableImageView.SetImage(writeableBitmap);
        return Task.CompletedTask;
    }
    
    private static void FlipVertical(byte[] data, int width, int height, int bpp)
    {
        if (data.Length == 0)
        {
            return;
        }

        var rowStride = width * bpp;
        var rowBuffer = new byte[rowStride];
        for (var y = 0; y < height / 2; y++)
        {
            var topRowOffset = y * rowStride;
            var bottomRowOffset = (height - y - 1) * rowStride;
            
            data.AsSpan(topRowOffset, rowStride).CopyTo(rowBuffer.AsSpan(0, rowStride));
            data.AsSpan(bottomRowOffset, rowStride).CopyTo(data.AsSpan(topRowOffset, rowStride));
            rowBuffer.AsSpan(0, rowStride).CopyTo(data.AsSpan(bottomRowOffset, rowStride));
        }
    }
}