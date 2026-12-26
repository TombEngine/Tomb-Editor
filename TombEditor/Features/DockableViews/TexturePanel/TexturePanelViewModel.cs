#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Features.DockableViews.TexturePanel;

/// <summary>
/// A texture in the list of the panel. A <see cref="LevelTexture"/> compares by its file, which a replacement changes, and a WPF list then no longer finds its selected item and keeps showing the
/// old name. An entry keeps the name that it was made with, and a change of the textures makes new entries.
/// </summary>
/// <param name="texture">The texture.</param>
public sealed class TextureListEntry(LevelTexture texture)
{
    private readonly string _name = texture.ToString();

    /// <summary>Gets the texture.</summary>
    public LevelTexture Texture { get; } = texture;

    /// <inheritdoc/>
    public override string ToString() => _name;
}

internal partial class TexturePanelViewModel : ObservableObject
{
    private static readonly float[] _tileSizes = { 2, 4, 8, 16, 32, 64, 128, 256 };

    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<LevelTextureRequests> _files;
    private readonly ISettings _settings;
    private readonly ISettingsAnnouncer _announcer;
    private readonly INotificationService _notifications;
    private readonly IPanelActions _actions;
    private bool _suppressEditorSync;
    private bool _disposed;

    public ObservableCollection<TextureListEntry> Textures { get; } = new();
    public ObservableCollection<string> BlendModeNames { get; } = new();
    public IReadOnlyList<float> TileSizes => _tileSizes;

    private LevelTexture? _selectedTexture;
    public LevelTexture? SelectedTexture
    {
        get => _selectedTexture;
        set
        {
            if (!SetProperty(ref _selectedTexture, value))
                return;

            SelectEntryOfTexture();
            UpdateButtonStates();
            RequestResetVisibleTexture?.Invoke(this, value);

            // Every change of the visible level texture is announced to the program,
            // including list rebuilds and selection changes coming from the editor itself.
            _picks.Value.AnnounceShownTexture(value);
        }
    }

    private TextureListEntry? _selectedEntry;

