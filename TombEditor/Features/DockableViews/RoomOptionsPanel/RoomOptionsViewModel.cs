#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Commands;
using TombEditor.Rooms;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.DockableViews.RoomOptionsPanel;

public partial class RoomOptionsViewModel : ObservableObject
{
    private readonly record struct UnsupportedRoomTypeWarningKey(Room Room, RoomType Type, TRVersion.Game Version);

    private static readonly IReadOnlyList<string> BaseRoomTypeKeys =
    [
        "RoomTypeNormal",
        "RoomTypeWater"
    ];

    private static readonly IReadOnlyList<string> ExtendedRoomTypeKeys =
    [
        .. BaseRoomTypeKeys,
        "RoomTypeQuicksand"
    ];

    private static readonly IReadOnlyList<string> PortalShadeKeys =
    [
        "PortalShadeDefault",
        "PortalShadeSmooth",
        "PortalShadeSharp"
    ];

    private static readonly IReadOnlyList<string> DefaultEffectKeys =
    [
        "EffectNone",
        "EffectDefault",
        "EffectReflection",
        "EffectGlow",
        "EffectMove",
        "EffectGlowAndMove",
        "EffectMist"
    ];

    private static readonly IReadOnlyList<string> TR2EffectKeys =
    [
        "EffectNone",
        "EffectDefault",
        "EffectReflection",
        "EffectGlow",
        "EffectFlicker",
        "EffectSunset",
        "EffectMist"
    ];

    private static readonly IReadOnlyList<string> ReverbTypeKeys =
    [
        "ReverbNone",
        "ReverbSmall",
        "ReverbMedium",
        "ReverbLarge",
        "ReverbPipe"
    ];

    private static readonly IReadOnlyList<string> ExtraReverbTypeKeys =
    [
        "ReverbNone",
        "ReverbDefault",
        "ReverbGeneric",
        "ReverbPaddedCell",
        "ReverbRoom",
        "ReverbBathroom",
        "ReverbLivingRoom",
        "ReverbStoneRoom",
        "ReverbAuditorium",
        "ReverbConcertHall",
        "ReverbCave",
        "ReverbArena",
        "ReverbHangar",
        "ReverbCarpetedHallway",
        "ReverbHallway",
        "ReverbStoneCorridor",
        "ReverbAlley",
        "ReverbForest",
        "ReverbCity",
        "ReverbMountains",
        "ReverbQuarry",
        "ReverbPlain",
        "ReverbParkingLot",
        "ReverbSewerPipe",
        "ReverbUnderwater",
        "ReverbSmallRoom",
        "ReverbMediumRoom",
        "ReverbLargeRoom",
        "ReverbMediumHall",
        "ReverbLargeHall",
        "ReverbPlate"
    ];

    private readonly Editor _editor;
    private readonly ILocalizationService _localizationService;

    private readonly CommandArgs _commandArgs;
    private UnsupportedRoomTypeWarningKey? _lastUnsupportedRoomTypeWarning;

    // A box whose entries are replaced writes that it lost its entry and reads its selection again at once. An answer to that read would arrive in the middle of the change of the box, which then
    // knows the entry but not its place, shows nothing and does not notice the same answer later. So nothing is selected until the entries are there.
    private bool _isReplacingEntries;

    private IReadOnlyList<RoomListItem> _rooms = [];

    /// <summary>Gets every slot of the level, the empty ones included, in the order of the slots.</summary>
    public IReadOnlyList<RoomListItem> Rooms => _rooms;

    private IReadOnlyList<string> _roomTypes = [];
    public IReadOnlyList<string> RoomTypes => _roomTypes;

    private IReadOnlyList<string> _reverbValues = [];
    public IReadOnlyList<string> ReverbValues => _reverbValues;

    private IReadOnlyList<string> _effects = [];
    public IReadOnlyList<string> Effects => _effects;

    private IReadOnlyList<string> _portalShades = [];
    public IReadOnlyList<string> PortalShades => _portalShades;

