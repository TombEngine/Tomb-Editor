#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Features.DockableViews.ItemBrowser;

public sealed class ItemBrowserEntry
{
    public IWadObject WadObject { get; }
    public string DisplayName { get; }

    public ItemBrowserEntry(IWadObject wadObject, TRVersion.Game gameVersion)
    {
        WadObject = wadObject;
        DisplayName = wadObject.ToString(gameVersion);
    }
}

public partial class ItemBrowserViewModel : ObservableObject
{
    private readonly Editor _editor;
    private bool _suppressEditorSync;
    private bool _disposed;
    private bool _hideInternalObjects;

    /// <summary>Gets the preview loading state and resource replacement action.</summary>
    public ResourcePreviewViewModel Preview { get; }

    public ObservableCollection<ItemBrowserEntry> Items { get; } = new();

    /// <summary>Gets a value indicating whether the panel is choosing the item that it shows by itself, which is no reason to bring it to the front.</summary>
    public bool IsChoosingShownItem { get; private set; }

    private ItemBrowserEntry? _selectedItem;
    public ItemBrowserEntry? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (!SetProperty(ref _selectedItem, value))
                return;

            ((RelayCommand)PreviousCommand).NotifyCanExecuteChanged();
            ((RelayCommand)NextCommand).NotifyCanExecuteChanged();

            UpdateFromWadLabel(value?.WadObject);
            SelectedItemChanged?.Invoke(this, value?.WadObject);

            if (_suppressEditorSync)
                return;

