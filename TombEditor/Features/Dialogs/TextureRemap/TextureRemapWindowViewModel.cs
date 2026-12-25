#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.TextureRemap;

internal partial class TextureRemapWindowViewModel : DialogViewModel
{
    private readonly LevelSession _session;
    private readonly ISelectionService _selection;
    private readonly ILevelDocument _document;
    private readonly EditorUndoManager _undo;
    private readonly IModeService _modes;
    private readonly ISettings _settings;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceImageSize))]
    private LevelTexture? _sourceTexture;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DestinationImageSize))]
    private LevelTexture? _destinationTexture;

    [ObservableProperty] private Vector2 _sourceStart = Vector2.Zero;
    [ObservableProperty] private Vector2 _sourceEnd = Vector2.Zero;
    [ObservableProperty] private Vector2 _destinationStart = Vector2.Zero;
    [ObservableProperty] private float _scaling = 1.0f;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDestinationPanelEnabled))]
    private bool _untextureCompletely;

    [ObservableProperty] private bool _restrictToSelectedRooms = true;
    [ObservableProperty] private bool _remapAnimTextures = true;
    [ObservableProperty] private string _statusText = string.Empty;

    /// <summary>Gets what the texture maps of the window read.</summary>
    public TextureMapSource MapSource { get; }

    public ObservableCollection<LevelTexture> Textures { get; } = new();

    public Vector2 SourceImageSize => SourceTexture?.Image.Size ?? Vector2.Zero;
    public Vector2 DestinationImageSize => DestinationTexture?.Image.Size ?? Vector2.Zero;

    public bool IsDestinationPanelEnabled => !UntextureCompletely;

    public event EventHandler? RemapRectanglesChanged;

    public TextureRemapWindowViewModel(
        LevelSession session,
        ISelectionService selection,
        ILevelDocument document,
        EditorUndoManager undo,
        IModeService modes,
        ISettings settings,
        TextureMapSource mapSource,
        ILocalizationService? localizationService = null)
    {
        _session = session;
        _selection = selection;
        _document = document;
        _undo = undo;
        _modes = modes;
        _settings = settings;
        MapSource = mapSource;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        foreach (var tex in _session.Level.Settings.Textures)
            Textures.Add(tex);

        _sourceTexture = Textures.FirstOrDefault();
        _destinationTexture = Textures.FirstOrDefault();

        if (_sourceTexture is not null)
            _sourceEnd = _sourceTexture.Image.Size;
    }

    partial void OnSourceTextureChanged(LevelTexture? value)
    {
        if (value is null)
            return;

        var bounds = new Rectangle2(Vector2.Zero, value.Image.Size);

        if (!bounds.Contains(SourceStart) || !bounds.Contains(SourceEnd))
        {
            SourceStart = Vector2.Zero;
            SourceEnd = value.Image.Size;
        }

        RemapRectanglesChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnDestinationTextureChanged(LevelTexture? value)
        => RemapRectanglesChanged?.Invoke(this, EventArgs.Empty);

    // Moves the destination start back inside the destination image when the source area grows.
    partial void OnSourceEndChanged(Vector2 value)
    {
        if (DestinationTexture is null)
            return;

        Vector2 destinationEnd = DestinationStart + (value - SourceStart);
        Vector2 destinationSize = DestinationTexture.Image.Size;
        Vector2 destinationStart = DestinationStart;

        if (destinationEnd.X > destinationSize.X)
            destinationStart.X -= destinationEnd.X - destinationSize.X;

        if (destinationEnd.Y > destinationSize.Y)
            destinationStart.Y -= destinationEnd.Y - destinationSize.Y;

        if (destinationStart != DestinationStart)
            DestinationStart = destinationStart;
    }

    partial void OnScalingChanged(float value)
    {
        UpdateScaling();
        RemapRectanglesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Clamps <see cref="Scaling"/> so the destination rectangle never leaves the destination image.
    /// </summary>
    public void UpdateScaling()
    {
        if (DestinationTexture is null)
            return;

        Vector2 destEnd = DestinationStart + Vector2.Abs(SourceEnd - SourceStart) * Scaling;
        Vector2 destSize = DestinationTexture.Image.Size;

        if (destEnd.X > destSize.X || destEnd.Y > destSize.Y)
        {
            Vector2 areaSize = Vector2.Abs(SourceEnd - SourceStart);

            if (areaSize.X <= 0 || areaSize.Y <= 0)
                return;

            float maxFactor = (float)Math.Floor(Math.Min(
                (destSize.X - DestinationStart.X) / areaSize.X,
                (destSize.Y - DestinationStart.Y) / areaSize.Y));

            if (maxFactor < 1)
                maxFactor = 1;

            Scaling = maxFactor; // re-enters OnScalingChanged; will hit the normal branch below
            return;
        }
    }

    public void NotifyRemapRectanglesChanged()
        => RemapRectanglesChanged?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ApplyRemap()
    {
        if (SourceTexture is null || DestinationTexture is null)
        {
            UserDialogs.Show(_localizationService["MissingTextureMessage"], _localizationService["MissingTextureTitle"], icon: MessageBoxIcon.Warning);
            return;
        }

        if (RemapAnimTextures && !_undo.EnsureNoResourceChangePending())
            return;

        Level level = _session.Level;
        var remap = new TextureAreaRemap(
            SourceTexture,
            new Rectangle2(SourceStart, SourceEnd),
            UntextureCompletely ? null : DestinationTexture,
            DestinationStart,
            Scaling);

        IEnumerable<Room> relevantRooms = RestrictToSelectedRooms
            ? _selection.Rooms
            : _session.Level.ExistingRooms;

        var undoList = new List<UndoRedoInstance>();
        int roomTextureCount = 0;

        foreach (Room room in relevantRooms)
        {
            if (remap.CountIn(room) == 0)
                continue;

            undoList.Add(new GeometryUndoInstance(_undo, room));
            roomTextureCount += remap.ApplyTo(room);
        }

        int animTextureCount = RemapAnimTextures ? level.Settings.AnimatedTextureSets.Sum(set => set.Frames.Count(remap.Matches)) : 0;

        // The remapped frames are part of the same undo step as the rooms.
        if (animTextureCount > 0)
        {
            var replacement = level.Settings.Clone();

            remap.ApplyTo(replacement.AnimatedTextureSets);
            _undo.UpdateLevelSettingsWithUndo(replacement, [.. undoList]);
        }
        else if (undoList.Count > 0)
        {
            _undo.Push(undoList);
        }

        Parallel.ForEach(relevantRooms, room => room.Rebuild(_modes.ShouldRelight(), _settings.Get(ViewportSettings.HighQualityLightPreview)));

        foreach (Room room in relevantRooms)
            _document.AnnounceRoomTextureChange(room);

        StatusText = RemapAnimTextures
            ? _localizationService.Format("StatusWithAnims", roomTextureCount, animTextureCount)
            : _localizationService.Format("StatusRoomsOnly", roomTextureCount);
    }

    [RelayCommand]
    private void Close()
    {
        RequestClose(false);
    }
}
