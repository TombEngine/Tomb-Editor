#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;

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

internal partial class ItemBrowserViewModel : ObservableObject
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<IPickService> _picks;
    private readonly ISettings _settings;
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
                _picks.Value.ChooseItems([wadObject]);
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

    /// <summary>Raised when the panel asks to be brought to the front, because an item was chosen elsewhere.</summary>
    public event EventHandler? ActivationRequested;

    /// <summary>Raised when the settings of the preview may have changed.</summary>
    public event EventHandler? PreviewSettingsChanged;

    /// <summary>Gets a value indicating whether the preview turns the item that it shows.</summary>
    public bool AnimatesPreview => _settings.Get(ItemPreviewSettings.Animate);

    public ICommand AddCommand { get; }
    public ICommand LocateCommand { get; }
    public ICommand PreviousCommand { get; }
    public ICommand NextCommand { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemBrowserViewModel"/> class, which follows the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="preview">The state of the preview, which ends with this view model.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="picks">The items that the user chose.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="actions">Gives the commands.</param>
    public ItemBrowserViewModel(
        ResourcePreviewViewModel preview,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<IPickService> picks,
        ISettings settings,
        IPanelActions actions)
    {
        Preview = preview;
        _messages = messages;
        _sessions = sessions;
        _picks = picks;
        _settings = settings;

        messages.For(this)
            .On<LoadedWadsChangedMessage>(static (browser, _) => browser.OnItemsChanged())
            .On<GameVersionChangedMessage>(static (browser, _) => browser.OnItemsChanged())
            .On<LevelOpenedMessage>(static (browser, _) => browser.RebuildList()) // The wads of a new level are announced after the level.
            .On<ChosenItemsChangedMessage>(static (browser, _) => browser.OnChosenItemsChanged())
            .On<SettingsAppliedMessage>(static (browser, _) => browser.OnSettingsApplied());

        ICommand place = actions.GetCommand("AddItem");

        AddCommand = new RelayCommand(() => PlaceSelected(place));

        LocateCommand = actions.GetCommand("LocateItem");

        PreviousCommand = new RelayCommand(SelectPrevious, () => Items.Count > 0);
        NextCommand = new RelayCommand(SelectNext, () => Items.Count > 0);
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        Preview.Dispose();
        _messages.Stop(this);
    }

    /// <summary>Shows the items of the open level. The panel calls it when it listens to <see cref="SelectedItemChanged"/>.</summary>
    public void ShowLevel()
    {
        RebuildList();
        ShowFromWad = _settings.Get(ItemPreviewSettings.ShowMultipleWadsPrompt);
    }

    /// <summary>Gets what the preview draws for an item: the mesh of Lara with her skin and joints put together, and every other object as it is.</summary>
    /// <param name="wadObject">The item.</param>
    /// <returns>The object to draw.</returns>
    public IWadObject? GetRenderObject(IWadObject? wadObject)
        => wadObject is WadMoveable moveable && _sessions.Current is { } session ? WadObjectRenderHelper.GetRenderObject(moveable, session.Level.Settings) : wadObject;

    private void OnItemsChanged()
    {
        RebuildList();
        ChooseShownItem();
    }

    private void OnSettingsApplied()
    {
        if (_settings.Get(ItemPreviewSettings.HideInternalObjects) != _hideInternalObjects)
            OnItemsChanged();

        ShowFromWad = _settings.Get(ItemPreviewSettings.ShowMultipleWadsPrompt);
        PreviewSettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnChosenItemsChanged()
    {
        if (_picks.Value.GetFirstWadObject() is { } wadObject)
            ShowChosenItem(wadObject);

        if (!IsChoosingShownItem && _picks.Value.GetFirstWadObject() is not null)
            ActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowChosenItem(IWadObject wadObject)
    {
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

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            if (_sessions.Current?.Level.Settings is not { } settings)
            {
                Items.Clear();
                SelectedItem = null;
                return;
            }

            var previousObject = SelectedItem?.WadObject ?? _picks.Value.GetFirstWadObject();
            var gameVersion = settings.GameVersion;
            var hideInternal = _settings.Get(ItemPreviewSettings.HideInternalObjects);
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

        var chosen = _picks.Value.GetFirstWadObject();

        if (chosen is null ? _picks.Value.ChosenItems.Count > 0 : Items.Any(item => Equals(item.WadObject, chosen)))
            return;

        IsChoosingShownItem = true;

        try
        {
            _picks.Value.ChooseItems([shown]);
        }
        finally
        {
            IsChoosingShownItem = false;
        }
    }

    private void UpdateFromWadLabel(IWadObject? wadObject)
    {
        if (wadObject is null || _sessions.Current?.Level.Settings is not { } settings)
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
        if (SelectedItem?.WadObject is { } wadObject && !_picks.Value.ChosenItems.Contains(wadObject))
            _picks.Value.ChooseItems([wadObject]);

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
