using System;
using UnityAsset.NET.FileSystem;

namespace TinyStudio.Games.Normal;

public static class NormalTransforms
{
    // Match the lookahead used when splitting bundles, so a header hidden in a small prefix is found and
    // the bundle bytes exposed to the splitter without reading the whole file.
    private const int ProbeSize = 256;

    /// <summary>
    /// Returns the length of the bytes before a UnityFS signature for files of unknown format, or zero when
    /// the file has no such prefix. A file already classified as a bundle needs no stripping.
    /// </summary>
    public static long GetBundlePrefixLength(IVirtualFileInfo file)
    {
        if (file.FileType is not (FileType.ResourceFile or FileType.Unknown))
            return 0;

        var length = (int)Math.Min(file.Length, ProbeSize);
        if (length < "UnityFS\0"u8.Length)
            return 0;

        Span<byte> head = stackalloc byte[ProbeSize];
        var prefix = head[..length];
        file.GetFile().ReadExactly(prefix);

        for (var offset = 1; offset + "UnityFS\0"u8.Length <= length; offset++)
        {
            if (prefix[offset..].StartsWith("UnityFS\0"u8))
                return offset;
        }

        return 0;
    }
}
