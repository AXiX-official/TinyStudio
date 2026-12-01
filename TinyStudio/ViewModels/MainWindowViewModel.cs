using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyStudio.Games.GF2;
using TinyStudio.Games.PerpetualNovelty;
using TinyStudio.Models;
using TinyStudio.Service;
using TinyStudio.Previewer;
using TinyStudio.Views;
using UnityAsset.NET;
using UnityAsset.NET.BundleFiles;
using UnityAsset.NET.Diagnostics;
using UnityAsset.NET.Files.SerializedFiles;
using UnityAsset.NET.FileSystem;
using UnityAsset.NET.FileSystem.DirectFileSystem;
using UnityAsset.NET.FileSystem.ZipFileSystem;
using UnityAsset.NET.Types;
using UnityAsset.NET.Types.PreDefined.Interfaces;
using UnityAsset.NET.Types.PreDefined.Types;

namespace TinyStudio.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settingsService;
    public Settings Settings { get; }
    private IFileSystem _fileSystem;
    private AssetManager _assetManager;

    /// <summary>The selected game's decoding stage, when it has one; kept so its measurements can be logged.</summary>
    private IVirtualFileTransform? _gameTransform;

    private Window? _window;
    private TabItemViewModel? _previewTab;
    private TabItemViewModel? _dumpTab;
    private DumpViewModel? _dumpViewModel;
    private TabItemViewModel? _consoleTab;
    private ConsoleLogViewModel? _consoleLogViewModel;

    [ObservableProperty]
    private Control _previewControl;

    [ObservableProperty]
    private ObservableCollection<TabItemViewModel> _fileTabs = new();

    [ObservableProperty]
    private TabItemViewModel? _selectedFileTab;
    
    [ObservableProperty]
    private ObservableCollection<TabItemViewModel> _viewTabs = new();

    [ObservableProperty]
    private TabItemViewModel? _selectedViewTab;

    [ObservableProperty] 
    private ObservableCollection<IVirtualFileInfo> _loadedFiles = new();
    
    [ObservableProperty]
    private DataGridCollectionView _filteredAssets;
    
    public ObservableCollection<SelectableType> AssetTypes { get; private set; } = new();
    private readonly AssetFilter _assetFilter = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _useRegex;
    
    [ObservableProperty]
    private AssetWrapper? _selectedAsset;
    
    [ObservableProperty]
    private int _progressValue;

    [ObservableProperty]
    private string _statusText = "Ready";
    
    [ObservableProperty]
    private ObservableCollection<SceneNode> _sceneHierarchyNodes = new();

    private ObservableCollection<SceneNode> _selectedNodes = new();

    #region File

    public async Task LoadFilesFromPathsAsync(IEnumerable<string> paths)
    {
        Reset();
        
        try
        {
            var pathList = paths.ToList();
            if (pathList.Count == 0)
            {
                LogStatus("No files to load.");
                return;
            }

            var progress = new ThrottledProgress(
                new Progress<LoadProgress>(p =>
                {
                    StatusText = p.StatusText;
                    ProgressValue = (int)p.Percentage;
                }), 
                TimeSpan.FromMilliseconds(100));
            
            // FileSystem level load
            LogStatus($"Starting to load {pathList.Count} files.");
            var startTime = Stopwatch.StartNew();
            var virtualFiles = await _fileSystem.LoadAsync(pathList, progress);
            progress.Flush();
            LogStatus($"Loaded {pathList.Count} files in {startTime.Elapsed.TotalSeconds:F2} seconds.");

            LoadedFiles = new(virtualFiles);
            
            // AssetManager level load
            LogStatus($"Starting to load bundle file from {virtualFiles.Count} virtual files.");
            startTime.Restart();
            await _assetManager.LoadAsync(virtualFiles, true, progress);
            progress.Flush();
            LogStatus($"Loaded bundle files in {startTime.Elapsed.TotalSeconds:F2} seconds.");
            LogSkippedInputs();
            
            // Loading Assets
            LogStatus("Loading Assets...");
            startTime.Restart();
            ProgressValue = 50;
            var assets = new AssetWrapper[_assetManager.LoadedAssets.Count];
            var assetWrapperToAssetMap = new ConcurrentDictionary<long, AssetWrapper>();
            Parallel.ForEach(
                Enumerable.Range(0, _assetManager.LoadedAssets.Count),
                (i, _) =>
                {
                    var asset = _assetManager.LoadedAssets[i];
                    var wrapper = new AssetWrapper(asset);
                    assets[i] = wrapper;
                    assetWrapperToAssetMap.TryAdd(asset.PathId, wrapper);
                });
            LogStatus($"Loaded {assets.Length} Assets in {startTime.Elapsed.TotalSeconds:F2} seconds.");
            ProgressValue = 100;
            progress.Flush();
            startTime.Restart();
            
            // Building Scene Hierarchy
            LogStatus("Building Scene Hierarchy...");
            await BuildSceneHierarchy(assetWrapperToAssetMap, progress);
            LogStatus($"Built Scene Hierarchy in {startTime.Elapsed.TotalSeconds:F2} seconds.");
            progress.Flush();
            
            foreach (var selectableType in AssetTypes)
                selectableType.PropertyChanged -= OnSelectableTypePropertyChanged;
            AssetTypes.Clear();
            var all = new SelectableType("All", true);
            all.PropertyChanged += OnSelectableTypePropertyChanged;
            AssetTypes.Add(all);
            var distinctTypes = assets.Select(a => a.TypeName).Distinct().OrderBy(t => t);
            foreach (var typeName in distinctTypes)
            {
                var selectableType = new SelectableType(typeName, true);
                selectableType.PropertyChanged += OnSelectableTypePropertyChanged;
                AssetTypes.Add(selectableType);
            }
            
            FilteredAssets = new DataGridCollectionView(assets)
            {
                Filter = FilterAssets
            };
            
            var unityVersion = _assetManager.Version;
            LogService.Info($"Unity version: {unityVersion}");
            var platform = _assetManager.BuildTarget;
            LogService.Info($"Build target: {platform}");
            _window!.Title = $"{App.AppName} {platform} - {unityVersion}";
        }
        catch (Exception ex)
        {
            LogService.Error($"Error occurred: {ex.Message}\n{ex.StackTrace}");
            StatusText = $"Error: {ex.Message.Split('\n').FirstOrDefault()}";
            //throw;
        }
    }

    private async Task BuildSceneHierarchy(ConcurrentDictionary<long, AssetWrapper> map, IProgress<LoadProgress>? progress = null)
    {
        await Task.Run(() =>
        {
            var nodes = new ConcurrentBag<SceneNode>();
            var nodeMap = new ConcurrentDictionary<GameObject, SceneNode>();
            int progressCount = 0;
            var total = _assetManager.VirtualFileToFileMap.Count;

            Parallel.ForEach(_assetManager.VirtualFileToFileMap, (kvp, _) =>
            {
                var vf = kvp.Key;
                var file = kvp.Value;

                var rootNode = new SceneNode(vf.Name);
                
                if (file is SerializedFile sf)
                {
                    BuildSceneHierarchy(sf, map, nodeMap, rootNode);
                }
                else if (file is BundleFile bf)
                {
                    foreach (var subFile in bf.Files)
                    {
                        if (subFile.File is SerializedFile subSf)
                        {
                            var subNode = new SceneNode(subFile.Info.Path);
                            BuildSceneHierarchy(subSf, map, nodeMap, subNode);
                            if (subNode.SubNodes.Count > 0)
                                rootNode.SubNodes.Add(subNode);
                        }
                    }
                }
                if (rootNode.SubNodes.Count > 0)
                    nodes.Add(rootNode);
                int currentProgress = Interlocked.Increment(ref progressCount);
                progress?.Report(new LoadProgress($"Build Scene Hierarchy: Processing {vf.Name}", total, currentProgress));
            });

            SceneHierarchyNodes = new(nodes);
            SubscribeToSceneNodeEvents(SceneHierarchyNodes);
        });
    }

    private void BuildSceneHierarchy(SerializedFile sf, ConcurrentDictionary<long, AssetWrapper> map, ConcurrentDictionary<GameObject, SceneNode> nodeMap, SceneNode parent)
    {
        foreach (var asset in sf.Assets)
        {
            if (asset.TypeName == "GameObject")
            {
                var gameObject = (GameObject)asset.Value;
                var node = nodeMap.GetOrAdd(gameObject, go => new GameObjectNode(go));
                
                var parentNode = parent;

                foreach (var componentPair in gameObject.m_Component)
                {
                    if (componentPair.component.TryGet(_assetManager, out var component))
                    {
                        map[componentPair.component.m_PathID].SceneNode = node;
                        switch (component)
                        {
                            case ITransform t:
                            {
                                gameObject.m_Transform = t;
                                if (t.m_Father.TryGet(_assetManager, out var m_Father))
                                {
                                    if (m_Father.m_GameObject.TryGet(_assetManager, out var parentGameObject))
                                    {
                                        parentNode = nodeMap.GetOrAdd(parentGameObject, 
                                            go => new GameObjectNode(go));
                                    }
                                }
                                break;
                            }
                            case IMeshRenderer mr:
                            {
                                gameObject.m_MeshRenderer = mr;
                                break;
                            }
                            case IMeshFilter mf:
                            {
                                gameObject.m_MeshFilter = mf;
                                if (mf.m_Mesh.TryGet(_assetManager, out _))
                                {
                                    map[mf.m_Mesh.m_PathID].SceneNode = node;
                                }
                                break;
                            }
                            case ISkinnedMeshRenderer smr:
                            {
                                gameObject.m_SkinnedMeshRenderer = smr;
                                if (smr.m_Mesh.TryGet(_assetManager, out _))
                                {
                                    map[smr.m_Mesh.m_PathID].SceneNode = node;
                                }
                                break;
                            }
                            case IAnimator animator:
                            {
                                gameObject.m_Animator = animator;
                                break;
                            }
                            case IAnimation animation:
                            {
                                gameObject.m_Animation = animation;
                                break;
                            }
                        }
                    }
                }
                
                parentNode.SubNodes.Add(node);
            }
        }
    }
    
    #endregion

    #region AssetListView

    private bool _isUpdatingAssetTypes;

    private void OnSelectableTypePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SelectableType.IsSelected) || _isUpdatingAssetTypes)
            return;

        try
        {
            _isUpdatingAssetTypes = true;
            if (sender is SelectableType { TypeName: "All" } allType)
            {
                var selectAll = allType.IsSelected;
                foreach (var type in AssetTypes)
                    type.IsSelected = selectAll;
                _assetFilter.UpdateTypeFilter(AssetTypes.Where(t => t.IsSelected && t.TypeName != "All").Select(t => t.TypeName).ToHashSet(), selectAll);
                if (selectAll)
                    FilteredAssets.Refresh();
            }
            else
            {
                var all = AssetTypes.FirstOrDefault(t => t.TypeName == "All");
                if (all is null) return;
                if (AssetTypes.Skip(1).Any(t => !t.IsSelected))
                {
                    all.IsSelected = false;
                }
                else if (AssetTypes.Skip(1).All(t => t.IsSelected))
                {
                    all.IsSelected = true;
                }
                _assetFilter.UpdateTypeFilter(AssetTypes.Where(t => t.IsSelected && t.TypeName != "All").Select(t => t.TypeName).ToHashSet(), all.IsSelected);
                FilteredAssets.Refresh();
            }
        }
        finally
        {
            _isUpdatingAssetTypes = false;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        _assetFilter.UpdateSearchFilter(value, UseRegex);
        FilteredAssets.Refresh();
    }

    partial void OnUseRegexChanged(bool value)
    {
        _assetFilter.UpdateSearchFilter(SearchText, value);
        FilteredAssets.Refresh();
    }

    private bool FilterAssets(object item)
    {
        return item is AssetWrapper asset && _assetFilter.Matches(asset);
    }
    
    partial void OnSelectedAssetChanged(AssetWrapper? value)
    {
        if (SelectedFileTab?.Content is not Workspace)
        {
            /*if (_prevSelectedAsset?.Size >= 0x1000000)
            {
                _prevSelectedAsset?.Release();
            }
            _prevSelectedAsset = value;*/
            if (Settings.EnableDump)
            {
                _dumpViewModel?.UpdateDumpContent(SelectedAsset);
            }
            SelectedAsset?.OnPropertyChanged(nameof(AssetWrapper.Name));
            UpdatePreviewControl(value);
        }
    }

    #endregion

    private static UnitySessionOptions UnitySessionOptions = new UnitySessionOptions()
    {
        // A game folder or an apk routinely holds a file nothing can read — a stub, a truncated entry — and the rest of
        // the load is still worth having. Skipping is reported per file below, so it is not a silent loss.
        CorruptFile = ErrorPolicy.SkipAndReport,
        Codegen = new TypeRegistryOptions()
        {
            WriteGeneratedSource = true,
            CacheDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TypeRegistryCache")
        },
        MissingType = ErrorPolicy.SkipAndReport
    };

    public MainWindowViewModel()
    {
        FilteredAssets = new DataGridCollectionView(Array.Empty<AssetWrapper>())
        {
            Filter = FilterAssets
        };
        
        FilteredAssetsWorkspace = new DataGridCollectionView(Array.Empty<AssetWrapper>())
        {
            Filter = FilterAssetsWorkspace
        };
        
        _settingsService = new SettingsService();
        Settings = _settingsService.LoadSettings();
        Settings.PropertyChanged += OnSettingsPropertyChanged;

        _fileSystem = CreateFileSystem(Settings.GameType);
        _assetManager = new AssetManager(_fileSystem, options: UnitySessionOptions);
        _previewControl = PreviewerFactory.GetPreview(null, _assetManager);
        
        _assetsWorkspace = new();
        
        InitializeTabs();
        if (_consoleLogViewModel != null)
        {
            _consoleLogViewModel.MinimumLevel = Settings.ConsoleLogLevel;
        }
        InitSelectLogLevel();
    }

    /// <summary>
    /// Builds the load: the given paths are read, the archives among them are opened, and the selected game decodes what
    /// it recognises. A game is a stage and not a file system of its own, which is what lets a <c>.bundle</c> inside an
    /// apk be decoded exactly like one in a folder, and what keeps an archive from needing an entry point of its own.
    /// </summary>
    private IFileSystem CreateFileSystem(Game game)
    {
        void ReportError(string path, Exception exception, string errorMessage) => LogService.Error(errorMessage);

        _gameTransform = game switch
        {
            Game.GF2 => new Gf2Transform(),
            Game.PerpetualNovelty => new PerpetualNoveltyTransform(),
            _ => null
        };

        IReadOnlyList<IVirtualFileTransform> transforms =
            _gameTransform is null ? [] : [_gameTransform];

        return new ZipFileSystem(new DirectFileSystem(), ReportError, transforms);
    }

    /// <summary>
    /// Reports what the session had to skip. A load that quietly drops an unreadable file and reports a total looks
    /// like a game that has less content than it does.
    /// </summary>
    private void LogSkippedInputs()
    {
        var diagnostics = _assetManager.Diagnostics;
        if (diagnostics.Count == 0)
            return;

        LogService.Warning($"{diagnostics.Count} input(s) could not be read and were skipped:");
        const int limit = 20;
        foreach (var diagnostic in diagnostics.Take(limit))
            LogService.Warning($"  {diagnostic}");

        if (diagnostics.Count > limit)
            LogService.Warning($"  ... and {diagnostics.Count - limit} more.");
    }

    private void UpdatePreviewControl(AssetWrapper? toPreviewAsset = null)
    {
        if (!Settings.EnablePreview)
        {
            PreviewControl = PreviewerFactory.GetPreview(null, _assetManager);
            return;
        }
        PreviewControl = PreviewerFactory.GetPreview(toPreviewAsset, _assetManager);
    }
    
    private void InitializeTabs()
    {
        FileTabs.Add(new TabItemViewModel
        {
            Header = "Virtual Files",
            Content = new VirtualFilesView { DataContext = this },
        });

        FileTabs.Add(new TabItemViewModel
        {
            Header = "Scene Hierarchy",
            Content = new SceneHierarchyView { DataContext = this }
        });
        
        FileTabs.Add(new TabItemViewModel
        {
            Header = "Asset List",
            Content = new AssetListView { DataContext = this }
        });
        
        FileTabs.Add(new TabItemViewModel
        {
            Header = "Workspace",
            Content = new Workspace { DataContext = this }
        });
        
        _previewTab = new TabItemViewModel
        {
            Header = "Preview",
            Content = new PreviewView { DataContext = this }
        };
        
        _dumpViewModel = new DumpViewModel();

        _dumpTab = new TabItemViewModel
        {
            Header = "Dump",
            Content = new DumpView { DataContext = _dumpViewModel }
        };

        _consoleLogViewModel = new ConsoleLogViewModel();
        _consoleTab = new TabItemViewModel
        {
            Header = "Console",
            Content = new ConsoleLogView { DataContext = _consoleLogViewModel }
        };

        if (Settings.EnablePreview)
        {
            ViewTabs.Add(_previewTab);
        }
        if (Settings.EnableDump)
        {
            ViewTabs.Add(_dumpTab);
        }
        if (Settings.EnableConsole)
        {
            ViewTabs.Add(_consoleTab);
        }

        SelectedFileTab = FileTabs.FirstOrDefault();
        SelectedViewTab = ViewTabs.FirstOrDefault();
    }
    
    [RelayCommand]
    private void About()
    {
        
    }

    [RelayCommand]
    private void ShowOriginalFile(AssetWrapper asset)
    {
        if (!asset.GetVirtualFile(out var file))
        {
            LogService.Error("No source file linked to selected asset.");
            return;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return;

        // An asset inside an archive is named "archive:entry", which no shell verb can open, so the archive is selected
        // instead. A Windows path carries a colon of its own, so the candidates are probed from the last one backwards.
        var source = FindOnDisk(file!.Path);
        if (source is null)
        {
            LogService.Error($"The source of {file.Path} is no longer on disk.");
            return;
        }

        if (!string.Equals(source, file.Path, StringComparison.Ordinal))
            LogStatus($"{file.Path} lives inside {Path.GetFileName(source)}.");

        Process.Start("explorer.exe", $"/select,\"{source}\"");
    }

    /// <summary>
    /// The path itself, or the archive it was read out of. Null when neither exists any more.
    /// </summary>
    private static string? FindOnDisk(string path)
    {
        for (var index = path.LastIndexOf(':'); index > 1; index = path.LastIndexOf(':', index - 1))
        {
            var candidate = path[..index];
            if (File.Exists(candidate))
                return candidate;
        }

        return File.Exists(path) ? path : null;
    }

    [RelayCommand]
    private void AddToWorkspace(AssetWrapper asset)
    {
        _assetsWorkspace.Add(asset);
        FilteredAssetsWorkspace = new(_assetsWorkspace)
        {
            Filter = FilterAssetsWorkspace
        };
        var type = asset.TypeName;
        if (AssetTypesWorkspace.All(s => s.TypeName != type))
        {
            SelectableType selectableType = new(type, true);
            selectableType.PropertyChanged += OnSelectableTypeWorkspacePropertyChanged;
            AssetTypesWorkspace.Add(selectableType);
        }
    }

    partial void OnSelectedFileTabChanged(TabItemViewModel? value)
    {
        if (value?.Content is Workspace)
        {
            OnSelectedAssetWorkspaceChanged(SelectedAssetWorkspace);
        }
        else if (value?.Content is AssetListView)
        {
            OnSelectedAssetChanged(SelectedAsset);
        }
    }

    private void SubscribeToSceneNodeEvents(IEnumerable<SceneNode> nodes)
    {
        foreach (var node in nodes)
        {
            node.PropertyChanged += SceneNode_PropertyChanged;
            if (node.IsChecked == true)
            {
                _selectedNodes.Add(node);
            }
            SubscribeToSceneNodeEvents(node.SubNodes);
        }
    }

    private void SceneNode_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SceneNode.IsChecked) && sender is SceneNode node)
        {
            if (node.IsChecked == true)
            {
                if (!_selectedNodes.Contains(node))
                {
                    _selectedNodes.Add(node);
                }
            }
            else
            {
                _selectedNodes.Remove(node);
            }
        }
    }
}