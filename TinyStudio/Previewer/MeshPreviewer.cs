using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using TinyStudio.Models;
using TinyStudio.Previewer.Mesh;
using TinyStudio.Service;
using TinyStudio.Views;
using UnityAsset.NET;
using UnityAsset.NET.AssetHelper;
using UnityAsset.NET.Types.PreDefined.Interfaces;

namespace TinyStudio.Previewer;

public class MeshPreviewer : IPreviewer
{
    private MeshPreview? _meshPreview;
    
    public bool CanHandle(AssetWrapper asset)
    {
        return asset.TypeName == "Mesh";
    }

    public Control CreatePreview(AssetWrapper asset, AssetManager assetManager, PreviewRequest request)
    {
        _meshPreview ??= new MeshPreview();
        
        _meshPreview.SetMesh(null, null);
        _ = FillAsync(asset, assetManager, _meshPreview, request);

        return _meshPreview;
    }

    public void CleanContext()
    {
        _meshPreview?.SetMesh(null, null);
    }

    private static async Task FillAsync(AssetWrapper asset, AssetManager assetManager, MeshPreview preview, PreviewRequest request)
    {
        if (!request.IsCurrent)
        {
            return;
        }

        try
        {
            var (processedMesh, meshData) = await Task.Run(() =>
            {
                var processed = MeshHelper.GetProcessedMesh(assetManager, (IMesh)asset.Value, asset.Endianness, asset.UnityVersion);
                return (processed, GetMeshData(processed));
            });

            if (!request.IsCurrent)
            {
                return;
            }

            preview.SetMesh(processedMesh, meshData);
        }
        catch (Exception ex)
        {
            if (request.IsCurrent)
            {
                LogService.Error($"Failed to preview {asset.Name}: {ex.Message}", ex);
            }
        }
    }

    public static MeshData GetMeshData(MeshHelper.ProcessedMesh mesh)
    {
        var count = mesh.m_VertexCount;
        if (count <= 0) throw new InvalidDataException("Mesh has no vertices.");
        var positionSize = mesh.m_Vertices.Count / count;
        var normalSize = mesh.m_Normals.Count / count;
        if (positionSize is not (3 or 4) || mesh.m_Vertices.Count != count * positionSize)
            throw new InvalidDataException("Mesh positions must contain three or four components per vertex.");
        if (mesh.m_Normals.Count != 0 && (normalSize is not (3 or 4) || mesh.m_Normals.Count != count * normalSize))
            throw new InvalidDataException("Mesh normals must contain three or four components per vertex.");

        var indexCount = mesh.m_SubMeshes.Sum(s => s.m_Indices.Count);
        if (indexCount == 0) throw new InvalidDataException("Mesh has no triangles.");
        var indices = new uint[indexCount];
        var submeshes = new List<SubMesh>();
        var cursor = 0;
        foreach (var source in mesh.m_SubMeshes)
        {
            if (source.m_Indices.Count % 3 != 0) throw new InvalidDataException("Mesh triangle indices are incomplete.");
            submeshes.Add(new SubMesh(cursor, source.m_Indices.Count, submeshes.Count));
            for (var i = 0; i < source.m_Indices.Count; i += 3)
            {
                // Mirroring X changes handedness, so reverse each triangle too.
                indices[cursor++] = source.m_Indices[i];
                indices[cursor++] = source.m_Indices[i + 2];
                indices[cursor++] = source.m_Indices[i + 1];
            }
        }
        foreach (var index in indices)
            if (index >= count) throw new InvalidDataException("Mesh index is outside its vertex buffer.");

        var vertices = new float[checked(count * 6)];
        for (var i = 0; i < count; i++)
        {
            var p = i * positionSize;
            var target = i * 6;
            vertices[target] = -mesh.m_Vertices[p];
            vertices[target + 1] = mesh.m_Vertices[p + 1];
            vertices[target + 2] = mesh.m_Vertices[p + 2];
            if (normalSize != 0)
            {
                var n = i * normalSize;
                vertices[target + 3] = -mesh.m_Normals[n];
                vertices[target + 4] = mesh.m_Normals[n + 1];
                vertices[target + 5] = mesh.m_Normals[n + 2];
            }
        }
        if (normalSize == 0)
        {
            var normals = new Vector3[count];
            Vector3 Position(uint i) => new(vertices[i * 6], vertices[i * 6 + 1], vertices[i * 6 + 2]);
            for (var i = 0; i < indices.Length; i += 3)
            {
                var a = indices[i]; var b = indices[i + 1]; var c = indices[i + 2];
                var normal = Vector3.Cross(Position(b) - Position(a), Position(c) - Position(a));
                normals[a] += normal; normals[b] += normal; normals[c] += normal;
            }
            for (var i = 0; i < count; i++)
            {
                var normal = normals[i].LengthSquared() > 1e-20f ? Vector3.Normalize(normals[i]) : Vector3.UnitY;
                vertices[i * 6 + 3] = normal.X; vertices[i * 6 + 4] = normal.Y; vertices[i * 6 + 5] = normal.Z;
            }
        }
        if (vertices.Any(v => !float.IsFinite(v))) throw new InvalidDataException("Mesh contains non-finite positions or normals.");
        return new MeshData(
            new VertexLayout([new VertexElement(VertexSemantic.Position, VertexFormat.Float3, 0), 
            new VertexElement(VertexSemantic.Normal, VertexFormat.Float3, 3 * sizeof(float))]),
            new VertexBuffer(MemoryMarshal.AsBytes(vertices.AsSpan()).ToArray(), count),
            new IndexBuffer(MemoryMarshal.AsBytes(indices.AsSpan()).ToArray(), indices.Length),
            submeshes, BoundingBox.FromVertices(vertices, 6));
    }
}