    // The text in the tags box, and the room whose tags the current input changed already.
    private string? _typedTags;
    private Room? _tagInputRoom;
    private bool _isApplyingTags;

    private IReadOnlyList<string> _tagsAutoCompleteData = [];
    public IReadOnlyList<string> TagsAutoCompleteData => _tagsAutoCompleteData;

    /// <summary>
    /// Gets or sets the item of the selected room. Setting the item of an empty slot makes a room there, so only a choice of the user may set it: what the list box writes while its
    /// items are being replaced is ignored.
    /// </summary>
    public RoomListItem? SelectedRoom
    {
        get
        {
            if (_isReplacingEntries)
                return null;

            int slot = Array.IndexOf(_editor.Level.Rooms, _editor.SelectedRoom);

            return slot >= 0 && slot < _rooms.Count ? _rooms[slot] : null;
        }
        set
        {
            if (_isReplacingEntries || value is null || value.Slot >= _editor.Level.Rooms.Length)
                return;

            var selectedRoom = _editor.Level.Rooms[value.Slot];

            if (selectedRoom is null)
            {
                _editor.Service<NewRooms>().Make(value.Slot);
                return;
            }

            if (selectedRoom == _editor.SelectedRoom)
                return;

            _editor.SelectRoom(selectedRoom);
        }
    }

    /// <summary>
    /// Gets or sets the tags of the selected room, separated by spaces. The tags follow every letter; the text stays as it was typed, spaces included, as long as it means the tags of the room.
    /// </summary>
    public string Tags
    {
        get
        {
            List<string> tags = _editor.SelectedRoom.Properties.Tags;

            return _typedTags is { } typed && RoomTags.Parse(typed).SequenceEqual(tags) ? typed : string.Join(' ', tags);
        }
        set => UpdateTags(value);
    }

