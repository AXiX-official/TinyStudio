using System;
using System.Collections.Generic;
using System.IO;
using UnityAsset.NET.BundleFiles;
using UnityAsset.NET.FileSystem;

namespace TinyStudio.Games.PerpetualNovelty;

public sealed class PerpetualNoveltyTransform : VirtualFileTransform
{
    public override string Name => "PerpetualNovelty";

    protected override void Transform(IVirtualFileInfo fileInfo, List<IVirtualFileInfo> transformedFiles)
    {
        transformedFiles.Add(fileInfo.FileType == FileType.BundleFile
            ? DecodeBundle(fileInfo)
            : fileInfo);
    }

    private static IVirtualFileInfo DecodeBundle(IVirtualFileInfo source)
    {
        var reader = source.CreateReader();
        var header = Header.Parse(reader);
        if (header.Signature != "UnityFS")
            throw new InvalidDataException($"Not a UnityFS bundle: {source.Path}");

        BundleFile.AlignAfterHeader(reader, header);
        var offset = reader.Position;
        if ((header.Flags & ArchiveFlags.BlocksInfoAtTheEnd) != 0)
        {
            if (header.Size < header.CompressedBlocksInfoSize || header.Size > source.Length)
                throw new InvalidDataException($"Invalid bundle size in {source.Path}.");
            offset = header.Size - header.CompressedBlocksInfoSize;
        }

        if (offset < reader.Position || offset > source.Length ||
            header.CompressedBlocksInfoSize < 2 || header.CompressedBlocksInfoSize > source.Length - offset)
            throw new InvalidDataException($"Invalid blocks-info range in {source.Path}.");

        reader.Position = offset + 1;
        var key = reader.ReadByte();
        var decoded = new TransformedFileInfo(source,
            new XorByteTransform([key], offset, Math.Min(73L, header.CompressedBlocksInfoSize)));
        return new DeclaredFileInfo(decoded, source.Name, source.Path, FileType.BundleFile);
    }
}