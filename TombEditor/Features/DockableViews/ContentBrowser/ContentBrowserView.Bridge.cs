#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Windows.Threading;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.LevelResources;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Imaging;

namespace TombEditor.Features.DockableViews.ContentBrowser;

/// <summary>
/// Editor bridge for <see cref="ContentBrowserView"/>. The WPF shell calls
/// <see cref="AttachToEditor"/> to wire up editor events, thumbnail rendering, drag-and-drop,
/// and ViewModel callbacks. <see cref="Cleanup"/> tears the bridge back down.
/// </summary>
public partial class ContentBrowserView
{
    private const int ThumbnailBatchSize = 10;

    private static readonly Logger _bridgeLogger = LogManager.GetCurrentClassLogger();

    private Editor? _bridgeEditor;
    private ContentBrowserViewModel? _bridgeViewModel;
    private OffscreenItemRenderer? _bridgeRenderer;
    private DispatcherTimer? _bridgeThumbnailTimer;
    private List<AssetItemViewModel>? _bridgeThumbnailQueue;
    private int _bridgeThumbnailQueueIndex;
    private bool _bridgeSuppressEditorSync;
    private Vector4 _bridgeThumbnailBackground;
    private Action<object>? _bridgeStartDrag;

    public void AttachToEditor(Editor editor, Action<object> startDrag)
    {
        if (_bridgeEditor is not null)
            return;

        _bridgeEditor = editor;
        _bridgeThumbnailBackground = ViewColorScheme.Get(editor.Settings, ThemeSettings.Background3D);
        _bridgeStartDrag = startDrag;
        _bridgeViewModel = new ContentBrowserViewModel();
        DataContext = _bridgeViewModel;

        _bridgeViewModel.SelectedItemsChanged += BridgeOnSelectedItemsChanged;
        _bridgeViewModel.ShownItems.Filtered += SelectChosenItemsAgain;
        _bridgeViewModel.DragDropRequested += BridgeOnDragDropRequested;
        _bridgeViewModel.ThumbnailRenderRequested += BridgeOnThumbnailRenderRequested;
        _bridgeViewModel.LocateItemRequested += BridgeOnLocateItemRequested;
        _bridgeViewModel.AddItemRequested += BridgeOnAddItemRequested;
        _bridgeViewModel.AddWadRequested += BridgeOnAddWadRequested;
        _bridgeViewModel.FavoriteToggled += BridgeOnFavoriteToggled;
        _bridgeViewModel.FilesDropped += BridgeOnFilesDropped;
        _bridgeViewModel.PropertyChanged += BridgeOnViewModelPropertyChanged;

        _bridgeViewModel.TileWidth = (double)_bridgeEditor.Settings.Get(UiStateSettings.ContentBrowserTileWidth);

        // The shared viewport device belongs to the UI dispatcher.
        _bridgeThumbnailTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(50),
        };
        _bridgeThumbnailTimer.Tick += BridgeOnThumbnailTimerTick;


        ViewportScrolled += BridgeOnThumbnailRenderRequested;