    public bool Skybox
    {
        get => _editor.SelectedRoom.Properties.FlagHorizon;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagHorizon,
            static (properties, newValue) => properties.FlagHorizon = newValue,
            value);
    }

    public bool Wind
    {
        get => _editor.SelectedRoom.Properties.FlagOutside;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagOutside,
            static (properties, newValue) => properties.FlagOutside = newValue,
            value);
    }

    public bool Damage
    {
        get => _editor.SelectedRoom.Properties.FlagDamage;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagDamage,
            static (properties, newValue) => properties.FlagDamage = newValue,
            value);
    }

    public bool Cold
    {
        get => _editor.SelectedRoom.Properties.FlagCold;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagCold,
            static (properties, newValue) => properties.FlagCold = newValue,
            value);
    }

    public bool NoPathfinding
    {
        get => _editor.SelectedRoom.Properties.FlagExcludeFromPathFinding;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagExcludeFromPathFinding,
            static (properties, newValue) => properties.FlagExcludeFromPathFinding = newValue,
            value);
    }

    public bool NoLensflare
    {
        get => _editor.SelectedRoom.Properties.FlagNoLensflare;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagNoLensflare,
            static (properties, newValue) => properties.FlagNoLensflare = newValue,
            value);
    }

    public bool NoCaustics
    {
        get => _editor.SelectedRoom.Properties.FlagNoCaustics;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagNoCaustics,
            static (properties, newValue) => properties.FlagNoCaustics = newValue,
            value);
    }

    public int SelectedRoomType
    {
        get
        {
            if (_isReplacingEntries)
                return -1;

            int roomType = GetSelectedRoomTypeIndex();

            if (roomType == -1)
                WarnUnsupportedSelectedRoomType();
            else
                _lastUnsupportedRoomTypeWarning = null;

            return roomType;
        }
        set
        {
            if (_isReplacingEntries || value < 0 || value >= _roomTypes.Count)
                return;

            var (newType, newStrength) = value switch
            {
                0 => (RoomType.Normal, (byte)0),
                1 => (RoomType.Water, (byte)0),
                2 => (RoomType.Quicksand, (byte)0),
                <= 6 => (RoomType.Rain, (byte)(value - 3)),
                _ => (RoomType.Snow, (byte)(value - 7))
            };

            UpdateSelectedRoomType(newType, newStrength);
        }
    }

    public int SelectedFlipMap
    {
        get
        {
            if (_isReplacingEntries)
                return -1;

            var room = _editor.SelectedRoom;

            if (!room.Alternated)
                return 0;

            return room.AlternateGroup == _keptFlipMap ? FlipMaps.Count - 1 : room.AlternateGroup + 1;
        }
        set
        {
            if (_isReplacingEntries)
                return;

            var room = _editor.SelectedRoom;

            if (value < 0 || value >= FlipMaps.Count)
            {
                // Restore the current selection when the combo box temporarily reports no valid item.
                EditorEventRaised(new Editor.RoomPropertiesChangedEvent { Room = room });
                return;
            }

            short alternateGroupIndex = _keptFlipMap is { } kept && value == FlipMaps.Count - 1 ? kept : (short)(value - 1);

            if (room.Alternated)
            {
                if (alternateGroupIndex == -1)
                {
                    // Delete flipped room.
                    RoomInteractiveCommands.DeleteFlipRoom(_editor, room, _commandArgs.Window);
                }
                else if (room.AlternateOpposite is { } alternateOpposite &&
                    room.AlternateGroup != alternateGroupIndex &&
                    alternateOpposite.AlternateGroup != alternateGroupIndex)
                {
                    // Change flipped map number.
                    _editor.UndoManager.PushAlternateGroupChanged(room, alternateOpposite);

                    room.AlternateGroup = alternateGroupIndex;
                    alternateOpposite.AlternateGroup = alternateGroupIndex;

                    _editor.RoomPropertiesChange(room);
                    _editor.RoomPropertiesChange(alternateOpposite);
                }
            }
            else if (alternateGroupIndex != -1)
            {
                // Create a new flipped room.
                _editor.Service<FlipRooms>().Make(room, alternateGroupIndex);
            }

            // Update combo box even if nothing changed internally to correct invalid user input.
            EditorEventRaised(new Editor.RoomPropertiesChangedEvent { Room = room });
        }
    }

    public int SelectedReverb
    {
        get => !_isReplacingEntries && _editor.SelectedRoom.Properties.Reverberation < ReverbValues.Count
            ? _editor.SelectedRoom.Properties.Reverberation
            : -1;
        set
        {
            if (_isReplacingEntries || value < 0 || value >= ReverbValues.Count)
                return;

            UpdateSelectedRoomProperty(
                static properties => properties.Reverberation,
                static (properties, newValue) => properties.Reverberation = newValue,
                (byte)value);
        }
    }

    public string? ReverbTooltip => _editor.Level.Settings.GameEnableExtraReverbPresets &&
        SelectedReverb > 0 &&
        SelectedReverb < ReverbValues.Count
            ? ReverbValues[SelectedReverb]
            : null;

    public int SelectedPortalShade
    {
        get => _isReplacingEntries ? -1 : (int)_editor.SelectedRoom.Properties.LightInterpolationMode;
        set
        {
            if (_isReplacingEntries || value is < 0 or > byte.MaxValue || !Enum.IsDefined((RoomLightInterpolationMode)value))
                return;

            UpdateSelectedRoomProperty(
                static properties => properties.LightInterpolationMode,
                static (properties, newValue) => properties.LightInterpolationMode = newValue,
                (RoomLightInterpolationMode)value);
        }
    }

    public int SelectedEffect
    {
        get => _isReplacingEntries ? -1 : (int)_editor.SelectedRoom.Properties.LightEffect;
        set
        {
            if (_isReplacingEntries || value is < 0 or > byte.MaxValue || !Enum.IsDefined((RoomLightEffect)value))
                return;

            UpdateSelectedRoomProperty(
                static properties => properties.LightEffect,
                static (properties, newValue) => properties.LightEffect = newValue,
                (RoomLightEffect)value);
        }
    }

    public byte EffectStrength
    {
        get => _editor.SelectedRoom.Properties.LightEffectStrength;
        set => UpdateSelectedRoomProperty(
            static properties => properties.LightEffectStrength,
            static (properties, newValue) => properties.LightEffectStrength = newValue,
            value);
    }

    public bool Hidden => _editor.SelectedRoom.Properties.Hidden;

    public Color AmbientLightColor => (_editor.SelectedRoom.Properties.AmbientLight * 0.5f).ToWPFColor();

    [ObservableProperty] private bool supportsHorizon;
    [ObservableProperty] private bool supportsFlagOutside;
    [ObservableProperty] private bool supportsFlagCold;
    [ObservableProperty] private bool supportsFlagDamage;
    [ObservableProperty] private bool supportsNoLensflare;
    [ObservableProperty] private bool supportsNoCaustics;
    [ObservableProperty] private bool supportsReverb;
    [ObservableProperty] private bool supportsLightEffect;
    [ObservableProperty] private bool supportsLightEffectStrength;
    [ObservableProperty] private bool canLockRoom = true;

    [ObservableProperty] private bool locked;

    public ICommand EditRoomNameCommand { get; }
    public ICommand AddNewRoomCommand { get; }
    public ICommand DuplicateRoomCommand { get; }
    public ICommand DeleteRoomsCommand { get; }
    public ICommand CropRoomCommand { get; }
    public ICommand MoveRoomUpCommand { get; }
    public ICommand SplitRoomCommand { get; }
    public ICommand MoveRoomDownCommand { get; }
    public ICommand SelectPreviousRoomCommand { get; }
    public ICommand LockRoomCommand { get; }
    public ICommand HideRoomCommand { get; }
    public ICommand EditAmbientLightCommand { get; }

    // A flip map that the panel does not offer for the engine, which the selected room has from another one. It stands behind the others, so that the box is not empty.
    private short? _keptFlipMap;

    private IReadOnlyList<string> _flipMaps = [];
    public IReadOnlyList<string> FlipMaps => _flipMaps;

    /// <summary>Gets the reason why there is one flip map only, or <see langword="null"/> in an engine with several.</summary>
    public string? FlipMapsTooltip
        => _editor.Level.Settings.Engine is { Rooms.MaxFlipGroupInRoomPanel: 0 } engine ? _localizationService.Format("FlipmapOnlyOneTooltip", engine.Name) : null;

    public RoomOptionsViewModel(Editor editor, ILocalizationService? localizationService = null)
    {
        _editor = editor;
        _editor.EditorEventRaised += EditorEventRaised;

        _localizationService = ServiceLocator.ResolveService(localizationService)
            .WithKeysFor(this);

        RefreshVersionSpecificState();
        RefreshRooms();
        RefreshTagsAutoCompleteData();
        RefreshSelectedRoomLockState();
        RepopulateFlipMaps();

        _commandArgs = new CommandArgs(WPFUtils.GetWindowOwner(), _editor);

        EditRoomNameCommand = HostedCommands.GetCommand("EditRoomName", _editor);
        AddNewRoomCommand = HostedCommands.GetCommand("AddNewRoom", _editor);
        DuplicateRoomCommand = HostedCommands.GetCommand("DuplicateRoom", _editor);
        DeleteRoomsCommand = HostedCommands.GetCommand("DeleteRooms", _editor);
        CropRoomCommand = HostedCommands.GetCommand("CropRoom", _editor);
        MoveRoomUpCommand = HostedCommands.GetCommand("MoveRoomUp", _editor);
        SplitRoomCommand = HostedCommands.GetCommand("SplitRoom", _editor);
        MoveRoomDownCommand = HostedCommands.GetCommand("MoveRoomDown", _editor);
        SelectPreviousRoomCommand = HostedCommands.GetCommand("SelectPreviousRoom", _editor);
        LockRoomCommand = HostedCommands.GetCommand("LockRoom", _editor);
        HideRoomCommand = HostedCommands.GetCommand("HideRoom", _editor);
        EditAmbientLightCommand = HostedCommands.GetCommand("EditAmbientLight", _editor);
    }

    public void Cleanup()
        => _editor.EditorEventRaised -= EditorEventRaised;

    /// <summary>Ends an input into the tags, so the next change of the tags is an undo step of its own.</summary>
    public void EndTagInput()
        => _tagInputRoom = null;

    // The order of the options is the order of the indexes of SelectedRoomType: normal, water, quicksand, then the strengths of rain and of snow.
    private IReadOnlyList<string> BuildRoomTypeOptions(IReadOnlyList<RoomType> types)
    {
        if (types.Contains(RoomType.Rain))
        {
            int strengths = RoomRules.MaxWeatherStrength + 1;

            return
            [
                .. LocalizeKeys(ExtendedRoomTypeKeys),
                .. BuildIndexedLabels("RoomTypeRain", strengths),
                .. BuildIndexedLabels("RoomTypeSnow", strengths)
            ];
        }

        return LocalizeKeys(types.Contains(RoomType.Quicksand) ? ExtendedRoomTypeKeys : BaseRoomTypeKeys);
    }

    private IReadOnlyList<string> BuildIndexedLabels(string key, int count)
        => [.. Enumerable.Range(1, count).Select(index => _localizationService.Format(key, index))];

    private int GetSelectedRoomTypeIndex()
    {
        var room = _editor.SelectedRoom;

        // Map room types to UI indices while hiding engine-specific unsupported values.
        // TombEngine expects rain and snow to be configured through triggers or script.
        if (!_editor.Level.Settings.Engine.Rooms.Types.Contains(room.Properties.Type))
            return -1;

        return room.Properties.Type switch
        {
            RoomType.Normal => 0,
            RoomType.Water => 1,
            RoomType.Quicksand => 2,
            RoomType.Rain => 3 + room.Properties.TypeStrength,
            RoomType.Snow => 7 + room.Properties.TypeStrength,
            _ => -1
        };
    }

    private void NotifySelectedRoomPropertiesChanged()
    {
        OnPropertyChanged(nameof(Tags));
        OnPropertyChanged(nameof(Skybox));
        OnPropertyChanged(nameof(Wind));
        OnPropertyChanged(nameof(Damage));
        OnPropertyChanged(nameof(Cold));
        OnPropertyChanged(nameof(NoPathfinding));
        OnPropertyChanged(nameof(NoLensflare));
        OnPropertyChanged(nameof(NoCaustics));
        OnPropertyChanged(nameof(SelectedRoomType));
        OnPropertyChanged(nameof(SelectedFlipMap));
        OnPropertyChanged(nameof(SelectedReverb));
        OnPropertyChanged(nameof(ReverbTooltip));
        OnPropertyChanged(nameof(SelectedPortalShade));
        OnPropertyChanged(nameof(SelectedEffect));
        OnPropertyChanged(nameof(EffectStrength));
        OnPropertyChanged(nameof(Hidden));
        OnPropertyChanged(nameof(AmbientLightColor));
    }

    private void RefreshRooms()
        => _rooms = [.. _editor.Level.Rooms.Select((room, index) => new RoomListItem(index, $"{index}: {room?.Name ?? _localizationService["EmptyRoom"]}", room is null))];

    private void RefreshSelectedRoomLockState()
    {
        var room = _editor.SelectedRoom;

        if (room.AlternateBaseRoom is { } alternateBaseRoom)
        {
            CanLockRoom = false;
            Locked = alternateBaseRoom.Properties.Locked;
            return;
        }

        CanLockRoom = true;
        Locked = room.Properties.Locked;
    }

    // The tags of the selected room are in the box already, among them the beginning of the word that is being typed.
    private void RefreshTagsAutoCompleteData()
    {
        _tagsAutoCompleteData = [.. _editor.Level.Rooms
            .Where(room => room?.ExistsInLevel == true && room != _editor.SelectedRoom)
            .SelectMany(room => room.Properties.Tags)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(tag => tag, StringComparer.Ordinal)];
    }

    private void RefreshVersionSpecificState()
    {
        LevelSettings settings = _editor.Level.Settings;
        RoomRules rules = settings.Engine.Rooms;

        SupportsHorizon = rules.HasSkyAndOutsideInRoomPanel;
        SupportsFlagOutside = rules.HasSkyAndOutsideInRoomPanel;
        SupportsFlagCold = rules.HasCold;
        SupportsFlagDamage = rules.HasDamage;
        SupportsNoLensflare = rules.HasLensFlareSwitch;
        SupportsNoCaustics = rules.HasCausticsSwitch;
        SupportsReverb = rules.HasReverb;
        SupportsLightEffect = rules.HasLightEffect;
        SupportsLightEffectStrength = rules.HasLightEffect;

        _roomTypes = BuildRoomTypeOptions(rules.Types);
        _reverbValues = BuildReverbValues(settings);
        _effects = LocalizeKeys(settings.Engine.Rooms.HasFlickerAndSunset ? TR2EffectKeys : DefaultEffectKeys);
        _portalShades = LocalizeKeys(PortalShadeKeys);
    }

    private IReadOnlyList<string> BuildReverbValues(LevelSettings settings)
    {
        if (settings.Engine.Rooms.ReverbCount(settings) == ReverbTypeKeys.Count)
            return LocalizeKeys(settings.Engine.Rooms.PlaysPipeAsLarge ? [.. ReverbTypeKeys.SkipLast(1), "ReverbPipeAsLarge"] : ReverbTypeKeys);

        IReadOnlyList<string> localizedExtraReverbs = LocalizeKeys(ExtraReverbTypeKeys);
        int customPresetCount = StringEnums.ExtraReverberationTypes.Count - ExtraReverbTypeKeys.Count;

        if (customPresetCount <= 0)
            return localizedExtraReverbs;

        return
        [
            .. localizedExtraReverbs,
            .. Enumerable.Range(1, customPresetCount)
                .Select(index => _localizationService.Format("ReverbCustom", index))
        ];
    }

    private IReadOnlyList<string> LocalizeKeys(IReadOnlyList<string> keys)
        => [.. keys.Select(key => _localizationService[key])];

    private short? FindKeptFlipMap()
        => _editor.SelectedRoom is { Alternated: true } room && room.AlternateGroup > _editor.Level.Settings.Engine.Rooms.MaxFlipGroupInRoomPanel ? room.AlternateGroup : null;

    private void RepopulateFlipMaps()
    {
        int flipmapCount = _editor.Level.Settings.Engine.Rooms.MaxFlipGroupInRoomPanel + 1;

        _keptFlipMap = FindKeptFlipMap();

        _flipMaps =
        [
            _localizationService["FlipmapNone"],
            .. Enumerable.Range(0, flipmapCount).Select(static i => i.ToString())
        ];

        if (_keptFlipMap is { } kept)
            _flipMaps = [.. _flipMaps, kept.ToString()];

        ShowEntries(nameof(FlipMaps));
        OnPropertyChanged(nameof(FlipMapsTooltip));
        OnPropertyChanged(nameof(SelectedFlipMap));
    }

    private void UpdateSelectedRoomType(RoomType newType, byte newStrength)
    {
        var room = _editor.SelectedRoom;

        if (room.Properties.Type == newType && room.Properties.TypeStrength == newStrength)
            return;

        _editor.UndoManager.PushRoomPropertiesChanged(room);

        room.Properties.Type = newType;
        room.Properties.TypeStrength = newStrength;

        _editor.RoomPropertiesChange(room);
    }

    private void UpdateTags(string? value)
    {
        // The box gives its text also when it loses the focus. Text that nobody changed must not rewrite tags that hold capitals.
        if (value == Tags)
            return;

        var room = _editor.SelectedRoom;

        _typedTags = value ?? string.Empty;

        List<string> newTags = RoomTags.Parse(_typedTags);

        if (room.Properties.Tags.SequenceEqual(newTags))
            return;

        // The letters of one input are one undo step.
        if (_tagInputRoom != room)
            _editor.UndoManager.PushRoomPropertiesChanged(room);

        room.Properties.Tags = newTags;
        _isApplyingTags = true;

        try
        {
            _editor.RoomPropertiesChange(room);
        }
        finally
        {
            _isApplyingTags = false;
        }

        _tagInputRoom = room;
    }

    private void UpdateSelectedRoomProperty<T>(Func<RoomProperties, T> getter, Action<RoomProperties, T> setter, T value)
    {
        var room = _editor.SelectedRoom;

        if (EqualityComparer<T>.Default.Equals(getter(room.Properties), value))
            return;

        _editor.UndoManager.PushRoomPropertiesChanged(room);

        setter(room.Properties, value);
        _editor.RoomPropertiesChange(room);
    }

    private void WarnUnsupportedSelectedRoomType()
    {
        var room = _editor.SelectedRoom;
        var warningKey = new UnsupportedRoomTypeWarningKey(room, room.Properties.Type, _editor.Level.Settings.GameVersion);

        if (_lastUnsupportedRoomTypeWarning == warningKey)
            return;

        _lastUnsupportedRoomTypeWarning = warningKey;
        _editor.SendMessage(_localizationService["UnsupportedRoomTypeMessage"], PopupType.Warning);
    }

    // Gives the boxes the entries of the lists. The selection of each box has to be announced after it.
    private void ShowEntries(params string[] lists)
    {
        _isReplacingEntries = true;

        try
        {
            foreach (string list in lists)
                OnPropertyChanged(list);
        }
        finally
        {
            _isReplacingEntries = false;
        }
    }

    private void EditorEventRaised(IEditorEvent obj)
    {
        bool isSelectedRoomPropertyChanged = _editor.IsSelectedRoomEvent(obj as Editor.RoomPropertiesChangedEvent);

        if (obj is Editor.SelectedRoomChangedEvent or Editor.LevelChangedEvent)
            _typedTags = null;

        // Another room, or another change of the properties such as an undo, ends the input into the tags.
        if (obj is Editor.SelectedRoomChangedEvent or Editor.LevelChangedEvent || isSelectedRoomPropertyChanged && !_isApplyingTags)
            EndTagInput();

        // Disable version-specific controls.
        if (obj is Editor.InitEvent or Editor.GameVersionChangedEvent or Editor.LevelChangedEvent)
        {
            RefreshVersionSpecificState();
            ShowEntries(nameof(RoomTypes), nameof(ReverbValues), nameof(Effects), nameof(PortalShades));
            RepopulateFlipMaps();
        }

        // Update the room list.
        if (obj is Editor.InitEvent or Editor.LevelChangedEvent or Editor.RoomListChangedEvent)
        {
            RefreshRooms();
            ShowEntries(nameof(Rooms));
            OnPropertyChanged(nameof(SelectedRoom));
        }

        // Update tag list.
        if (obj is Editor.InitEvent or Editor.LevelChangedEvent or Editor.RoomListChangedEvent or Editor.SelectedRoomChangedEvent ||
            isSelectedRoomPropertyChanged)
        {
            RefreshTagsAutoCompleteData();
            OnPropertyChanged(nameof(TagsAutoCompleteData));
        }

        // Update all room property controls.
        if (obj is Editor.InitEvent or Editor.SelectedRoomChangedEvent or Editor.LevelChangedEvent or Editor.GameVersionChangedEvent ||
            isSelectedRoomPropertyChanged)
        {
            if (obj is Editor.SelectedRoomChangedEvent)
                OnPropertyChanged(nameof(SelectedRoom));

            if (_keptFlipMap != FindKeptFlipMap())
                RepopulateFlipMaps();

            NotifySelectedRoomPropertiesChanged();
            RefreshSelectedRoomLockState();
        }
    }
}
