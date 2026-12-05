using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;
using UnityAsset.NET;
using UnityAsset.NET.Files;
using UnityAsset.NET.FileSystem;
using UnityAsset.NET.IO;
using UnityAsset.NET.Types.PreDefined;

namespace TinyStudio.Models;

public class AssetWrapper : INotifyPropertyChanged
{
    private readonly Asset m_Asset;
    private string? _pathIdStr;
    private string? _sizeStr;
    
    public IUnityAsset Value => m_Asset.Value;
    
    public string TypeName => m_Asset.TypeName;

    public string Name => m_Asset.Name;
    
    public string Container => m_Asset.Container;

    public long Size => m_Asset.Size;

    public long PathId => m_Asset.PathId;
    public string PathIdStr => _pathIdStr ??= PathId.ToString();
    public string SizeStr => _sizeStr ??= Size.ToString();

    public string ToDump => m_Asset.Value.ToPlainText();
    
    public UnityRevision UnityVersion => m_Asset.SourceFile.Metadata.UnityVersion;
    
    public Endianness Endianness => m_Asset.SourceFile.Header.Endianness;
    
    public SceneNode? SceneNode {get; set;}

    /// <summary>
    /// The commands this row's context menu runs.
    /// </summary>
    /// <remarks>
    /// A context menu is shown in a popup, so the only route back to the view model is a parent lookup through
    /// <c>DataContext</c> — a nullable path, which has to be bound late (and cast by hand) because nobody can prove it
    /// resolves. Carrying the commands on the row keeps the menu's bindings compiled, the same way
    /// <c>UnityCNKeyItem</c> carries its own commands. They are the view model's command instances, not copies.
    /// </remarks>
    public required ICommand AddToWorkspaceCommand { get; init; }

    /// <inheritdoc cref="AddToWorkspaceCommand"/>
    public required ICommand ShowOriginalFileCommand { get; init; }

    /// <inheritdoc cref="AddToWorkspaceCommand"/>
    public required ICommand RemoveFromWorkspaceCommand { get; init; }

    public AssetWrapper(Asset asset)
    {
        m_Asset = asset;
    }
    
    public event PropertyChangedEventHandler? PropertyChanged;

    public void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public bool GetVirtualFile([NotNullWhen(true)] out IVirtualFileInfo? file)
    {
        file = m_Asset.SourceFile?.SourceVirtualFileInfo;
        return file != null;
    }
}