        _bridgeEditor.EditorEventRaised += BridgeOnEditorEventRaised;
    }

    public void Cleanup()
    {
        if (_bridgeEditor is null)
            return;

        _bridgeEditor.EditorEventRaised -= BridgeOnEditorEventRaised;
        _bridgeEditor = null;

        if (_bridgeViewModel is not null)
        {
            _bridgeViewModel.SelectedItemsChanged -= BridgeOnSelectedItemsChanged;
            _bridgeViewModel.ShownItems.Filtered -= SelectChosenItemsAgain;
            _bridgeViewModel.DragDropRequested -= BridgeOnDragDropRequested;
            _bridgeViewModel.ThumbnailRenderRequested -= BridgeOnThumbnailRenderRequested;
            _bridgeViewModel.LocateItemRequested -= BridgeOnLocateItemRequested;
            _bridgeViewModel.AddItemRequested -= BridgeOnAddItemRequested;
            _bridgeViewModel.AddWadRequested -= BridgeOnAddWadRequested;
            _bridgeViewModel.FavoriteToggled -= BridgeOnFavoriteToggled;
            _bridgeViewModel.FilesDropped -= BridgeOnFilesDropped;
            _bridgeViewModel.PropertyChanged -= BridgeOnViewModelPropertyChanged;
            _bridgeViewModel = null;
        }

        ViewportScrolled -= BridgeOnThumbnailRenderRequested;

        BridgeResetThumbnailRenderer();

        if (_bridgeThumbnailTimer is not null)
        {
            _bridgeThumbnailTimer.Tick -= BridgeOnThumbnailTimerTick;
            _bridgeThumbnailTimer = null;
        }

        _bridgeStartDrag = null;
    }

    private void BridgeOnDragDropRequested(object? sender, IReadOnlyList<AssetItemViewModel> items)
    {
        if (_bridgeStartDrag is null || items.Count == 0)
            return;

        if (items.Count == 1)
        {
            if (items[0].WadObject is { } wadObject)
                _bridgeStartDrag(wadObject);
        }
        else
        {
            var wadObjects = items
                .Where(i => i.WadObject is not null)
                .Select(i => i.WadObject!)
                .ToArray();
            if (wadObjects.Length > 0)
                _bridgeStartDrag(wadObjects);
        }
    }

    private void BridgeOnLocateItemRequested(object? sender, AssetItemViewModel item)
    {
        if (_bridgeEditor is null)
            return;

        if (item.WadObject is ImportedGeometry geo)
        {
            ObjectInteractiveCommands.LocateImportedGeometry(_bridgeEditor, geo);
        }
        else if (item.WadObject is WadMoveable or WadStatic)
        {
            _bridgeEditor.ChosenItems = new[] { item.WadObject };
            ObjectInteractiveCommands.LocateItem(_bridgeEditor);
        }

        ScrollToItem(item);
    }

    private void BridgeOnAddItemRequested(object? sender, EventArgs e)
    {
        if (_bridgeEditor is null || _bridgeViewModel?.SelectedItem is not { } selected)
            return;

        string command = selected.WadObject is ImportedGeometry ? "AddImportedGeometry" : "AddItem";

        HostedCommands.GetCommand(command, _bridgeEditor).Execute(null);

        // Validation may have rejected the action; restore the tile animation so the icon
        // doesn't stay grayed out forever.
        if (_bridgeEditor.Action is not EditorActionPlace)
            RestoreLastAnimation();
    }

    private void BridgeOnAddWadRequested(object? sender, EventArgs e)
    {
        // An empty browser names the wad that could not be loaded, so the click on it looks for that file.
        if (_bridgeViewModel is { HasLoadedWads: false }
            && _bridgeEditor?.Level?.Settings is { } settings
            && settings.Wads.FirstOrDefault(static wad => wad.LoadException is not null) is { } failed)
        {
            _bridgeEditor.Service<ResourceReplacement>().Ask(WPFUtils.GetWindowOwner(), settings, failed);
            return;
        }

        _bridgeEditor.Service<LevelWadFiles>().Add(WPFUtils.GetWindowOwner());
    }

    private void BridgeOnFavoriteToggled(object? sender, AssetItemViewModel item)
    {
        if (_bridgeEditor?.Level is not null)
            _bridgeEditor.SetFavorite(item.FavoriteKey, item.IsFavorite);
    }

    private void BridgeOnFilesDropped(object? sender, string[] files)
    {
        if (_bridgeEditor?.Level?.Settings is not { } settings || files.Length == 0)
            return;

        var owner = WPFUtils.GetWindowOwner();

        var wadFiles = files
            .Where(f => Wad2.FileExtensions.Matches(f))
            .Select(f => settings.MakeRelative(f, VariableType.LevelDirectory))
            .ToList();

        if (wadFiles.Count > 0)
            _bridgeEditor.Service<LevelWadFiles>().Add(owner, wadFiles);

        foreach (var file in files.Where(f => BaseGeometryImporter.FileExtensions.Matches(f)))
            _bridgeEditor.Service<ImportedGeometryFiles>().Add(owner, settings.MakeRelative(file, VariableType.LevelDirectory));
    }

    private void BridgeOnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_bridgeEditor is not null
            && _bridgeViewModel is not null
            && e.PropertyName == nameof(ContentBrowserViewModel.TileWidth))
        {
            _ = _bridgeEditor.Settings.SetAsync(UiStateSettings.ContentBrowserTileWidth, (float)_bridgeViewModel.TileWidth);
        }
    }

    private void BridgeOnThumbnailRenderRequested(object? sender, EventArgs e)
        => BridgeQueueVisibleThumbnails();

    private void BridgeQueueVisibleThumbnails()
    {
        // Scroll and filter events can arrive together before WPF arranges the new rows.
        // Resolve the final viewport once when the next thumbnail batch is due.
        _bridgeThumbnailQueue = null;
        _bridgeThumbnailQueueIndex = 0;
        _bridgeThumbnailTimer?.Start();
    }

    private void BridgeResetThumbnailRenderer()
    {
        _bridgeThumbnailTimer?.Stop();
        _bridgeThumbnailQueue = null;
        _bridgeThumbnailQueueIndex = 0;
        _bridgeRenderer?.Dispose();
        _bridgeRenderer = null;
    }

    private void BridgeOnThumbnailTimerTick(object? sender, EventArgs e)
    {
        if (_bridgeThumbnailQueue is null && _bridgeViewModel is { } model)
        {
            _bridgeThumbnailQueue = GetVisibleItems();
            _bridgeThumbnailQueue.RemoveAll(item => item.Thumbnail is not null || model.HasCachedThumbnail(item));
        }

        if (_bridgeThumbnailQueue is null || _bridgeThumbnailQueueIndex >= _bridgeThumbnailQueue.Count)
        {
            _bridgeThumbnailTimer?.Stop();
            _bridgeThumbnailQueue = null;
            _bridgeThumbnailQueueIndex = 0;
            _bridgeRenderer?.GarbageCollect();
            return;
        }

        BridgeRenderThumbnailBatch();
    }

    private void BridgeRenderThumbnailBatch()
    {
        if (_bridgeEditor?.Level?.Settings is not { } settings
            || _bridgeViewModel is null
            || _bridgeThumbnailQueue is null)
            return;

        try
        {
            _bridgeRenderer ??= new OffscreenItemRenderer();

            int end = Math.Min(_bridgeThumbnailQueueIndex + ThumbnailBatchSize, _bridgeThumbnailQueue.Count);
            var pending = new List<AssetItemViewModel>(ThumbnailBatchSize);
            var objects = new List<IWadObject>(ThumbnailBatchSize);

            for (int i = _bridgeThumbnailQueueIndex; i < end; i++)
            {
                var item = _bridgeThumbnailQueue[i];

                if (item.Thumbnail is not null)
                    continue;

                try
                {
                    objects.Add(WadObjectRenderHelper.GetRenderObject(item.WadObject, settings));
                    pending.Add(item);
                }
                catch (Exception ex)
                {
                    _bridgeLogger.Warn(ex, "Failed to prepare thumbnail for {0}.", item.Name);
                }
            }

            var background = ViewColorScheme.Get(_bridgeEditor.Settings, ThemeSettings.Background3D);
            ImageC[]? images = null;

            try
            {
                images = _bridgeRenderer.RenderThumbnails(objects, background);
            }
            catch (Exception ex)
            {
                _bridgeLogger.Warn(ex, "Retrying thumbnails individually to isolate the failed asset.");
            }

            for (int i = 0; i < pending.Count; i++)
            {
                try
                {
                    var image = images is null ? _bridgeRenderer.RenderThumbnail(objects[i], background) : images[i];
                    _bridgeViewModel.SetThumbnail(pending[i], ImageSourceFactory.FromImage(image));
                }
                catch (Exception ex)
                {
                    _bridgeLogger.Warn(ex, "Failed to render thumbnail for {0}.", pending[i].Name);
                }
            }

            _bridgeThumbnailQueueIndex = end;
        }
        catch (Exception ex)
        {
            _bridgeLogger.Error(ex, "Thumbnail renderer failed.");

            BridgeResetThumbnailRenderer();
        }
    }

    private void BridgeOnEditorEventRaised(IEditorEvent obj)
    {
        bool refreshAssets = false;

        if (obj is Editor.LoadedWadsChangedEvent
            or Editor.LoadedImportedGeometriesChangedEvent
            or Editor.GameVersionChangedEvent
            or Editor.LevelChangedEvent)
        {
            // A replacement WAD can reuse the same ids and file timestamps.
            BridgeResetThumbnailRenderer();
            _bridgeViewModel?.InvalidateThumbnailCache();
            refreshAssets = true;
        }

        if (obj is Editor.ConfigurationChangedEvent && _bridgeEditor is not null)
        {
            var background = ViewColorScheme.Get(_bridgeEditor.Settings, ThemeSettings.Background3D);
            refreshAssets = _bridgeEditor.Settings.Get(ItemPreviewSettings.HideInternalObjects) != _bridgeLastHideInternalObjects;

            if (_bridgeThumbnailBackground != background)
            {
                _bridgeThumbnailBackground = background;
                _bridgeViewModel?.InvalidateThumbnailCache();

                if (!refreshAssets)
                    BridgeQueueVisibleThumbnails();
            }
        }

        if (obj is Editor.ChosenItemsChangedEvent itemsChanged && !_bridgeSuppressEditorSync)
        {
            var first = itemsChanged.Current?.FirstOrDefault();
            if (first is not null)
                BridgeSelectWadObject(first);
        }

        if (obj is Editor.ActionChangedEvent actionEvent
            && actionEvent.Previous is EditorActionPlace
            && actionEvent.Current is not EditorActionPlace)
        {
            RestoreLastAnimation();
        }

        if (obj is Editor.InitEvent)
            refreshAssets = true;

        if (refreshAssets)
            BridgeRefreshAssets();
    }

    private bool _bridgeLastHideInternalObjects;

    private void BridgeRefreshAssets()
    {
        if (_bridgeEditor?.Level?.Settings is not { } settings || _bridgeViewModel is null)
            return;

        _bridgeLastHideInternalObjects = _bridgeEditor.Settings.Get(ItemPreviewSettings.HideInternalObjects);
        _bridgeViewModel.RefreshAssets(settings, _bridgeLastHideInternalObjects);
    }

    private void BridgeOnSelectedItemsChanged(object? sender, IReadOnlyList<AssetItemViewModel> items)
    {
        if (_bridgeEditor is null)
            return;

        if (items.Count == 0)
        {
            _bridgeSuppressEditorSync = true;
            try
            {
                var potential = _bridgeEditor.GetFirstWadObject();
                _bridgeEditor.ChosenItems = potential is not null
                    ? new[] { potential }
                    : Array.Empty<IWadObject>();
            }
            finally
            {
                _bridgeSuppressEditorSync = false;
            }
            return;
        }

        var wadObjects = items
            .Where(vm => vm.WadObject is not null)
            .Select(vm => vm.WadObject!)
            .ToArray();
        if (wadObjects.Length == 0)
            return;

        _bridgeSuppressEditorSync = true;
        try
        {
            _bridgeEditor.ChosenItems = wadObjects;
        }
        finally
        {
            _bridgeSuppressEditorSync = false;
        }

        ScrollToItem(items[0]);
    }

    private void BridgeSelectWadObject(IWadObject wadObject)
    {
        if (_bridgeViewModel is null)
            return;

        // Detach to break the feedback loop while we mutate selection programmatically.
        _bridgeViewModel.SelectedItemsChanged -= BridgeOnSelectedItemsChanged;
        try
        {
            var item = _bridgeViewModel.AllItems.FirstOrDefault(i => ReferenceEquals(i.WadObject, wadObject));

            _bridgeViewModel.SelectedItem = item;
            SetSelectionSilently(item);
            ScrollToItem(item);
        }
        finally
        {
            _bridgeViewModel.SelectedItemsChanged += BridgeOnSelectedItemsChanged;
        }
    }
}