    /// <summary>Gets or sets the entry of <see cref="SelectedTexture"/> in the list.</summary>
    public TextureListEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
                SelectedTexture = value?.Texture;
        }
    }

    private int _selectedBlendModeIndex = -1;
    public int SelectedBlendModeIndex
    {
        get => _selectedBlendModeIndex;
        set
        {
            if (!SetProperty(ref _selectedBlendModeIndex, value))
                return;

            if (_suppressEditorSync || value < 0)
                return;

            var area = _picks.Value.Texture;
            area.BlendMode = TextureExtensions.ToBlendMode(value);
            _picks.Value.SelectTexture(area);
        }
    }

    private float _selectedTileSize = 32f;
    public float SelectedTileSize
    {
        get => _selectedTileSize;
        set
        {
            if (!SetProperty(ref _selectedTileSize, value))
                return;
            if (_suppressEditorSync)
                return;
            _ = _settings.SetAsync(UiStateSettings.TextureMapTileSelectionSize, TileSelectionSize.Wrap(value));
            _announcer.AnnounceApplied();
        }
    }

    private bool _isMaterialsVisible;
    public bool IsMaterialsVisible
    {
        get => _isMaterialsVisible;
        private set => SetProperty(ref _isMaterialsVisible, value);
    }

    private bool _areMainButtonsEnabled;
    public bool AreMainButtonsEnabled
    {
        get => _areMainButtonsEnabled;
        private set
        {
            if (SetProperty(ref _areMainButtonsEnabled, value))
            {
                ((RelayCommand)DeleteTextureCommand).NotifyCanExecuteChanged();
                ((RelayCommand)BrowseTextureCommand).NotifyCanExecuteChanged();
                ((RelayCommand)MaterialEditorCommand).NotifyCanExecuteChanged();
                ((RelayCommand)EditAnimationRangesCommand).NotifyCanExecuteChanged();
            }
        }
    }

    private bool _isTextureSoundsEnabled;
    public bool IsTextureSoundsEnabled
    {
        get => _isTextureSoundsEnabled;
        private set
        {
            if (SetProperty(ref _isTextureSoundsEnabled, value))
                ((RelayCommand)TextureSoundsCommand).NotifyCanExecuteChanged();
        }
    }

    private bool _isBumpMapsEnabled;
    public bool IsBumpMapsEnabled
    {
        get => _isBumpMapsEnabled;
        private set
        {
            if (SetProperty(ref _isBumpMapsEnabled, value))
                ((RelayCommand)BumpMapsCommand).NotifyCanExecuteChanged();
        }
    }

    public event EventHandler<LevelTexture?>? RequestResetVisibleTexture;
    public event EventHandler<TextureArea>? RequestShowTexture;
    public event EventHandler<TextureArea>? RequestSelectTexture;

    /// <summary>Raised when the panel should be brought to the front (a texture was centered from elsewhere).</summary>
    public event EventHandler? RequestActivation;
    public event EventHandler? RequestInvalidate;

    public ICommand AddTextureCommand { get; }
    public ICommand DeleteTextureCommand { get; }
    public ICommand BrowseTextureCommand { get; }
    public ICommand RotateCommand { get; }
    public ICommand MirrorCommand { get; }
    public ICommand SetDoubleSidedCommand { get; }

    private bool _isDoubleSided;

    /// <summary>Gets whether the selected texture is double-sided (checked state of the toggle).</summary>
    public bool IsDoubleSided
    {
        get => _isDoubleSided;
        private set => SetProperty(ref _isDoubleSided, value);
    }
    public ICommand EditAnimationRangesCommand { get; }
    public ICommand TextureSoundsCommand { get; }
    public ICommand BumpMapsCommand { get; }
    public ICommand MaterialEditorCommand { get; }

    /// <summary>Initializes a new instance of the <see cref="TexturePanelViewModel"/> class, which hears the changes of the textures until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="picks">Has the texture that the user picked.</param>
    /// <param name="files">Asks the user for the files of the textures.</param>
    /// <param name="settings">The settings, with the size of the tiles.</param>
    /// <param name="announcer">Announces a new size of the tiles.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="actions">The interactive commands, and the windows for the sounds and the bumps of a texture.</param>
    public TexturePanelViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<IPickService> picks,
        ICurrent<LevelTextureRequests> files,
        ISettings settings,
        ISettingsAnnouncer announcer,
        INotificationService notifications,
        IPanelActions actions)
    {
        _messages = messages;
        _sessions = sessions;
        _picks = picks;
        _files = files;
        _settings = settings;
        _announcer = announcer;
        _notifications = notifications;
        _actions = actions;

        messages.For(this)
            .On<GameVersionChangedMessage>(static (panel, _) => panel.ShowLevel())
            .On<LevelOpenedMessage>(static (panel, _) => panel.OnLevelOpened())
            .On<LoadedTexturesChangedMessage>(static (panel, change) => panel.OnLoadedTexturesChanged(change))
            .On<SelectedTextureChangedMessage>(static (panel, change) => panel.OnSelectedTextureChanged(change))
            .On<SettingsAppliedMessage>(static (panel, _) => panel.OnSettingsApplied());

        // Start from the configured tile size instead of the field default.
        if (_tileSizes.Contains(_settings.Get(UiStateSettings.TextureMapTileSelectionSize)))
            _selectedTileSize = _settings.Get(UiStateSettings.TextureMapTileSelectionSize);

        AddTextureCommand = actions.GetCommand("AddTexture");

        RotateCommand = actions.GetCommand("RotateTexture");

        MirrorCommand = actions.GetCommand("MirrorTexture");

        SetDoubleSidedCommand = actions.GetCommand("SetTextureDoubleSided");

        var editAnimationRanges = actions.GetCommand("EditAnimationRanges");
        EditAnimationRangesCommand = new RelayCommand(() => editAnimationRanges.Execute(null), () => AreMainButtonsEnabled);

        DeleteTextureCommand = new RelayCommand(DeleteSelected, () => AreMainButtonsEnabled);
        BrowseTextureCommand = new RelayCommand(BrowseSelected, () => AreMainButtonsEnabled);
        TextureSoundsCommand = new RelayCommand(OpenTextureSounds, () => IsTextureSoundsEnabled);
        BumpMapsCommand = new RelayCommand(OpenBumpMaps, () => IsBumpMapsEnabled);
        MaterialEditorCommand = new RelayCommand(OpenMaterialEditor, () => AreMainButtonsEnabled);
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _messages.Stop(this);
    }

    /// <summary>Shows a texture area of a level texture: selects its texture and its area, scrolls the map to it and asks to bring the panel forward.</summary>
    /// <param name="texture">The texture area; an area of no level texture changes nothing.</param>
    public void ShowTexture(TextureArea texture)
    {
        if (texture.Texture is not LevelTexture levelTexture)
            return;

        _suppressEditorSync = true;
        try
        {
            SelectedTexture = levelTexture;
            ApplyTextureControls(texture);
            RequestShowTexture?.Invoke(this, texture);
            RequestActivation?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    /// <summary>Picks a texture area, which the user marked on the map.</summary>
    /// <param name="texture">The texture area.</param>
    public void PickTexture(TextureArea texture)
        => _picks.Value.SelectTexture(texture);

    /// <summary>Fits the blend modes and the buttons to the engine of the open level.</summary>
    public void ShowLevel()
    {
        RebuildBlendModes();
        UpdateButtonStates();
    }

    private void OnLevelOpened()
    {
        ShowLevel();
        RebuildTextureList(preserveSelection: false);
    }

    private void OnLoadedTexturesChanged(LoadedTexturesChangedMessage change)
    {
        RebuildTextureList(preserveSelection: true);

        if (change.TextureToSelect is { } added)
            SelectedTexture = Textures.FirstOrDefault(entry => entry.Texture == added)?.Texture;

        RequestInvalidate?.Invoke(this, EventArgs.Empty);
    }

    private void OnSelectedTextureChanged(SelectedTextureChangedMessage change)
    {
        _suppressEditorSync = true;
        try
        {
            if (change.Current.Texture is LevelTexture toSelect)
                SelectedTexture = toSelect;
            ApplyTextureControls(change.Current);
            RequestSelectTexture?.Invoke(this, change.Current);
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void OnSettingsApplied()
    {
        if (!_tileSizes.Contains(_settings.Get(UiStateSettings.TextureMapTileSelectionSize)))
            return;

        _suppressEditorSync = true;
        try
        {
            SelectedTileSize = _settings.Get(UiStateSettings.TextureMapTileSelectionSize);
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void RebuildTextureList(bool preserveSelection)
    {
        if (_sessions.Current?.Level.Settings is not { } settings)
        {
            Textures.Clear();
            return;
        }

        var previous = preserveSelection ? SelectedTexture : null;

        _suppressEditorSync = true;
        try
        {
            Textures.Clear();
            foreach (var tex in settings.Textures)
                Textures.Add(new TextureListEntry(tex));

            // A texture that disappeared on a reload leaves nothing selected; only a fresh list picks the first.
            SelectedTexture = previous is null
                ? Textures.FirstOrDefault()?.Texture
                : Textures.FirstOrDefault(entry => entry.Texture.Equals(previous))?.Texture;

            // The entries are new also when the texture is the same as before.
            SelectEntryOfTexture();
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    // The entry follows the texture and does not set it: a texture that is not in the list stays selected with no entry.
    private void SelectEntryOfTexture()
    {
        TextureListEntry? selected = Textures.FirstOrDefault(entry => ReferenceEquals(entry.Texture, SelectedTexture))
            ?? Textures.FirstOrDefault(entry => entry.Texture.Equals((object?)SelectedTexture));

        SetProperty(ref _selectedEntry, selected, nameof(SelectedEntry));
    }

    private void RebuildBlendModes()
    {
        if (_sessions.Current?.Level.Settings is not { } settings)
            return;

        _suppressEditorSync = true;
        try
        {
            BlendModeNames.Clear();
            foreach (BlendMode mode in settings.Engine.Textures.BlendModes(settings))
                BlendModeNames.Add(mode.UserName());

            ApplyTextureControls(_picks.Value.Texture);
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void ApplyTextureControls(TextureArea texture)
    {
        _suppressEditorSync = true;
        try
        {
            IsDoubleSided = texture.DoubleSided;
            int newIndex = texture.BlendMode.ToUserIndex();
            SelectedBlendModeIndex = newIndex < BlendModeNames.Count ? newIndex : -1;
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void UpdateButtonStates()
    {
        AreMainButtonsEnabled = SelectedTexture is not null;

        var level = _sessions.Current?.Level;
        if (level is null)
        {
            IsTextureSoundsEnabled = false;
            IsBumpMapsEnabled = false;
            IsMaterialsVisible = false;
            return;
        }

        IsTextureSoundsEnabled = AreMainButtonsEnabled && level.Settings.Engine.Textures.HasFootStepSounds;
        IsBumpMapsEnabled = AreMainButtonsEnabled && level.Settings.Engine.Textures.HasBumpMaps;
        IsMaterialsVisible = level.Settings.Engine.Textures.HasMaterials;
    }

    private void DeleteSelected()
    {
        if (SelectedTexture is { } tex)
            _files.Value.Remove(WPFUtils.GetWindowOwner(), tex);
    }

    private void BrowseSelected()
    {
        if (SelectedTexture is { } tex)
            _files.Value.Replace(WPFUtils.GetWindowOwner(), tex);
    }

    private void OpenTextureSounds()
    {
        if (SelectedTexture is { } tex)
            _actions.EditTextureSounds(tex, WPFUtils.GetWindowOwner());
    }

    private void OpenBumpMaps()
    {
        if (SelectedTexture is { } tex)
            _actions.EditBumpMaps(tex, WPFUtils.GetWindowOwner());
    }

    private void OpenMaterialEditor()
    {
        if (_sessions.Current?.Level.Settings is not { } settings)
            return;

        var list = Textures.Select(entry => (Texture)entry.Texture);
        var result = MaterialEditorDialog.Show(list, new SettingsWindowPlacementStore(_settings), SelectedTexture, "MaterialEditor");
        if (result.MaterialChanged && !string.IsNullOrEmpty(result.MaterialFileName))
        {
            _notifications.NotifyOrClear(
                "Material settings for selected texture were saved to " + result.MaterialFileName + ".",
                PopupType.Info);
        }
    }
}
