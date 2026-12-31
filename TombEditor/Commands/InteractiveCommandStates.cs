#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Features.Toolbar;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands;

/// <summary>
/// The rules by which the menus and the toolbar of the editor show an interactive command: whether its item is enabled, whether it is shown, and whether it is checked, each read from the state of the
/// editor at the moment of the question.
/// </summary>
/// <remarks>
/// <para>
/// This is the one table of the rules that the old menu updater (<c>MainMenuStateUpdater</c>) and the old toolbar rules (<c>ToolbarEnableRules</c>, and the toggle bindings of <c>EditorToolButton</c>) held, as questions
/// instead of as the last answer of an event handler. Each rule also names the messages after which its answer can change, so that <see cref="CommandStateRelay"/> can tell the surfaces of
/// exactly the commands that are concerned (<see cref="GetAffectedCommands"/>).
/// </para>
/// <para>
/// <b>Why the rules are not the availability of the command descriptors.</b> The availability and the support check of a descriptor decide whether a command can start at all, so a key press and a
/// run through the host would refuse a command that a menu item shows dimmed or hidden. The old editor dimmed the item and nothing more: the key still ran the command. Ctrl+S saved a level that had no
/// unsaved changes and asked for a file name for a new level, the keys of the sector commands showed their message when no sector was selected, and the keys that add a volume or change the step height
/// ran in a level of an engine that does not use them. Gating the descriptors would have changed what every key does, so the rules gate the two surfaces only (<see cref="SurfaceCommand"/>), and the
/// descriptors carry the checked state, which gates nothing. A group of commands that moves to the host with an action of its own declares its availability on its descriptor and leaves this table.
/// </para>
/// <para>
/// The menu and the toolbar kept different rules for the same command in some places (Copy, Paste and Stamp, and the volumes and the sprite, which the menu hides and the toolbar dims). The table keeps
/// both, one for each <see cref="CommandSurface"/>, so each surface behaves as it did.
/// </para>
/// </remarks>
public sealed class InteractiveCommandStates
{
    private static readonly string[] s_sectorCommands =
    [
        "SmoothRandomCeilingDown", "SmoothRandomCeilingUp", "SmoothRandomFloorDown", "SmoothRandomFloorUp",
        "SmoothFloor", "SmoothCeiling", "SharpRandomCeilingDown", "SharpRandomCeilingUp", "SharpRandomFloorDown",
        "SharpRandomFloorUp", "RealignFloorToStepHeight", "RealignCeilingToStepHeight", "ConvertFloorToQuads",
        "ConvertCeilingToQuads", "AverageCeiling", "AverageFloor", "GridWallsIn3", "GridWallsIn5",
        "GridWallsIn3Squares", "GridWallsIn5Squares", "DetachFloorHalves", "DetachCeilingHalves", "JoinFloorHalves",
        "JoinCeilingHalves"
    ];

    private static readonly string[] s_textureCommands = ["RemapTexture", "RemoveTextures", "UnloadTextures", "ReloadTextures", "ConvertTexturesToPNG"];
    private static readonly string[] s_wadCommands = ["RemoveWads", "ReloadWads"];

    // The panels of the Window menu: the commands whose item is checked while the panel is shown.
    private static readonly string[] s_panelCommands =
    [
        "ShowSectorOptions", "ShowRoomOptions", "ShowItemBrowser", "ShowImportedGeometryBrowser", "ShowContentBrowser", "ShowTriggerList", "ShowLighting", "ShowPalette",
        "ShowTexturePanel", "ShowObjectList", "ShowItemProperties", "ShowLevelProblems", "ShowStatistics", "ShowToolPalette", "ShowFlybyTimeline"
    ];

    private static readonly Type[] s_selectionMessages =
        [typeof(ObjectSelectionChangedMessage), typeof(ModeChangedMessage), typeof(SectorSelectionChangedMessage), typeof(LevelOpenedMessage)];

    private static readonly Type[] s_versionMessages =
        [typeof(GameVersionChangedMessage), typeof(LevelOpenedMessage), typeof(SettingsAppliedMessage)];

