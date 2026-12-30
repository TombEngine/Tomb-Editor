#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.DockableViews.RoomOptionsPanel;

internal partial class RoomOptionsViewModel : ObservableObject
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

    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<RoomOptionEdits> _edits;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localizationService;

    // The window that asks before a flip room is deleted.
    private readonly IWindowOwner _owner = WPFUtils.GetWindowOwner();

    private UnsupportedRoomTypeWarningKey? _lastUnsupportedRoomTypeWarning;

    private Level Level => (_sessions.Current ?? throw new InvalidOperationException("The room options need an open level.")).Level;

    // Every level has a room, and one is always selected.
    private Room Room => _selection.Value.Room!;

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

            int slot = Array.IndexOf(Level.Rooms, Room);

            return slot >= 0 && slot < _rooms.Count ? _rooms[slot] : null;
        }
        set
        {
            if (_isReplacingEntries || value is null || value.Slot >= Level.Rooms.Length)
                return;

            var selectedRoom = Level.Rooms[value.Slot];

            if (selectedRoom is null)
            {
                _edits.Value.MakeRoom(value.Slot);
                return;
            }

            if (selectedRoom == Room)
                return;

            _edits.Value.Select(selectedRoom);
        }
    }

    /// <summary>
    /// Gets or sets the tags of the selected room, separated by spaces. The tags follow every letter; the text stays as it was typed, spaces included, as long as it means the tags of the room.
    /// </summary>
    public string Tags
    {
        get
        {
            List<string> tags = Room.Properties.Tags;

            return _typedTags is { } typed && RoomTags.Parse(typed).SequenceEqual(tags) ? typed : string.Join(' ', tags);
        }
        set => UpdateTags(value);
    }

    public bool Skybox
    {
        get => Room.Properties.FlagHorizon;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagHorizon,
            static (properties, newValue) => properties.FlagHorizon = newValue,
            value);
    }

    public bool Wind
    {
        get => Room.Properties.FlagOutside;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagOutside,
            static (properties, newValue) => properties.FlagOutside = newValue,
            value);
    }

    public bool Damage
    {
        get => Room.Properties.FlagDamage;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagDamage,
            static (properties, newValue) => properties.FlagDamage = newValue,
            value);
    }

    public bool Cold
    {
        get => Room.Properties.FlagCold;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagCold,
            static (properties, newValue) => properties.FlagCold = newValue,
            value);
    }

    public bool NoPathfinding
    {
        get => Room.Properties.FlagExcludeFromPathFinding;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagExcludeFromPathFinding,
            static (properties, newValue) => properties.FlagExcludeFromPathFinding = newValue,
            value);
    }

    public bool NoLensflare
    {
        get => Room.Properties.FlagNoLensflare;
        set => UpdateSelectedRoomProperty(
            static properties => properties.FlagNoLensflare,
            static (properties, newValue) => properties.FlagNoLensflare = newValue,
            value);
    }

    public bool NoCaustics
    {
        get => Room.Properties.FlagNoCaustics;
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

            _edits.Value.SetType(Room, newType, newStrength);
        }
    }

    public int SelectedFlipMap
    {
        get
        {
            if (_isReplacingEntries)
                return -1;

            var room = Room;

            if (!room.Alternated)
                return 0;

            return room.AlternateGroup == _keptFlipMap ? FlipMaps.Count - 1 : room.AlternateGroup + 1;
        }
        set
        {
            if (_isReplacingEntries)
                return;

            var room = Room;

            if (value < 0 || value >= FlipMaps.Count)
            {
                // Restore the current selection when the combo box temporarily reports no valid item.
                OnRoomPropertiesChanged(room);
                return;
            }

            short alternateGroupIndex = _keptFlipMap is { } kept && value == FlipMaps.Count - 1 ? kept : (short)(value - 1);

            _edits.Value.SetFlipMap(room, alternateGroupIndex, _owner);

            // Update combo box even if nothing changed internally to correct invalid user input.
            OnRoomPropertiesChanged(room);
        }
    }

    public int SelectedReverb
    {
        get => !_isReplacingEntries && Room.Properties.Reverberation < ReverbValues.Count
            ? Room.Properties.Reverberation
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

    /// <summary>Gets the name of an extra reverb, which can be longer than the box, and a note where the game does not simply play it, or <see langword="null"/>.</summary>
    public string? ReverbTooltip
    {
        get
        {
            string? name = Level.Settings.GameEnableExtraReverbPresets && SelectedReverb > 0 && SelectedReverb < ReverbValues.Count ? ReverbValues[SelectedReverb] : null;
            EngineSpec engine = Level.Settings.Engine;

            string? note = engine.Rooms.HasReverb ? engine.Rooms.Reverb switch
            {
                ReverbSupport.NotInOriginal => _localizationService.Format("ReverbNotInOriginalTooltip", engine.Name),
                ReverbSupport.WithPatch => _localizationService.Format("ReverbNeedsPatchTooltip", engine.Name),
                _ => null
            } : null;

            return name is not null && note is not null ? $"{name}\n{note}" : name ?? note;
        }
    }

    /// <summary>Gets what rain and snow need besides the type of the room, or <see langword="null"/> in an engine without such rooms.</summary>
    public string? RoomTypeTooltip => Rules.Types.Contains(RoomType.Rain) ? _localizationService["WeatherNeedsScriptTooltip"] : null;

    /// <summary>Gets what the light effect is, or that the original game shows nothing of it.</summary>
    public string EffectTooltip => Rules.IgnoresLightEffect
        ? _localizationService.Format("EffectIgnoredTooltip", Level.Settings.Engine.Name)
        : _localizationService["EffectTooltip"];

    public int SelectedPortalShade
    {
        get => _isReplacingEntries ? -1 : (int)Room.Properties.LightInterpolationMode;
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
        get => _isReplacingEntries ? -1 : (int)Room.Properties.LightEffect;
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
        get => Room.Properties.LightEffectStrength;
        set => UpdateSelectedRoomProperty(
            static properties => properties.LightEffectStrength,
            static (properties, newValue) => properties.LightEffectStrength = newValue,
            value);
    }

    public bool Hidden => Room.Properties.Hidden;

    public Color AmbientLightColor => Room.Properties.AmbientLight.ToShownColor().ToWPFColor();

    /// <summary>Gets what the rooms of the engine of the level can have.</summary>
    public RoomRules Rules => Level.Settings.Engine.Rooms;

    // A room can have a flag from another engine. It can still be taken off, but not be set again.
    public bool CanChangeSkybox => Rules.HasSkyAndOutside || Skybox;
    public bool CanChangeWind => Rules.HasSkyAndOutside || Wind;
    public bool CanChangeDamage => Rules.HasDamage || Damage;
    public bool CanChangeCold => Rules.HasCold || Cold;
    public bool CanChangeNoLensflare => Rules.HasLensFlareSwitch || NoLensflare;
    public bool CanChangeNoCaustics => Rules.HasCausticsSwitch || NoCaustics;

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
        => Level.Settings.Engine is { Rooms.MaxFlipGroupInRoomPanel: 0 } engine ? _localizationService.Format("FlipmapOnlyOneTooltip", engine.Name) : null;

    /// <summary>Initializes a new instance of the <see cref="RoomOptionsViewModel"/> class, which shows the options of the selected room until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="edits">What the panel changes in the level.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="localizationService">Gives the texts.</param>
    /// <param name="actions">Gives the commands.</param>
    public RoomOptionsViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<RoomOptionEdits> edits,
        INotificationService notifications,
        ILocalizationService localizationService,
        IPanelActions actions)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _edits = edits;
        _notifications = notifications;
        _localizationService = localizationService.WithKeysFor(this);

        messages.For(this)
            .On<LevelOpenedMessage>(static (panel, _) => panel.OnLevelOpened())
            .On<GameVersionChangedMessage>(static (panel, _) => panel.OnGameVersionChanged())
            .On<RoomListChangedMessage>(static (panel, _) => panel.OnRoomListChanged())
            .On<RoomSelectionChangedMessage>(static (panel, change) => panel.OnRoomSelectionChanged(change))
            .On<RoomPropertiesChangedMessage>(static (panel, change) => panel.OnRoomPropertiesChanged(change.Room));

        RefreshVersionSpecificState();
        RefreshRooms();
        RefreshTagsAutoCompleteData();
        RefreshSelectedRoomLockState();
        RepopulateFlipMaps();

        EditRoomNameCommand = actions.GetCommand("EditRoomName");
        AddNewRoomCommand = actions.GetCommand("AddNewRoom");
        DuplicateRoomCommand = actions.GetCommand("DuplicateRoom");
        DeleteRoomsCommand = actions.GetCommand("DeleteRooms");
        CropRoomCommand = actions.GetCommand("CropRoom");
        MoveRoomUpCommand = actions.GetCommand("MoveRoomUp");
        SplitRoomCommand = actions.GetCommand("SplitRoom");
        MoveRoomDownCommand = actions.GetCommand("MoveRoomDown");
        SelectPreviousRoomCommand = actions.GetCommand("SelectPreviousRoom");
        LockRoomCommand = actions.GetCommand("LockRoom");
        HideRoomCommand = actions.GetCommand("HideRoom");
        EditAmbientLightCommand = actions.GetCommand("EditAmbientLight");
    }

    public void Cleanup()
        => _messages.Stop(this);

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
        var room = Room;

        // Map room types to UI indices while hiding engine-specific unsupported values.
        // TombEngine expects rain and snow to be configured through triggers or script.
        if (!Level.Settings.Engine.Rooms.Types.Contains(room.Properties.Type))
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
        OnPropertyChanged(nameof(CanChangeSkybox));
        OnPropertyChanged(nameof(Wind));
        OnPropertyChanged(nameof(CanChangeWind));
        OnPropertyChanged(nameof(Damage));
        OnPropertyChanged(nameof(CanChangeDamage));
        OnPropertyChanged(nameof(Cold));
        OnPropertyChanged(nameof(CanChangeCold));
        OnPropertyChanged(nameof(NoPathfinding));
        OnPropertyChanged(nameof(NoLensflare));
        OnPropertyChanged(nameof(CanChangeNoLensflare));
        OnPropertyChanged(nameof(NoCaustics));
        OnPropertyChanged(nameof(CanChangeNoCaustics));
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
        => _rooms = [.. Level.Rooms.Select((room, index) => new RoomListItem(index, $"{index}: {room?.Name ?? _localizationService["EmptyRoom"]}", room is null))];

    private void RefreshSelectedRoomLockState()
    {
        var room = Room;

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
        _tagsAutoCompleteData = [.. Level.Rooms
            .Where(room => room?.ExistsInLevel == true && room != Room)
            .SelectMany(room => room.Properties.Tags)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(tag => tag, StringComparer.Ordinal)];
    }

    private void RefreshVersionSpecificState()
    {
        LevelSettings settings = Level.Settings;
        RoomRules rules = settings.Engine.Rooms;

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
        => Room is { Alternated: true } room && room.AlternateGroup > Level.Settings.Engine.Rooms.MaxFlipGroupInRoomPanel ? room.AlternateGroup : null;

    private void RepopulateFlipMaps()
    {
        int flipmapCount = Level.Settings.Engine.Rooms.MaxFlipGroupInRoomPanel + 1;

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

    private void UpdateTags(string? value)
    {
        // The box gives its text also when it loses the focus. Text that nobody changed must not rewrite tags that hold capitals.
        if (value == Tags)
            return;

        var room = Room;

        _typedTags = value ?? string.Empty;

        List<string> newTags = RoomTags.Parse(_typedTags);

        if (room.Properties.Tags.SequenceEqual(newTags))
            return;

        _isApplyingTags = true;

        try
        {
            // The letters of one input are one undo step.
            _edits.Value.SetTags(room, newTags, continuesInput: _tagInputRoom == room);
        }
        finally
        {
            _isApplyingTags = false;
        }

        _tagInputRoom = room;
    }

    private void UpdateSelectedRoomProperty<T>(Func<RoomProperties, T> getter, Action<RoomProperties, T> setter, T value)
        => _edits.Value.SetProperty(Room, getter, setter, value);

    private void WarnUnsupportedSelectedRoomType()
    {
        var room = Room;
        var warningKey = new UnsupportedRoomTypeWarningKey(room, room.Properties.Type, Level.Settings.GameVersion);

        if (_lastUnsupportedRoomTypeWarning == warningKey)
            return;

        _lastUnsupportedRoomTypeWarning = warningKey;
        _notifications.Notify(_localizationService["UnsupportedRoomTypeMessage"], PopupType.Warning);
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

    /// <summary>Announces everything that the panel shows. The panel calls it when it has its bindings, so each box selects its entry again after it got its entries.</summary>
    public void ShowLevel()
    {
        ShowRules();
        ShowRooms();
        ShowTagsToComplete();
        ShowSelectedRoom();
    }

    private void OnLevelOpened()
    {
        ForgetTagInput();
        ShowLevel();
    }

    private void OnGameVersionChanged()
    {
        ShowRules();
        ShowSelectedRoom();
    }

    private void OnRoomListChanged()
    {
        ShowRooms();
        ShowTagsToComplete();
    }

    private void OnRoomSelectionChanged(RoomSelectionChangedMessage change)
    {
        if (!change.IsOtherRoom)
            return;

        ForgetTagInput();
        ShowTagsToComplete();
        OnPropertyChanged(nameof(SelectedRoom));
        ShowSelectedRoom();
    }

    private void OnRoomPropertiesChanged(Room room)
    {
        if (room != Room)
            return;

        // A change of the properties that the panel did not make itself, such as an undo, ends the input into the tags.
        if (!_isApplyingTags)
            EndTagInput();

        ShowTagsToComplete();
        ShowSelectedRoom();
    }

    // Another room ends the input into the tags, and the text that was typed is not the one of its tags.
    private void ForgetTagInput()
    {
        _typedTags = null;
        EndTagInput();
    }

    // The options that the engine of the level has.
    private void ShowRules()
    {
        RefreshVersionSpecificState();
        ShowEntries(nameof(RoomTypes), nameof(ReverbValues), nameof(Effects), nameof(PortalShades));
        OnPropertyChanged(nameof(Rules));
        OnPropertyChanged(nameof(RoomTypeTooltip));
        OnPropertyChanged(nameof(EffectTooltip));
        RepopulateFlipMaps();
    }

    private void ShowRooms()
    {
        RefreshRooms();
        ShowEntries(nameof(Rooms));
        OnPropertyChanged(nameof(SelectedRoom));
    }

    private void ShowTagsToComplete()
    {
        RefreshTagsAutoCompleteData();
        OnPropertyChanged(nameof(TagsAutoCompleteData));
    }

    private void ShowSelectedRoom()
    {
        if (_keptFlipMap != FindKeptFlipMap())
            RepopulateFlipMaps();

        NotifySelectedRoomPropertiesChanged();
        RefreshSelectedRoomLockState();
    }
}
