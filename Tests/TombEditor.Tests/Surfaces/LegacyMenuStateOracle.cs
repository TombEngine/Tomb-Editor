using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Settings;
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

    private readonly Editor _editor;
    private readonly IClipboardQuery _clipboard;
    private readonly Dictionary<string, List<MenuItem>> _items = [];

    public LegacyMenuStateOracle(Editor editor, IClipboardQuery clipboard, IEnumerable<string> commands)
    {
        _editor = editor;
        _clipboard = clipboard;

        foreach (string command in commands)
            _items[command] = [new MenuItem()];

        StepHeightSeparator = new Separator();
        UpdateAll();
        editor.EditorEventRaised += Handle;
    }

    /// <summary>Gets the separator that follows the step height items.</summary>
    public Separator StepHeightSeparator { get; }

    /// <summary>Gets the item that the oracle keeps for a command.</summary>
    public MenuItem Item(string command)
        => _items[command][0];

    public void Dispose()
        => _editor.EditorEventRaised -= Handle;

    public void Handle(IEditorEvent obj)
    {
        if (obj is Editor.SelectedObjectChangedEvent or Editor.ModeChangedEvent or Editor.SelectedSectorsChangedEvent)
            UpdateSelectionState();

        if (obj is Editor.InitEvent or Editor.GameVersionChangedEvent or Editor.LevelChangedEvent or Editor.ConfigurationChangedEvent)
            UpdateVersionVisibility();

        if (obj is Editor.UndoStackChangedEvent undo)
        {
            SetEnabled(undo.UndoPossible, "Undo");
            SetEnabled(undo.RedoPossible, "Redo");
        }

        if (obj is Editor.SelectedSectorsChangedEvent)
        {
            SetEnabled(_editor.SelectedSectors.Valid, SectorCommands);
            SetEnabled(_editor.SelectedSectors.Valid, NewSectorCommands);
        }

        if (obj is Editor.HasUnsavedChangesChangedEvent or Editor.InitEvent)
            SetEnabled(_editor.HasUnsavedChanges, "SaveLevel");

        if (obj is Editor.LoadedTexturesChangedEvent or Editor.LevelChangedEvent)
            SetEnabled(_editor.Level.Settings.Textures.Count > 0, TextureCommands);

        if (obj is Editor.LoadedWadsChangedEvent or Editor.LevelChangedEvent)
            SetEnabled(_editor.Level.Settings.Wads.Count > 0, WadCommands);

        if (obj is Editor.LoadedSoundsCatalogsChangedEvent or Editor.LevelChangedEvent)
            SetEnabled(_editor.Level.Settings.SoundCatalogs.Count > 0, "ReloadSounds");

        if (obj is Editor.BookmarkedObjectChanged bookmark)
            SetEnabled(bookmark.Current is not null, "SelectBookmarkedObject");
    }

    /// <summary>The Edit menu opened: the paste item is read again.</summary>
    public void UpdatePaste()
        => SetEnabled(_clipboard.CanPaste(_editor.Mode == EditorMode.Map2D, includeSectors: true), "Paste");

    /// <summary>The View menu opened: the check marks of its two toggles.</summary>
    public void OpenViewMenu()
    {
        SetChecked("DrawWhiteTextureLightingOnly", _editor.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly));
        SetChecked("ShowRealTintForObjects", _editor.Settings.Get(ViewportSettings.ShowRealTintForObjects));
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
        SetEnabled(_editor.SelectedSectors.Valid, SectorCommands);
        SetEnabled(_editor.SelectedSectors.Valid, NewSectorCommands);
        SetEnabled(_editor.HasUnsavedChanges, "SaveLevel");
        SetEnabled(_editor.Level.Settings.Textures.Count > 0, TextureCommands);
        SetEnabled(_editor.Level.Settings.Wads.Count > 0, WadCommands);
        SetEnabled(_editor.Level.Settings.SoundCatalogs.Count > 0, "ReloadSounds");
        SetEnabled(_editor.BookmarkedObject is not null, "SelectBookmarkedObject");
    }

    private void UpdateSelectionState()
    {
        var selected = _editor.SelectedObject;
        bool map2D = _editor.Mode == EditorMode.Map2D;
        bool cutCopy = map2D || selected is PositionBasedObjectInstance || _editor.SelectedSectors.Valid;

        SetEnabled(cutCopy, "Copy", "Cut");
        SetEnabled(map2D || selected is not null, "Delete");
        SetEnabled(selected is PositionBasedObjectInstance, "StampObject", "SelectFloorBelowObject");
        SetEnabled(selected is not null, "BookmarkObject", "EditObject");
        SetEnabled(selected is SectorBasedObjectInstance && _editor.SelectedSectors.Valid, "SplitSectorObjectOnSelection");
        UpdatePaste();
    }

    private void UpdateVersionVisibility()
    {
        var level = _editor.Level;
        bool tombEngine = level.IsTombEngine;
        bool stepHeight = tombEngine || _editor.Settings.Get(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines);

        SetVisible(level.Settings.GameVersion.Native() <= TRVersion.Game.TR2, "AddSprite");
        SetVisible(level.IsNG, "MakeQuickItemGroup");
        SetVisible(tombEngine, "AddBoxVolume", "AddSphereVolume", "EditVolumeEventSets", "EditGlobalEventSets");
        SetVisible(tombEngine || level.IsTRX, "GenerateObjectNames");
        SetVisible(stepHeight, "IncreaseStepHeight", "DecreaseStepHeight");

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