    private static readonly Type[] s_portalMessages =
        [typeof(ObjectSelectionChangedMessage), typeof(ObjectChangedMessage), typeof(LevelOpenedMessage)];

    private static readonly Type[] s_roomMessages =
        [typeof(RoomSelectionChangedMessage), typeof(RoomPropertiesChangedMessage), typeof(RoomListChangedMessage), typeof(LevelOpenedMessage)];

    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<EditorUndoManager> _history;
    private readonly IModeService _modes;
    private readonly IViewportService _viewport;
    private readonly ISettings _settings;
    private readonly IClipboardQuery _clipboard;
    private readonly Dictionary<string, Rules> _rules = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, HashSet<string>> _triggers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="InteractiveCommandStates"/> class.
    /// </summary>
    /// <param name="sessions">Tells whether a level is open.</param>
    /// <param name="document">The document of the open level.</param>
    /// <param name="selection">The selection of the open level.</param>
    /// <param name="picks">What the user picked to work with, which holds the bookmark.</param>
    /// <param name="history">The undo history of the open level.</param>
    /// <param name="modes">The mode.</param>
    /// <param name="viewport">Tells whether the camera of the 3D view flies.</param>
    /// <param name="settings">The settings, which hold the switches of the 3D view.</param>
    /// <param name="clipboard">Tells what the clipboard holds.</param>
    public InteractiveCommandStates(
        ILevelSessionHost sessions,
        ICurrent<ILevelDocument> document,
        ICurrent<ISelectionService> selection,
        ICurrent<IPickService> picks,
        ICurrent<EditorUndoManager> history,
        IModeService modes,
        IViewportService viewport,
        ISettings settings,
        IClipboardQuery clipboard)
    {
        _sessions = sessions;
        _document = document;
        _selection = selection;
        _picks = picks;
        _history = history;
        _modes = modes;
        _viewport = viewport;
        _settings = settings;
        _clipboard = clipboard;

        AddMenuRules();
        AddToolbarRules();
        AddVisibilityRules();
        AddCheckedRules();
    }

    /// <summary>
    /// Gets or sets what the main window answers when asked whether a panel of the Window menu is shown: <see langword="true"/> or <see langword="false"/>, or <see langword="null"/> for a command that
    /// is no panel. The window sets it once it has its panels; until then no panel counts as shown.
    /// </summary>
    public Func<string, bool?>? PanelShown { get; set; }

    /// <summary>Gets the commands whose checked state is a panel of the Window menu, which the main window asks to read again when the menu opens.</summary>
    public IReadOnlyList<string> PanelCommands
        => s_panelCommands;

    /// <summary>Gets the ids of the commands that have a rule of any kind.</summary>
    public IEnumerable<string> StatefulCommands
        => _rules.Keys;

    /// <summary>Tells whether the item of a command on a surface is enabled now.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="surface">The surface that shows the command.</param>
    /// <returns><see langword="true"/> unless the surface has a rule for the command that is not met now, or no level is open.</returns>
    public bool IsEnabled(string commandId, CommandSurface surface)
    {
        if (!_rules.TryGetValue(commandId, out Rules? rules))
            return true;

        Func<bool>? rule = surface is CommandSurface.Menu ? rules.MenuEnabled : rules.ToolbarEnabled;

        return rule is null || (IsLevelOpen && rule());
    }

    /// <summary>Tells whether the surface has a rule that can disable the item of a command.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="surface">The surface that shows the command.</param>
    /// <returns><see langword="true"/> when <see cref="IsEnabled"/> can answer <see langword="false"/>.</returns>
    public bool HasEnabledRule(string commandId, CommandSurface surface)
        => _rules.TryGetValue(commandId, out Rules? rules) && (surface is CommandSurface.Menu ? rules.MenuEnabled : rules.ToolbarEnabled) is not null;

    /// <summary>Tells whether the menu item of a command is shown now; the version of the level and the configuration hide the commands that the engine does not use.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> unless a rule hides the command now.</returns>
    public bool IsVisible(string commandId)
        => !_rules.TryGetValue(commandId, out Rules? rules) || rules.Visible is null || !IsLevelOpen || rules.Visible();

