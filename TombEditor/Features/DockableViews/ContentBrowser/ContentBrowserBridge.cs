#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Windows.Threading;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Imaging;

namespace TombEditor.Features.DockableViews.ContentBrowser;

/// <summary>
/// Joins the content browser and the open level: it shows the items of the level, draws their thumbnails, keeps the chosen items and the selection of the browser the same, and does what the
/// user asks for in the browser. <see cref="Dispose"/> takes the two apart.
/// </summary>
internal sealed class ContentBrowserBridge : IDisposable
{
    private const int ThumbnailBatchSize = 10;

    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly ContentBrowserView _view;
    private readonly ContentBrowserViewModel _viewModel;
    private readonly Action<object> _startDrag;
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<ContentBrowserActions> _contentActions;
    private readonly ISettings _settings;
    private readonly IModeService _modes;
    private readonly IPanelActions _panelActions;

    // The shared viewport device belongs to the UI dispatcher.
    private readonly DispatcherTimer _thumbnailTimer;

    private OffscreenItemRenderer? _renderer;
    private List<AssetItemViewModel>? _thumbnailQueue;
    private int _thumbnailQueueIndex;
    private bool _suppressEditorSync;
    private bool _lastHideInternalObjects;
    private Vector4 _thumbnailBackground;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="ContentBrowserBridge"/> class and shows the items of the open level.</summary>
    /// <param name="view">The browser.</param>
    /// <param name="viewModel">The view model of the browser.</param>
    /// <param name="startDrag">Starts to drag what the user pulls out of the browser.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="picks">The items that the user chose.</param>
    /// <param name="contentActions">What the browser does with the level.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="modes">Tells whether the user is placing an item.</param>
    /// <param name="panelActions">Gives the commands that place an item.</param>
    public ContentBrowserBridge(
        ContentBrowserView view,
        ContentBrowserViewModel viewModel,
        Action<object> startDrag,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<IPickService> picks,
        ICurrent<ContentBrowserActions> contentActions,
        ISettings settings,
        IModeService modes,
        IPanelActions panelActions)
    {
        _view = view;
        _viewModel = viewModel;
        _startDrag = startDrag;
        _messages = messages;
        _sessions = sessions;
        _picks = picks;
        _contentActions = contentActions;
        _settings = settings;
        _modes = modes;
        _panelActions = panelActions;
        _thumbnailBackground = ViewColorScheme.Get(settings, ThemeSettings.Background3D);

        view.DataContext = viewModel;

        viewModel.SelectedItemsChanged += OnSelectedItemsChanged;
        viewModel.ShownItems.Filtered += view.SelectChosenItemsAgain;
        viewModel.DragDropRequested += OnDragDropRequested;
        viewModel.ThumbnailRenderRequested += OnThumbnailRenderRequested;
        viewModel.LocateItemRequested += OnLocateItemRequested;
        viewModel.AddItemRequested += OnAddItemRequested;
        viewModel.AddWadRequested += OnAddWadRequested;
        viewModel.FavoriteToggled += OnFavoriteToggled;
        viewModel.FilesDropped += OnFilesDropped;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        viewModel.TileWidth = (double)settings.Get(UiStateSettings.ContentBrowserTileWidth);

        _thumbnailTimer = new DispatcherTimer(DispatcherPriority.Background, view.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(50),
        };
        _thumbnailTimer.Tick += OnThumbnailTimerTick;

        view.ViewportScrolled += OnThumbnailRenderRequested;

        messages.For(this)
            .On<LoadedWadsChangedMessage>(static (bridge, _) => bridge.OnContentChanged())
            .On<LoadedImportedGeometriesChangedMessage>(static (bridge, _) => bridge.OnContentChanged())
            .On<GameVersionChangedMessage>(static (bridge, _) => bridge.OnContentChanged())
            .On<LevelOpenedMessage>(static (bridge, _) => bridge.OnContentChanged())
            .On<SettingsAppliedMessage>(static (bridge, _) => bridge.OnSettingsApplied())
            .On<ChosenItemsChangedMessage>(static (bridge, change) => bridge.OnChosenItemsChanged(change))
            .On<ActionChangedMessage>(static (bridge, change) => bridge.OnActionChanged(change));

        RefreshAssets();
    }

    /// <summary>Stops following the level and the browser.</summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _messages.Stop(this);

