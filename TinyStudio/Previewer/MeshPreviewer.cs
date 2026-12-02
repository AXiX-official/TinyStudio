using System;
using System.Linq;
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
                var processed = MeshHelper.GetProcessedMesh(assetManager, (IMesh)asset.Value, asset.Endianness);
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

    public static MeshData GetMeshData(MeshHelper.ProcessedMesh processedMesh)
    {
        var indices = processedMesh.m_SubMeshes.SelectMany(subMesh => subMesh.m_Indices).ToList();
        
        if (processedMesh.m_Vertices.Count == 0 || processedMesh.m_Normals.Count == 0 || indices.Count == 0)
            throw new Exception("Mesh is missing required data.");
        
        float[] vertices = processedMesh.m_Vertices.Chunk(3)
            .Zip(processedMesh.m_Normals.Chunk(3))
            .SelectMany(tuple => tuple.First.Concat(tuple.Second))
            .ToArray();

        // Unity is left handed, OpenGL is right handed: mirror X on the CPU so the vertices,
        // the normals and the bounds all live in the same (rendering) space.
        for (var i = 0; i < vertices.Length; i += 6)
        {
            vertices[i] = -vertices[i];
            vertices[i + 3] = -vertices[i + 3];
        }

        var positionStep = 6;
        var vbData = MemoryMarshal.AsBytes(vertices.AsSpan()).ToArray();
        var ibData = MemoryMarshal.AsBytes(indices.ToArray().AsSpan()).ToArray();
        
        var layout = new VertexLayout([
            new VertexElement(VertexSemantic.Position,  VertexFormat.Float3, 0),
            new VertexElement(VertexSemantic.Normal,    VertexFormat.Float3, 3 * sizeof(float))
        ]);
        
        return new MeshData(
            layout,
            new VertexBuffer(vbData, processedMesh.m_VertexCount),
            new IndexBuffer(ibData, indices.Count),
            [ new SubMesh(0, indices.Count, 0) ],
            BoundingBox.FromVertices(vertices, positionStep)
        );
    }
}