    /// <summary>Tells whether a rule can hide the menu item of a command.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when <see cref="IsVisible"/> can answer <see langword="false"/>.</returns>
    public bool HasVisibilityRule(string commandId)
        => _rules.TryGetValue(commandId, out Rules? rules) && rules.Visible is not null;

    /// <summary>Tells whether a command has a checked state, which a menu shows as a check mark and the toolbar as a pressed button.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> for a toggle.</returns>
    public bool IsCheckable(string commandId)
        => _rules.TryGetValue(commandId, out Rules? rules) && rules.Checked is not null;

    /// <summary>Tells whether a toggle is on now.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when the command is a toggle that is on; otherwise <see langword="false"/>.</returns>
    public bool IsChecked(string commandId)
        => _rules.TryGetValue(commandId, out Rules? rules) && rules.Checked is not null && IsLevelOpen && rules.Checked();

    /// <summary>
    /// Gives the key of the icon that the toolbar button of a command shows now, for the commands whose icon follows the state of the editor.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The icon key, or <see langword="null"/> when the icon of the button does not change.</returns>
    public string? GetToolbarIconKey(string commandId)
    {
        if (commandId != "Undo" || !IsLevelOpen)
            return null;

        return _history.Value is { UndoPossible: true, UndoReversible: false } ? "General/undo_irreversible" : "General/undo";
    }

    /// <summary>Gets the types of the messages after which a rule can have another answer.</summary>
    internal IEnumerable<Type> MessageTypes
        => _triggers.Keys;

    /// <summary>Gets the commands whose state can change after a message.</summary>
    /// <param name="messageType">The type of the message.</param>
    /// <returns>The ids of the commands, which may be none.</returns>
    public IReadOnlyCollection<string> GetAffectedCommands(Type messageType)
        => _triggers.TryGetValue(messageType, out HashSet<string>? affected) ? affected : [];

    private bool IsLevelOpen
        => _sessions.Current is not null;

    private Level Level
        => _document.Value.Level;

    private Room SelectedRoom
        => _selection.Value.Room;

    private ObjectInstance? SelectedObject
        => _selection.Value.Object;

    private SectorSelection SelectedSectors
        => _selection.Value.Sectors;

    private void AddMenuRules()
    {
        Type[] undoMessages = [typeof(UndoStackChangedMessage), typeof(LevelOpenedMessage)];

        Add(RuleKind.MenuEnabled, () => _history.Value.UndoPossible, undoMessages, "Undo");
        Add(RuleKind.MenuEnabled, () => _history.Value.RedoPossible, undoMessages, "Redo");

        Add(RuleKind.MenuEnabled, () => _modes.Mode == EditorMode.Map2D || SelectedObject is PositionBasedObjectInstance || SelectedSectors.Valid, s_selectionMessages, "Copy", "Cut");
        Add(RuleKind.MenuEnabled, () => _modes.Mode == EditorMode.Map2D || SelectedObject is not null, s_selectionMessages, "Delete");
        Add(RuleKind.MenuEnabled, () => SelectedObject is PositionBasedObjectInstance, s_selectionMessages, "StampObject", "SelectFloorBelowObject");
        Add(RuleKind.MenuEnabled, () => SelectedObject is not null, s_selectionMessages, "BookmarkObject", "EditObject");
        Add(RuleKind.MenuEnabled, () => SelectedObject is SectorBasedObjectInstance && SelectedSectors.Valid, s_selectionMessages, "SplitSectorObjectOnSelection");
        Add(RuleKind.MenuEnabled, () => _clipboard.CanPaste(_modes.Mode == EditorMode.Map2D, includeSectors: true), s_selectionMessages, "Paste");
        Add(RuleKind.MenuEnabled, () => _modes.Mode != EditorMode.Map2D && _clipboard.HoldsSectors(), s_selectionMessages, "PasteTextures");

        Add(RuleKind.MenuEnabled, () => SelectedSectors.Valid, [typeof(SectorSelectionChangedMessage), typeof(LevelOpenedMessage)], s_sectorCommands);

        Add(RuleKind.MenuEnabled, () => _document.Value.HasUnsavedChanges, [typeof(UnsavedChangesChangedMessage)], "SaveLevel");

        Add(RuleKind.MenuEnabled, () => Level.Settings.Textures.Count > 0, [typeof(LoadedTexturesChangedMessage), typeof(LevelOpenedMessage)], s_textureCommands);
        Add(RuleKind.MenuEnabled, () => Level.Settings.Wads.Count > 0, [typeof(LoadedWadsChangedMessage), typeof(LevelOpenedMessage)], s_wadCommands);
        Add(RuleKind.MenuEnabled, () => Level.Settings.SoundCatalogs.Count > 0, [typeof(LoadedSoundCatalogsChangedMessage), typeof(LevelOpenedMessage)], "ReloadSounds");
        Add(RuleKind.MenuEnabled, () => _picks.Value.Bookmark is not null, [typeof(BookmarkChangedMessage), typeof(LevelOpenedMessage)], "SelectBookmarkedObject");

        // The dropdown of the toolbar that draws objects is a menu: the volumes only exist in levels of the new engine.
        Add(RuleKind.MenuEnabled, () => Level.Settings.Engine.Objects.HasVolumes, s_versionMessages, "DrawVolumes");

        // Not every engine has bulbs, and the fog in the distance of TR5 is not known.
        Add(RuleKind.MenuEnabled, () => Level.Settings.Engine.Fog.HasBulbs, s_versionMessages, "ShowFogBulbs");
        Add(RuleKind.MenuEnabled, () => Level.Settings.Engine.Fog.HasDistance, s_versionMessages, "ShowDistanceFog");
    }

