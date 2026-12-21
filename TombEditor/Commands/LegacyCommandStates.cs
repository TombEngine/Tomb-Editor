#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using TombEditor.Composition;
using TombEditor.Features.Toolbar;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// The rules by which the menus and the toolbar of the editor show a legacy command: whether its item is enabled, whether it is shown, and whether it is checked, each read from the state of the
/// editor at the moment of the question.
/// </summary>
/// <remarks>
/// <para>
/// This is the one table of the rules that the old menu updater (<c>MainMenuStateUpdater</c>) and the old toolbar rules (<c>ToolbarEnableRules</c>, and the toggle bindings of <c>EditorToolButton</c>) held, as questions
/// instead of as the last answer of an event handler. Each rule also names the editor events after which its answer can change, so that <see cref="CommandStateRelay"/> can tell the surfaces of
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
public sealed class LegacyCommandStates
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
        "ShowTexturePanel", "ShowObjectList", "ShowItemProperties", "ShowStatistics", "ShowToolPalette", "ShowFlybyTimeline"
    ];

    private static readonly Type[] s_selectionEvents =
        [typeof(Editor.SelectedObjectChangedEvent), typeof(Editor.ModeChangedEvent), typeof(Editor.SelectedSectorsChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)];

    private static readonly Type[] s_versionEvents =
        [typeof(Editor.GameVersionChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.ConfigurationChangedEvent), typeof(Editor.InitEvent)];

    private static readonly Type[] s_portalEvents =
        [typeof(Editor.SelectedObjectChangedEvent), typeof(Editor.ObjectChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)];

    private static readonly Type[] s_roomEvents =
        [typeof(Editor.SelectedRoomChangedEvent), typeof(Editor.RoomPropertiesChangedEvent), typeof(Editor.RoomListChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)];

    private readonly EditorAccessor _editor;
    private readonly IClipboardQuery _clipboard;
    private readonly Dictionary<string, Rules> _rules = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, HashSet<string>> _triggers = [];
    private readonly ConcurrentDictionary<Type, string[]> _affectedByType = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyCommandStates"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor whose state the rules read.</param>
    /// <param name="clipboard">Tells what the clipboard holds.</param>
    public LegacyCommandStates(EditorAccessor editor, IClipboardQuery clipboard)
    {
        _editor = editor;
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
    /// <returns><see langword="true"/> unless the surface has a rule for the command that the editor does not meet now, or there is no editor.</returns>
    public bool IsEnabled(string commandId, CommandSurface surface)
    {
        if (!_rules.TryGetValue(commandId, out Rules? rules))
            return true;

        Func<Editor, bool>? rule = surface is CommandSurface.Menu ? rules.MenuEnabled : rules.ToolbarEnabled;

        return rule is null || (_editor.IsAvailable && rule(_editor.Current));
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
        => !_rules.TryGetValue(commandId, out Rules? rules) || rules.Visible is null || !_editor.IsAvailable || rules.Visible(_editor.Current);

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
        => _rules.TryGetValue(commandId, out Rules? rules) && rules.Checked is not null && _editor.IsAvailable && rules.Checked(_editor.Current);

    /// <summary>
    /// Gives the key of the icon that the toolbar button of a command shows now, for the commands whose icon follows the state of the editor.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The icon key, or <see langword="null"/> when the icon of the button does not change.</returns>
    public string? GetToolbarIconKey(string commandId)
    {
        if (commandId != "Undo" || !_editor.IsAvailable)
            return null;

        EditorUndoManager? undo = _editor.Current.UndoManager;

        return undo is { UndoPossible: true, UndoReversible: false } ? "General/undo_irreversible" : "General/undo";
    }

    /// <summary>Gets the commands whose state can change after an editor event.</summary>
    /// <param name="editorEvent">The event.</param>
    /// <returns>The ids of the commands, which may be empty.</returns>
    public IReadOnlyCollection<string> GetAffectedCommands(IEditorEvent editorEvent)
        => _affectedByType.GetOrAdd(editorEvent.GetType(), ResolveAffected);

    private string[] ResolveAffected(Type eventType)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        for (Type? type = eventType; type is not null; type = type.BaseType)
        {
            if (_triggers.TryGetValue(type, out HashSet<string>? triggered))
                ids.UnionWith(triggered);
        }

        return [.. ids];
    }

    private void AddMenuRules()
    {
        Type[] undoEvents = [typeof(Editor.UndoStackChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)];

        Add(RuleKind.MenuEnabled, static editor => editor.UndoManager?.UndoPossible ?? false, undoEvents, "Undo");
        Add(RuleKind.MenuEnabled, static editor => editor.UndoManager?.RedoPossible ?? false, undoEvents, "Redo");

        Add(RuleKind.MenuEnabled, static editor => editor.Mode == EditorMode.Map2D || editor.SelectedObject is PositionBasedObjectInstance || editor.SelectedSectors.Valid, s_selectionEvents, "Copy", "Cut");
        Add(RuleKind.MenuEnabled, static editor => editor.Mode == EditorMode.Map2D || editor.SelectedObject is not null, s_selectionEvents, "Delete");
        Add(RuleKind.MenuEnabled, static editor => editor.SelectedObject is PositionBasedObjectInstance, s_selectionEvents, "StampObject", "SelectFloorBelowObject");
        Add(RuleKind.MenuEnabled, static editor => editor.SelectedObject is not null, s_selectionEvents, "BookmarkObject", "EditObject");
        Add(RuleKind.MenuEnabled, static editor => editor.SelectedObject is SectorBasedObjectInstance && editor.SelectedSectors.Valid, s_selectionEvents, "SplitSectorObjectOnSelection");
        Add(RuleKind.MenuEnabled, editor => _clipboard.CanPaste(editor.Mode == EditorMode.Map2D, includeSectors: true), s_selectionEvents, "Paste");

        Add(RuleKind.MenuEnabled, static editor => editor.SelectedSectors.Valid, [typeof(Editor.SelectedSectorsChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], s_sectorCommands);

        Add(RuleKind.MenuEnabled, static editor => editor.HasUnsavedChanges, [typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.InitEvent)], "SaveLevel");

        Add(RuleKind.MenuEnabled, static editor => editor.Level.Settings.Textures.Count > 0, [typeof(Editor.LoadedTexturesChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], s_textureCommands);
        Add(RuleKind.MenuEnabled, static editor => editor.Level.Settings.Wads.Count > 0, [typeof(Editor.LoadedWadsChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], s_wadCommands);
        Add(RuleKind.MenuEnabled, static editor => editor.Level.Settings.SoundCatalogs.Count > 0, [typeof(Editor.LoadedSoundsCatalogsChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], "ReloadSounds");
        Add(RuleKind.MenuEnabled, static editor => editor.BookmarkedObject is not null, [typeof(Editor.BookmarkedObjectChanged), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], "SelectBookmarkedObject");

        // The dropdown of the toolbar that draws objects is a menu: the volumes only exist in levels of the new engine.
        Add(RuleKind.MenuEnabled, static editor => editor.Level?.IsTombEngine ?? false, s_versionEvents, "DrawVolumes");
    }

    private void AddToolbarRules()
    {
        Type[] undoEvents = [typeof(Editor.UndoStackChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)];

        Add(RuleKind.ToolbarEnabled, static editor => editor.UndoManager?.UndoPossible ?? false, undoEvents, "Undo");
        Add(RuleKind.ToolbarEnabled, static editor => editor.UndoManager?.RedoPossible ?? false, undoEvents, "Redo");

        Add(RuleKind.ToolbarEnabled, static editor => editor.SelectedObject is ISpatial, [typeof(Editor.SelectedObjectChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.InitEvent)], "Copy", "StampObject");
        Add(RuleKind.ToolbarEnabled, editor => editor.Mode != EditorMode.Map2D && _clipboard.CanPaste(roomMode: false, includeSectors: false), s_selectionEvents, "Paste");
        Add(RuleKind.ToolbarEnabled, static editor => editor.Mode != EditorMode.Map2D, [typeof(Editor.ModeChangedEvent), typeof(Editor.InitEvent)], "ResetCamera");
        Add(RuleKind.ToolbarEnabled, static editor => editor.SelectedRoom?.Alternated ?? false, s_roomEvents, "ToggleFlipMap");

        Add(RuleKind.ToolbarEnabled, static editor => editor.Level?.IsTombEngine ?? false, s_versionEvents, "AddBoxVolume", "AddSphereVolume");
        Add(RuleKind.ToolbarEnabled, static editor => editor.Level is { } level && level.Settings.GameVersion.Native() <= TRVersion.Game.TR2, s_versionEvents, "AddSprite");

        // The buttons of the portal: they act on the selected portal, and the mirror only exists in levels of the new engine.
        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.PortalOpacity is not null)
                Add(RuleKind.ToolbarEnabled, static editor => editor.SelectedObject is PortalInstance, s_portalEvents, spec.Command);

            if (spec.PortalEffect is not null)
                Add(RuleKind.ToolbarEnabled, static editor => editor.SelectedObject is PortalInstance && (editor.Level?.IsTombEngine ?? false), [.. s_portalEvents, .. s_versionEvents], spec.Command);
        }
    }

    private void AddVisibilityRules()
    {
        Add(RuleKind.Visible, static editor => editor.Level.Settings.GameVersion.Native() <= TRVersion.Game.TR2, s_versionEvents, "AddSprite");
        Add(RuleKind.Visible, static editor => editor.Level.IsNG, s_versionEvents, "MakeQuickItemGroup");
        Add(RuleKind.Visible, static editor => editor.Level.IsTombEngine, s_versionEvents, "AddBoxVolume", "AddSphereVolume", "EditVolumeEventSets", "EditGlobalEventSets");
        Add(RuleKind.Visible, static editor => editor.Level.IsTombEngine || editor.Level.IsTRX, s_versionEvents, "GenerateObjectNames");
        Add(RuleKind.Visible, static editor => ShowsStepHeight(editor), s_versionEvents, "IncreaseStepHeight", "DecreaseStepHeight");
    }

    private void AddCheckedRules()
    {
        Type[] configurationEvents = [typeof(Editor.ConfigurationChangedEvent), typeof(Editor.InitEvent)];

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.ConfigFlag is { } flag)
                Add(RuleKind.Checked, CreateFlagRule(flag), configurationEvents, spec.Command);

            if (spec.ActiveMode is { } mode)
                Add(RuleKind.Checked, editor => editor.Mode == mode, [typeof(Editor.ModeChangedEvent), typeof(Editor.InitEvent)], spec.Command);

            if (spec.PortalOpacity is { } opacity)
                Add(RuleKind.Checked, editor => editor.SelectedObject is PortalInstance portal && portal.Opacity == opacity, s_portalEvents, spec.Command);

            if (spec.PortalEffect is { } effect)
                Add(RuleKind.Checked, editor => editor.SelectedObject is PortalInstance portal && portal.Effect == effect, [.. s_portalEvents, .. s_versionEvents], spec.Command);
        }

        foreach ((string command, string flag) in ToolbarButtonRegistry.DrawObjectsItems)
            Add(RuleKind.Checked, CreateFlagRule(flag), configurationEvents, command);

        Add(RuleKind.Checked, static editor => editor.SelectedRoom?.AlternateBaseRoom is not null, s_roomEvents, "ToggleFlipMap");

        Type[] panelEvents = [typeof(Editor.ToolWindowToggleEvent), typeof(Editor.ConfigurationChangedEvent), typeof(Editor.LayoutSwitchedEvent), typeof(Editor.SwitchLayoutEvent), typeof(Editor.InitEvent)];

        foreach (string command in s_panelCommands)
        {
            string panel = command;

            Add(RuleKind.Checked, _ => PanelShown?.Invoke(panel) ?? false, panelEvents, command);
        }
    }

    private static bool ShowsStepHeight(Editor editor)
        => editor.Level.IsTombEngine || editor.Configuration.Editor_EnableStepHeightControlsForUnsupportedEngines;

    // The property of the configuration is found by its name once; a name that is no boolean property is a defect that the tests of the toolbar find.
    private static Func<Editor, bool> CreateFlagRule(string flag)
    {
        PropertyInfo? property = typeof(Configuration).GetProperty(flag, BindingFlags.Public | BindingFlags.Instance);

        if (property is not { PropertyType: var type, GetMethod: { } getter } || type != typeof(bool))
            throw new InvalidOperationException($"The configuration has no boolean property {flag}.");

        var read = (Func<Configuration, bool>)Delegate.CreateDelegate(typeof(Func<Configuration, bool>), getter);

        return editor => read(editor.Configuration);
    }

    private void Add(RuleKind kind, Func<Editor, bool> rule, Type[] events, params string[] commands)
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

            foreach (Type type in events)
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
        public Func<Editor, bool>? MenuEnabled { get; set; }

        public Func<Editor, bool>? ToolbarEnabled { get; set; }

        public Func<Editor, bool>? Visible { get; set; }

        public Func<Editor, bool>? Checked { get; set; }
    }
}
