using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using UnityAsset.NET.FileSystem;

namespace TinyStudio.Games.GF2;

public sealed class Gf2Transform : VirtualFileTransform
{
    private static readonly byte[] OriginalHeader =
        [0x55, 0x6E, 0x69, 0x74, 0x79, 0x46, 0x53, 0x00, 0x00, 0x00, 0x00, 0x07, 0x35, 0x2E, 0x78, 0x2E];

    private const string ContainerExtension = ".bundle";

    private static readonly byte[] OtherSignature = "GFF"u8.ToArray();

    private const int EntryHeaderSize = 38;

    public override string Name => "GF2";

    protected override void Transform(IVirtualFileInfo fileInfo, List<IVirtualFileInfo> transformedFiles)
    {
        var parsed = new List<IVirtualFileInfo>();
        try
        {
            if (!fileInfo.Name.EndsWith(ContainerExtension, StringComparison.OrdinalIgnoreCase))
            {
                transformedFiles.Add(fileInfo);
            }
            else
            {
                var file = fileInfo.GetFile();
                if (StartsWith(file, OtherSignature))
                {
                    transformedFiles.Add(fileInfo);
                }
                else
                {
                    while (file.Position < file.Length)
                        parsed.Add(ParseEntry(fileInfo, file));

                    if (parsed.Count == 0)
                        transformedFiles.Add(fileInfo);
                    else
                        transformedFiles.AddRange(parsed);
                }
            }
        }
        catch (Exception ex)
        {
            OnError?.Invoke(fileInfo.Path, ex, $"Failed to load GF file {fileInfo.Path}: {ex.Message}");
            
            transformedFiles.AddRange(parsed);
            if (parsed.Count == 0)
                transformedFiles.Add(fileInfo);
        }
    }

    private static bool StartsWith(IVirtualFile file, byte[] signature)
    {
        if (file.Length < signature.Length)
            return false;

        var position = file.Position;
        var head = file.ReadBytes((uint)signature.Length);
        file.Position = position;
        return head.AsSpan().SequenceEqual(signature);
    }

    private static IVirtualFileInfo ParseEntry(IVirtualFileInfo physical, IVirtualFile file)
    {
        var entryOffset = file.Position;
        if (file.Length - entryOffset < EntryHeaderSize)
            throw new InvalidDataException(
                $"Truncated entry header at offset {entryOffset:X8} in {physical.Path}, {file.Length - entryOffset} bytes left.");

        var key = file.ReadBytes(0x10);
        var isEncrypted = !key.AsSpan().SequenceEqual(OriginalHeader);
        long fileSize;

        if (!isEncrypted)
        {
            file.Position = entryOffset + 30;
            fileSize = BinaryPrimitives.ReadInt64BigEndian(file.ReadBytes(8));
        }
        else
        {
            for (var i = 0; i < key.Length; i++)
                key[i] ^= OriginalHeader[i];

            file.Position = entryOffset + 30;
            var fileSizeData = file.ReadBytes(8);
            for (var i = 0; i < 8; i++)
                fileSizeData[i] ^= key[(i + 30) % 0x10];

            fileSize = BinaryPrimitives.ReadInt64BigEndian(fileSizeData);
        }

        if (fileSize < EntryHeaderSize || fileSize > file.Length - entryOffset)
        {
            throw new InvalidDataException(
                $"Invalid file size({fileSize:X8}) at offset {entryOffset:X8} in {physical.Path}, " +
                $"file length is {file.Length:X8}.");
        }

        var virtualFileName = $"{Path.GetFileName(physical.Name)}_{entryOffset:X8}";
        IVirtualFileInfo entry = new SliceFileInfo(physical, entryOffset, fileSize);
        if (isEncrypted)
            entry = new TransformedFileInfo(entry, new XorByteTransform(key, 0, Math.Min(fileSize, 0x8000)));

        // Path remains the containing location so external resource resolution still finds its siblings. The
        // descriptor instance identifies this logical file; Name distinguishes entries in the UI.
        var virtualFile = new DeclaredFileInfo(entry, virtualFileName, physical.Path, FileType.BundleFile);

        file.Position = entryOffset + fileSize;

        return virtualFile;
    }
}