    private void AddToolbarRules()
    {
        Type[] undoMessages = [typeof(UndoStackChangedMessage), typeof(LevelOpenedMessage)];

        Add(RuleKind.ToolbarEnabled, () => _history.Value.UndoPossible, undoMessages, "Undo");
        Add(RuleKind.ToolbarEnabled, () => _history.Value.RedoPossible, undoMessages, "Redo");

        Add(RuleKind.ToolbarEnabled, () => SelectedObject is ISpatial, [typeof(ObjectSelectionChangedMessage), typeof(LevelOpenedMessage)], "Copy", "StampObject");
        Add(RuleKind.ToolbarEnabled, () => _modes.Mode != EditorMode.Map2D && _clipboard.CanPaste(roomMode: false, includeSectors: false), s_selectionMessages, "Paste");
        Add(RuleKind.ToolbarEnabled, () => _modes.Mode != EditorMode.Map2D, [typeof(ModeChangedMessage)], "ResetCamera");
        Add(RuleKind.ToolbarEnabled, () => SelectedRoom.Alternated, s_roomMessages, "ToggleFlipMap");

        Add(RuleKind.ToolbarEnabled, () => Level.Settings.Engine.Objects.HasVolumes, s_versionMessages, "AddBoxVolume", "AddSphereVolume");
        Add(RuleKind.ToolbarEnabled, () => Level.Settings.Engine.Objects.HasRoomSprites, s_versionMessages, "AddSprite");
        Add(RuleKind.ToolbarEnabled, () => Level.Settings.Engine.Fog.HasBulbs, s_versionMessages, "ShowFogBulbs");
        Add(RuleKind.ToolbarEnabled, () => Level.Settings.Engine.Fog.HasDistance, s_versionMessages, "ShowDistanceFog");

        // The buttons of the portal: they act on the selected portal, and the mirror only exists where the engine has one.
        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.PortalOpacity is not null)
                Add(RuleKind.ToolbarEnabled, () => SelectedObject is PortalInstance, s_portalMessages, spec.Command);

