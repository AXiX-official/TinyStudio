using Avalonia.Controls;
using TinyStudio.Previewer;
using TinyStudio.Previewer.Mesh;
using UnityAsset.NET.AssetHelper;

namespace TinyStudio.Views;

public partial class MeshPreview : UserControl
{
    private readonly GlMeshView _meshView;

    public MeshPreview()
    {
        InitializeComponent();
        _meshView = this.FindControl<GlMeshView>("MeshView")!;
    }

    public MeshHelper.ProcessedMesh? MeshData { get; private set; }
    
    public void SetMesh(MeshHelper.ProcessedMesh? processedMesh, MeshData? meshData)
    {
        MeshData = processedMesh;
        _meshView.MeshData = meshData;
        _meshView.ResetCamera();
    }
}