            if (value?.WadObject is { } wadObject)
                _editor.ChosenItems = new[] { wadObject };
        }
    }

    private string _fromWadText = string.Empty;
    public string FromWadText
    {
        get => _fromWadText;
        private set => SetProperty(ref _fromWadText, value);
    }

    private string _fromWadTooltip = string.Empty;
    public string FromWadTooltip
    {
        get => _fromWadTooltip;
        private set => SetProperty(ref _fromWadTooltip, value);
    }

    private bool _showFromWad;
    public bool ShowFromWad
    {
        get => _showFromWad;
        private set => SetProperty(ref _showFromWad, value);
    }

    // Raised when SelectedItem changes; the View applies FindLaraSkin / sets panelItem.CurrentObject.
    public event EventHandler<IWadObject?>? SelectedItemChanged;

    /// <summary>Raised when the chosen item changed elsewhere so the preview camera is reset even if the item is the same.</summary>
    public event EventHandler? ResetCameraRequested;

    public ICommand AddCommand { get; }
    public ICommand LocateCommand { get; }
    public ICommand PreviousCommand { get; }
    public ICommand NextCommand { get; }

    public ItemBrowserViewModel(Editor editor)
    {
        _editor = editor;
        Preview = new ResourcePreviewViewModel(editor, importedGeometry: false);
        _editor.EditorEventRaised += OnEditorEventRaised;

        ICommand place = HostedCommands.GetCommand("AddItem", _editor);

        AddCommand = new RelayCommand(() => PlaceSelected(place));

        LocateCommand = HostedCommands.GetCommand("LocateItem", _editor);

        PreviousCommand = new RelayCommand(SelectPrevious, () => Items.Count > 0);
        NextCommand = new RelayCommand(SelectNext, () => Items.Count > 0);
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        Preview.Dispose();
        _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        bool hideInternalObjectsChanged = obj is Editor.ConfigurationChangedEvent &&
                                          _editor.Settings.Get(ItemPreviewSettings.HideInternalObjects) != _hideInternalObjects;

        if (obj is Editor.LoadedWadsChangedEvent or Editor.GameVersionChangedEvent or Editor.LevelChangedEvent or Editor.InitEvent
            || hideInternalObjectsChanged)
        {
            RebuildList();

            // The wads of a new level are announced after the level.
            if (obj is not (Editor.LevelChangedEvent or Editor.InitEvent))
                ChooseShownItem();
        }

        if (obj is Editor.ChosenItemsChangedEvent)
        {
            var wadObject = _editor.GetFirstWadObject();
            if (wadObject is null)
                return;

            if (Equals(SelectedItem?.WadObject, wadObject))
            {
                ResetCameraRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            _suppressEditorSync = true;

            try
            {
                SelectedItem = Items.FirstOrDefault(i => Equals(i.WadObject, wadObject));
            }
            finally
            {
                _suppressEditorSync = false;
            }
        }

        if (obj is Editor.ConfigurationChangedEvent || obj is Editor.InitEvent)
            ShowFromWad = _editor.Settings.Get(ItemPreviewSettings.ShowMultipleWadsPrompt);
    }

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            if (_editor.Level?.Settings is not { } settings)
            {
                Items.Clear();
                SelectedItem = null;
                return;
            }

            var previousObject = SelectedItem?.WadObject ?? _editor.GetFirstWadObject();
            var gameVersion = settings.GameVersion;
            var hideInternal = _editor.Settings.Get(ItemPreviewSettings.HideInternalObjects);
            _hideInternalObjects = hideInternal;

            Items.Clear();

            foreach (var moveable in settings.WadGetAllMoveables().Values)
            {
                if (hideInternal && TrCatalog.IsHidden(gameVersion, moveable.Id.TypeId))
                    continue;
                Items.Add(new ItemBrowserEntry(moveable, gameVersion));
            }

            foreach (var staticMesh in settings.WadGetAllStatics().Values)
                Items.Add(new ItemBrowserEntry(staticMesh, gameVersion));

            if (Items.Count == 0)
            {
                SelectedItem = null;
                return;
            }

            SelectedItem =
                Items.FirstOrDefault(i => Equals(i.WadObject, previousObject))
                ?? Items.FirstOrDefault();
        }
        finally
        {
            _suppressEditorSync = false;
            ((RelayCommand)PreviousCommand).NotifyCanExecuteChanged();
            ((RelayCommand)NextCommand).NotifyCanExecuteChanged();
        }
    }

    // Commands and the object brush work with the chosen item, so the item that the list shows is chosen when there is no other choice or its item is gone.
    private void ChooseShownItem()
    {
        if (SelectedItem?.WadObject is not { } shown)
            return;

        var chosen = _editor.GetFirstWadObject();

        if (chosen is null ? _editor.ChosenItems.Count > 0 : Items.Any(item => Equals(item.WadObject, chosen)))
            return;

        IsChoosingShownItem = true;

        try
        {
            _editor.ChosenItems = new[] { shown };
        }
        finally
        {
            IsChoosingShownItem = false;
        }
    }

    private void UpdateFromWadLabel(IWadObject? wadObject)
    {
        if (wadObject is null || _editor.Level?.Settings is not { } settings)
        {
            FromWadText = string.Empty;
            FromWadTooltip = string.Empty;
            return;
        }

        ItemType? itemType = wadObject switch
        {
            WadMoveable m => new ItemType(m.Id, settings),
            WadStatic s => new ItemType(s.Id, settings),
            _ => null
        };

        if (itemType is null)
        {
            FromWadText = string.Empty;
            FromWadTooltip = string.Empty;
            return;
        }

        var wad = settings.WadTryGetWad(itemType.Value, out bool multiple);
        if (wad is null)
        {
            FromWadText = string.Empty;
            FromWadTooltip = string.Empty;
            return;
        }

        FromWadText = "From " + Path.GetFileName(wad.Path);
        FromWadTooltip = (multiple
            ? "This object exists in several wads.\nUsed one is: "
            : "From: ") + settings.MakeAbsolute(wad.Path);
    }

    // The command places the chosen item of the editor. An imported geometry chosen in another browser
    // leaves the selection of the list as it is, so the item that the panel shows is chosen first.
    private void PlaceSelected(ICommand place)
    {
        if (SelectedItem?.WadObject is { } wadObject && !_editor.ChosenItems.Contains(wadObject))
            _editor.ChosenItems = new[] { wadObject };

        place.Execute(null);
    }

    private void SelectPrevious()
    {
        if (Items.Count == 0)
            return;
        var index = SelectedItem is null ? 0 : Items.IndexOf(SelectedItem);
        SelectedItem = Items[(index - 1 + Items.Count) % Items.Count];
    }

    private void SelectNext()
    {
        if (Items.Count == 0)
            return;
        var index = SelectedItem is null ? -1 : Items.IndexOf(SelectedItem);
        SelectedItem = Items[(index + 1) % Items.Count];
    }
}