            if (spec.PortalEffect is not null)
                Add(RuleKind.ToolbarEnabled, () => SelectedObject is PortalInstance && Level.Settings.Engine.Objects.HasPortalMirror, [.. s_portalMessages, .. s_versionMessages], spec.Command);
        }
    }

    private void AddVisibilityRules()
    {
        Add(RuleKind.Visible, () => Level.Settings.Engine.Objects.HasRoomSprites, s_versionMessages, "AddSprite");
        Add(RuleKind.Visible, () => Level.Settings.Engine.Objects.HasItemGroups, s_versionMessages, "MakeQuickItemGroup");
        Add(RuleKind.Visible, () => Level.Settings.Engine.Objects.HasVolumes, s_versionMessages, "AddBoxVolume", "AddSphereVolume", "EditVolumeEventSets", "EditGlobalEventSets");
        Add(RuleKind.Visible, () => Level.Settings.Engine.Objects.HasLuaNames, s_versionMessages, "GenerateObjectNames");
        Add(RuleKind.Visible, () => ShowsStepHeight(), s_versionMessages, "IncreaseStepHeight", "DecreaseStepHeight");
        Add(RuleKind.Visible, () => _selection.Value.Rooms.Any(static room => room.Added is not null), [.. s_roomMessages, typeof(UndoStackChangedMessage)], "RemoveAddedFaces");
    }

    private void AddCheckedRules()
    {
        Type[] settingsMessages = [typeof(SettingsAppliedMessage)];

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.Flag is { } flag)
                Add(RuleKind.Checked, CreateFlagRule(flag), settingsMessages, spec.Command);

            foreach ((string command, SettingDescriptor<bool> itemFlag) in spec.Menu?.Items ?? [])
                Add(RuleKind.Checked, CreateFlagRule(itemFlag), settingsMessages, command);

            if (spec.ActiveMode is { } mode)
                Add(RuleKind.Checked, () => _modes.Mode == mode, [typeof(ModeChangedMessage)], spec.Command);

            if (spec.PortalOpacity is { } opacity)
                Add(RuleKind.Checked, () => SelectedObject is PortalInstance portal && portal.Opacity == opacity, s_portalMessages, spec.Command);

            if (spec.PortalEffect is { } effect)
                Add(RuleKind.Checked, () => SelectedObject is PortalInstance portal && portal.Effect == effect, [.. s_portalMessages, .. s_versionMessages], spec.Command);
        }

        Add(RuleKind.Checked, () => SelectedRoom.AlternateBaseRoom is not null, s_roomMessages, "ToggleFlipMap");

        // The 3D view can end a flight itself.
        Add(RuleKind.Checked, () => _viewport.FlyMode, [typeof(FlyModeChangedMessage)], "ToggleFlyMode");

        Type[] panelMessages = [typeof(ToolWindowToggleRequestedMessage), typeof(SettingsAppliedMessage), typeof(LayoutSwitchRequestedMessage)];

        foreach (string command in s_panelCommands)
        {
            string panel = command;

            Add(RuleKind.Checked, () => PanelShown?.Invoke(panel) ?? false, panelMessages, command);
        }
    }

    private bool ShowsStepHeight()
        => Level.Settings.Engine.Sectors.HasFineHeights || _settings.Get(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines);

    private Func<bool> CreateFlagRule(SettingDescriptor<bool> flag)
        => () => _settings.Get(flag);

    private void Add(RuleKind kind, Func<bool> rule, Type[] messages, params string[] commands)
    {
        foreach (string command in commands)
        {
            if (!_rules.TryGetValue(command, out Rules? rules))
                _rules.Add(command, rules = new Rules());

            switch (kind)
            {
                case RuleKind.MenuEnabled:
                    rules.MenuEnabled = rule;
                    break;

                case RuleKind.ToolbarEnabled:
                    rules.ToolbarEnabled = rule;
                    break;

                case RuleKind.Visible:
                    rules.Visible = rule;
                    break;

                default:
                    rules.Checked = rule;
                    break;
            }

            foreach (Type type in messages)
            {
                if (!_triggers.TryGetValue(type, out HashSet<string>? triggered))
                    _triggers.Add(type, triggered = new HashSet<string>(StringComparer.Ordinal));

                triggered.Add(command);
            }
        }
    }

    private enum RuleKind
    {
        MenuEnabled,
        ToolbarEnabled,
        Visible,
        Checked
    }

    private sealed class Rules
    {
        public Func<bool>? MenuEnabled { get; set; }

        public Func<bool>? ToolbarEnabled { get; set; }

        public Func<bool>? Visible { get; set; }

        public Func<bool>? Checked { get; set; }
    }
}