        _viewModel.SelectedItemsChanged -= OnSelectedItemsChanged;
        _viewModel.ShownItems.Filtered -= _view.SelectChosenItemsAgain;
        _viewModel.DragDropRequested -= OnDragDropRequested;
        _viewModel.ThumbnailRenderRequested -= OnThumbnailRenderRequested;
        _viewModel.LocateItemRequested -= OnLocateItemRequested;
        _viewModel.AddItemRequested -= OnAddItemRequested;
        _viewModel.AddWadRequested -= OnAddWadRequested;
        _viewModel.FavoriteToggled -= OnFavoriteToggled;
        _viewModel.FilesDropped -= OnFilesDropped;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _view.ViewportScrolled -= OnThumbnailRenderRequested;

        ResetThumbnailRenderer();
        _thumbnailTimer.Tick -= OnThumbnailTimerTick;
    }

    private void OnDragDropRequested(object? sender, IReadOnlyList<AssetItemViewModel> items)
    {
        if (items.Count == 0)
            return;

        if (items.Count == 1)
        {
            if (items[0].WadObject is { } wadObject)
                _startDrag(wadObject);
        }
        else
        {
            var wadObjects = items
                .Where(i => i.WadObject is not null)
                .Select(i => i.WadObject!)
                .ToArray();
            if (wadObjects.Length > 0)
                _startDrag(wadObjects);
        }
    }

    private void OnLocateItemRequested(object? sender, AssetItemViewModel item)
    {
        _contentActions.Value.Locate(item.WadObject);
        _view.ScrollToItem(item);
    }

    private void OnAddItemRequested(object? sender, EventArgs e)
    {
        if (_viewModel.SelectedItem is not { } selected)
            return;

        string command = selected.WadObject is ImportedGeometry ? "AddImportedGeometry" : "AddItem";

        _panelActions.GetCommand(command).Execute(null);

        // Validation may have rejected the action; restore the tile animation so the icon
        // doesn't stay grayed out forever.
        if (_modes.Action is not EditorActionPlace)
            _view.RestoreLastAnimation();
    }

    // An empty browser names the wad that could not be loaded, so the click on it looks for that file.
    private void OnAddWadRequested(object? sender, EventArgs e)
        => _contentActions.Value.AddWad(WPFUtils.GetWindowOwner(), _viewModel.HasLoadedWads);

    private void OnFavoriteToggled(object? sender, AssetItemViewModel item)
    {
        if (_sessions.Current is not null)
            _contentActions.Value.SetFavorite(item.FavoriteKey, item.IsFavorite);
    }

    private void OnFilesDropped(object? sender, string[] files)
    {
        if (_sessions.Current is not null && files.Length > 0)
            _contentActions.Value.AddFiles(WPFUtils.GetWindowOwner(), files);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ContentBrowserViewModel.TileWidth))
            _ = _settings.SetAsync(UiStateSettings.ContentBrowserTileWidth, (float)_viewModel.TileWidth);
    }

    private void OnThumbnailRenderRequested(object? sender, EventArgs e)
        => QueueVisibleThumbnails();

    private void QueueVisibleThumbnails()
    {
        // Scroll and filter events can arrive together before WPF arranges the new rows.
        // Resolve the final viewport once when the next thumbnail batch is due.
        _thumbnailQueue = null;
        _thumbnailQueueIndex = 0;
        _thumbnailTimer.Start();
    }

    private void ResetThumbnailRenderer()
    {
        _thumbnailTimer.Stop();
        _thumbnailQueue = null;
        _thumbnailQueueIndex = 0;
        _renderer?.Dispose();
        _renderer = null;
    }

    private void OnThumbnailTimerTick(object? sender, EventArgs e)
    {
        if (_thumbnailQueue is null)
        {
            _thumbnailQueue = _view.GetVisibleItems();
            _thumbnailQueue.RemoveAll(item => item.Thumbnail is not null || _viewModel.HasCachedThumbnail(item));
        }

        if (_thumbnailQueueIndex >= _thumbnailQueue.Count)
        {
            _thumbnailTimer.Stop();
            _thumbnailQueue = null;
            _thumbnailQueueIndex = 0;
            _renderer?.GarbageCollect();
            return;
        }

        RenderThumbnailBatch();
    }

    private void RenderThumbnailBatch()
    {
        if (_sessions.Current?.Level.Settings is not { } settings || _thumbnailQueue is null)
            return;

        try
        {
            _renderer ??= new OffscreenItemRenderer();

            int end = Math.Min(_thumbnailQueueIndex + ThumbnailBatchSize, _thumbnailQueue.Count);
            var pending = new List<AssetItemViewModel>(ThumbnailBatchSize);
            var objects = new List<IWadObject>(ThumbnailBatchSize);

            for (int i = _thumbnailQueueIndex; i < end; i++)
            {
                var item = _thumbnailQueue[i];

                if (item.Thumbnail is not null)
                    continue;

                try
                {
                    objects.Add(WadObjectRenderHelper.GetRenderObject(item.WadObject, settings));
                    pending.Add(item);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Failed to prepare thumbnail for {0}.", item.Name);
                }
            }

            var background = ViewColorScheme.Get(_settings, ThemeSettings.Background3D);
            ImageC[]? images = null;

            try
            {
                images = _renderer.RenderThumbnails(objects, background);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Retrying thumbnails individually to isolate the failed asset.");
            }

            for (int i = 0; i < pending.Count; i++)
            {
                try
                {
                    var image = images is null ? _renderer.RenderThumbnail(objects[i], background) : images[i];
                    _viewModel.SetThumbnail(pending[i], ImageSourceFactory.FromImage(image));
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Failed to render thumbnail for {0}.", pending[i].Name);
                }
            }

            _thumbnailQueueIndex = end;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Thumbnail renderer failed.");

            ResetThumbnailRenderer();
        }
    }

    private void OnContentChanged()
    {
        // A replacement WAD can reuse the same ids and file timestamps.
        ResetThumbnailRenderer();
        _viewModel.InvalidateThumbnailCache();
        RefreshAssets();
    }

    private void OnSettingsApplied()
    {
        var background = ViewColorScheme.Get(_settings, ThemeSettings.Background3D);
        bool refreshAssets = _settings.Get(ItemPreviewSettings.HideInternalObjects) != _lastHideInternalObjects;

        if (_thumbnailBackground != background)
        {
            _thumbnailBackground = background;
            _viewModel.InvalidateThumbnailCache();

            if (!refreshAssets)
                QueueVisibleThumbnails();
        }

        if (refreshAssets)
            RefreshAssets();
    }

    private void OnChosenItemsChanged(ChosenItemsChangedMessage change)
    {
        if (!_suppressEditorSync && change.Current.FirstOrDefault() is { } first)
            SelectWadObject(first);
    }

    private void OnActionChanged(ActionChangedMessage change)
    {
        if (change.Previous is EditorActionPlace && change.Current is not EditorActionPlace)
            _view.RestoreLastAnimation();
    }

    private void RefreshAssets()
    {
        if (_sessions.Current?.Level.Settings is not { } settings)
            return;

        _lastHideInternalObjects = _settings.Get(ItemPreviewSettings.HideInternalObjects);
        _viewModel.RefreshAssets(settings, _lastHideInternalObjects);
    }

    private void OnSelectedItemsChanged(object? sender, IReadOnlyList<AssetItemViewModel> items)
    {
        if (_sessions.Current is null)
            return;

        IPickService picks = _picks.Value;

        if (items.Count == 0)
        {
            _suppressEditorSync = true;
            try
            {
                picks.ChooseItems(picks.GetFirstWadObject() is { } potential ? [potential] : []);
            }
            finally
            {
                _suppressEditorSync = false;
            }
            return;
        }

        var wadObjects = items
            .Where(vm => vm.WadObject is not null)
            .Select(vm => vm.WadObject!)
            .ToArray();
        if (wadObjects.Length == 0)
            return;

        _suppressEditorSync = true;
        try
        {
            picks.ChooseItems(wadObjects);
        }
        finally
        {
            _suppressEditorSync = false;
        }

        _view.ScrollToItem(items[0]);
    }

    private void SelectWadObject(IWadObject wadObject)
    {
        // Detach to break the feedback loop while we mutate selection programmatically.
        _viewModel.SelectedItemsChanged -= OnSelectedItemsChanged;
        try
        {
            var item = _viewModel.AllItems.FirstOrDefault(i => ReferenceEquals(i.WadObject, wadObject));

            _viewModel.SelectedItem = item;
            _view.SetSelectionSilently(item);
            _view.ScrollToItem(item);
        }
        finally
        {
            _viewModel.SelectedItemsChanged += OnSelectedItemsChanged;
        }
    }
}
