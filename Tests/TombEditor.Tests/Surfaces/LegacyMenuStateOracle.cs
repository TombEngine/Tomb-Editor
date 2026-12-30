using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The rules of the main menu as the program had them before the surfaces moved to the command host: a frozen copy of <c>MainMenuStateUpdater</c> (the enabled and shown state, driven by the events
/// of the editor) and of the check marks that <c>MainWindow</c> set when the View and Window menus opened. The parity tests compare the real menu with it.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here may be changed to follow the program: if a rule of the menu changes on purpose, the parity test lists the difference and says why. The copy differs from the original in three ways
/// that are not rules: it works on menu items of its own that are keyed by the name of the command (the original collected the items of the window), the clipboard is a seam
/// (<see cref="IClipboardQuery"/>, where the original read the clipboard of the system), and the Window menu reads the panels through a function that the test gives.
/// </para>
/// <para>
/// A menu item that the old program did not have gets the rule of the old items of its kind, kept apart from the frozen lists (<see cref="NewSectorCommands"/>), so the walk compares it too.
/// </para>
/// </remarks>
internal sealed class LegacyMenuStateOracle : IDisposable
{
    private static readonly string[] SectorCommands =
    [
        "SmoothRandomCeilingDown", "SmoothRandomCeilingUp", "SmoothRandomFloorDown", "SmoothRandomFloorUp",
        "SmoothFloor", "SmoothCeiling", "SharpRandomCeilingDown", "SharpRandomCeilingUp", "SharpRandomFloorDown",
        "SharpRandomFloorUp", "RealignFloorToStepHeight", "RealignCeilingToStepHeight", "ConvertFloorToQuads",
        "ConvertCeilingToQuads", "AverageCeiling", "AverageFloor", "GridWallsIn3", "GridWallsIn5",
        "GridWallsIn3Squares", "GridWallsIn5Squares"
    ];

    // The detach and join of the diagonal halves came after the old program. They act on the selected area, as the sector commands above do, so they follow the same rule.
    private static readonly string[] NewSectorCommands = ["DetachFloorHalves", "DetachCeilingHalves", "JoinFloorHalves", "JoinCeilingHalves"];

    private static readonly string[] TextureCommands = ["RemapTexture", "RemoveTextures", "UnloadTextures", "ReloadTextures", "ConvertTexturesToPNG"];
    private static readonly string[] WadCommands = ["RemoveWads", "ReloadWads"];

    private readonly Workspace _workspace;
    private readonly IClipboardQuery _clipboard;
    private readonly Dictionary<string, List<MenuItem>> _items = [];
    private readonly IDisposable _listening;

    public LegacyMenuStateOracle(Workspace workspace, IClipboardQuery clipboard, IEnumerable<string> commands)
    {
        _workspace = workspace;
        _clipboard = clipboard;

        foreach (string command in commands)
            _items[command] = [new MenuItem()];

        StepHeightSeparator = new Separator();
        UpdateAll();
        _listening = workspace.Hear(Handle);
    }

    /// <summary>Gets the separator that follows the step height items.</summary>
    public Separator StepHeightSeparator { get; }

    /// <summary>Gets the item that the oracle keeps for a command.</summary>
    public MenuItem Item(string command)
        => _items[command][0];

    public void Dispose()
        => _listening.Dispose();

    public void Handle(object obj)
    {
        if (obj is ObjectSelectionChangedMessage or ModeChangedMessage or SectorSelectionChangedMessage)
            UpdateSelectionState();

        if (obj is GameVersionChangedMessage or LevelOpenedMessage or SettingsAppliedMessage)
            UpdateVersionVisibility();

        if (obj is UndoStackChangedMessage undo)
        {
            SetEnabled(undo.UndoPossible, "Undo");
            SetEnabled(undo.RedoPossible, "Redo");
        }

        if (obj is SectorSelectionChangedMessage)
        {
            SetEnabled(_workspace.Selection.Sectors.Valid, SectorCommands);
            SetEnabled(_workspace.Selection.Sectors.Valid, NewSectorCommands);
        }

        if (obj is UnsavedChangesChangedMessage)
            SetEnabled(_workspace.Document.HasUnsavedChanges, "SaveLevel");

        if (obj is LoadedTexturesChangedMessage or LevelOpenedMessage)
            SetEnabled(_workspace.Level.Settings.Textures.Count > 0, TextureCommands);

        if (obj is LoadedWadsChangedMessage or LevelOpenedMessage)
            SetEnabled(_workspace.Level.Settings.Wads.Count > 0, WadCommands);

        if (obj is LoadedSoundCatalogsChangedMessage or LevelOpenedMessage)
            SetEnabled(_workspace.Level.Settings.SoundCatalogs.Count > 0, "ReloadSounds");

        if (obj is BookmarkChangedMessage bookmark)
            SetEnabled(bookmark.Current is not null, "SelectBookmarkedObject");
    }

    /// <summary>The Edit menu opened: the paste item is read again.</summary>
    public void UpdatePaste()
    {
        SetEnabled(_clipboard.CanPaste(_workspace.Modes.Mode == EditorMode.Map2D, includeSectors: true), "Paste");

        // The paste of textures came after the old program. It takes only copied sectors, for which the 2D map has no place.
        SetEnabled(_workspace.Modes.Mode != EditorMode.Map2D && _clipboard.HoldsSectors(), "PasteTextures");
    }

    /// <summary>The View menu opened: the check marks of its three toggles.</summary>
    public void OpenViewMenu()
    {
        SetChecked("DrawWhiteTextureLightingOnly", _workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly));
        SetChecked("ShowRealTintForObjects", _workspace.Settings.Get(ViewportSettings.ShowRealTintForObjects));

        // The switch of the animated textures came after the old program. It shows its setting, as the two above do.
        SetChecked("AnimateTexturesAndEffects", _workspace.Settings.Get(ViewportSettings.AnimateTexturesAndEffects));
        SetChecked("DrawEnemyReach", _workspace.Settings.Get(ViewportSettings.ShowEnemyReach));
        SetChecked("DrawTriggerLinks", _workspace.Settings.Get(ViewportSettings.ShowTriggerLinks));
        SetChecked("DrawDirectionMarks", _workspace.Settings.Get(ViewportSettings.ShowDirectionMarks));
        SetChecked("ShowRoomLightsOnObjects", _workspace.Settings.Get(ViewportSettings.ShowRoomLightsOnObjects));
        SetChecked("ShowFogBulbs", _workspace.Settings.Get(ViewportSettings.ShowFogBulbs));
        SetChecked("ShowDistanceFog", _workspace.Settings.Get(ViewportSettings.ShowDistanceFog));
        SetChecked("ShowParticleEffects", _workspace.Settings.Get(ViewportSettings.ShowParticleEffects));
    }

    /// <summary>The Window menu opened: the check mark of each panel, read by the function of the test (null for a command that is no panel).</summary>
    public void OpenWindowMenu(IEnumerable<string> windowsCommands, Func<string, bool?> panelShown)
    {
        foreach (string command in windowsCommands)
        {
            if (panelShown(command) is { } shown)
                SetChecked(command, shown);
        }
    }

    private void UpdateAll()
    {
        UpdateSelectionState();
        UpdateVersionVisibility();
        UpdatePaste();

        SetEnabled(false, "Undo", "Redo");
        SetEnabled(_workspace.Selection.Sectors.Valid, SectorCommands);
        SetEnabled(_workspace.Selection.Sectors.Valid, NewSectorCommands);
        SetEnabled(_workspace.Document.HasUnsavedChanges, "SaveLevel");
        SetEnabled(_workspace.Level.Settings.Textures.Count > 0, TextureCommands);
        SetEnabled(_workspace.Level.Settings.Wads.Count > 0, WadCommands);
        SetEnabled(_workspace.Level.Settings.SoundCatalogs.Count > 0, "ReloadSounds");
        SetEnabled(_workspace.Picks.Bookmark is not null, "SelectBookmarkedObject");
    }

    private void UpdateSelectionState()
    {
        var selected = _workspace.Selection.Object;
        bool map2D = _workspace.Modes.Mode == EditorMode.Map2D;
        bool cutCopy = map2D || selected is PositionBasedObjectInstance || _workspace.Selection.Sectors.Valid;

        SetEnabled(cutCopy, "Copy", "Cut");
        SetEnabled(map2D || selected is not null, "Delete");
        SetEnabled(selected is PositionBasedObjectInstance, "StampObject", "SelectFloorBelowObject");
        SetEnabled(selected is not null, "BookmarkObject", "EditObject");
        SetEnabled(selected is SectorBasedObjectInstance && _workspace.Selection.Sectors.Valid, "SplitSectorObjectOnSelection");
        UpdatePaste();
    }

    private void UpdateVersionVisibility()
    {
        var level = _workspace.Level;
        bool tombEngine = level.IsTombEngine;
        bool stepHeight = tombEngine || _workspace.Settings.Get(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines);

        SetVisible(level.Settings.GameVersion.Native() <= TRVersion.Game.TR2, "AddSprite");

        // The switches of the fog came after the old program too.
        SetEnabled(level.Settings.GameVersion.Native() >= TRVersion.Game.TR4, "ShowFogBulbs");
        SetEnabled(level.Settings.GameVersion != TRVersion.Game.TR5, "ShowDistanceFog");
        SetVisible(level.IsNG, "MakeQuickItemGroup");
        SetVisible(tombEngine, "AddBoxVolume", "AddSphereVolume", "EditVolumeEventSets", "EditGlobalEventSets");
        SetVisible(tombEngine || level.IsTRX, "GenerateObjectNames");
        SetVisible(stepHeight, "IncreaseStepHeight", "DecreaseStepHeight");

        // The command for the faces that extensions added came after the old program. No room of the walk has such faces.
        SetVisible(false, "RemoveAddedFaces");

        StepHeightSeparator.Visibility = stepHeight ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetChecked(string command, bool isChecked)
    {
        if (!_items.TryGetValue(command, out var list))
            return;

        foreach (var item in list)
        {
            item.IsCheckable = true;
            item.IsChecked = isChecked;
        }
    }

    private void SetEnabled(bool enabled, params string[] commands)
    {
        foreach (var command in commands)
        {
            if (!_items.TryGetValue(command, out var list))
                continue;

            foreach (var item in list)
                item.IsEnabled = enabled;
        }
    }

    private void SetVisible(bool visible, params string[] commands)
    {
        foreach (var command in commands)
        {
            if (!_items.TryGetValue(command, out var list))
                continue;

            foreach (var item in list)
                item.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
