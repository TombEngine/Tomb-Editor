using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Features.Toolbar;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.KeyBindings;
using TombLib;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Wad;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The parity checklist of the menu and the toolbar: every menu item of the real main window and every button of the real toolbar is compared, in each state of a walk through the editor, with the rules that the
/// program had before the surfaces moved to the command host (<see cref="LegacyMenuStateOracle"/>, <see cref="LegacyToolbarOracle"/>). For each item the enabled state, the shown state, the checked state, the command it
/// runs, its text and its shortcut text are compared.
/// </summary>
/// <remarks>
/// <para>
/// The window is built and never shown. No menu opens, because a menu item that was never opened tells nothing reliable: the items carry their command and their state from the moment the
/// window exists, and the test raises the event that opens each menu on the items that handle it (<c>SubmenuOpened</c>), which is what the old program used to read the check marks.
/// </para>
/// <para>
/// A difference is a failure of the test that names the step, the item and the two answers. A difference that is a decision is listed in <see cref="s_acceptedDifferences"/> with its reason, so the
/// table says what changed on purpose.
/// </para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class SurfaceParityTests
{
    // Differences from the old rules that were accepted on purpose, as "surface | item | property", in every step; each entry carries its reason in a comment beside it.
    private static readonly HashSet<string> s_acceptedDifferences =
    [
        // Nothing said that the camera flies: the item has a check mark now, as its button in the toolbar is pressed.
        "menu | View > ToggleFlyMode | checkable"
    ];

    private static readonly (string Name, Action<SurfaceRig> Apply)[] s_steps =
    [
        ("the editor as it opens", static _ => { }),
        ("a room with a sector area selected", static rig => SelectSectors(rig)),
        ("a moveable selected", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.Door)),
        ("a static selected, with the sectors still selected", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.Statue)),
        ("a trigger selected, which is a sector based object", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.SwitchTrigger)),
        ("a ghost block selected, which is a sector based object that is spatial", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.Ghost)),
        ("a portal selected", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.WallPortal)),
        ("the portal made solid", static rig => ChangePortal(rig, portal => portal.Opacity = PortalOpacity.SolidFaces)),
        ("the portal made traversable", static rig => ChangePortal(rig, portal => portal.Opacity = PortalOpacity.TraversableFaces)),
        ("the portal made a mirror", static rig => ChangePortal(rig, portal => portal.Effect = PortalEffectType.ClassicMirror)),
        ("the portal made solid by its action", static rig => rig.Workspace.Get<PortalInteractiveCommands>().SetOpacity(PortalOpacity.SolidFaces)),
        ("the portal change undone", static rig => rig.Workspace.Undo.Undo()),
        ("the object selection cleared", static rig => rig.Workspace.Selection.SelectObject(null)),
        ("the 2D map", static rig => rig.Workspace.Modes.SwitchMode(EditorMode.Map2D)),
        ("the 2D map with an object selected", static rig => rig.Workspace.Selection.SelectObject(rig.Handles.Statue)),
        ("the texture mode", static rig => rig.Workspace.Modes.SwitchMode(EditorMode.FaceEdit)),
        ("the lighting mode", static rig => rig.Workspace.Modes.SwitchMode(EditorMode.Lighting)),
        ("the object placement mode", static rig => rig.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement)),
        ("the geometry mode", static rig => rig.Workspace.Modes.SwitchMode(EditorMode.Geometry)),
        ("the flip room selected", static rig => rig.Workspace.Selection.SelectRooms([rig.Handles.Flipped])),
        ("the room that has a flip room selected", static rig => rig.Workspace.Selection.SelectRooms([rig.Handles.Hall])),
        ("a flip room created", static rig =>
        {
            rig.Workspace.Selection.SelectRooms([rig.Handles.Annex]);
            rig.Workspace.Get<FlipRooms>().Make(rig.Handles.Annex, 7);
        }),
        ("the flip room creation undone", static rig => rig.Workspace.Undo.Undo()),
        ("the flip room creation redone", static rig => rig.Workspace.Undo.Redo()),
        ("the flip room removed", static rig => rig.Workspace.Get<FlipRooms>().Delete(rig.Handles.Annex)),
        ("objects on the clipboard", static rig => SetClipboard(rig, objects: true)),
        ("sectors on the clipboard", static rig => SetClipboard(rig, sectors: true)),
        ("rooms on the clipboard", static rig => SetClipboard(rig, rooms: true)),
        ("rooms on the clipboard, in the 2D map", static rig =>
        {
            rig.Workspace.Modes.SwitchMode(EditorMode.Map2D);
            SetClipboard(rig, rooms: true);
        }),
        ("an empty clipboard", static rig =>
        {
            rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
            SetClipboard(rig);
        }),
        ("a step that can be undone", static rig => CommandHandler.GetCommand("FlattenFloor").Execute(new CommandArgs(null, rig.Workspace.Get<LevelSession>()))),
        ("a step that can be undone again", static rig => CommandHandler.GetCommand("FlattenCeiling").Execute(new CommandArgs(null, rig.Workspace.Get<LevelSession>()))),
        ("undo blocked by a tool that edits a copy", static rig => rig.UndoBlock = rig.Workspace.Undo.BlockUndo("A tool is editing.")),
        ("the block released", static rig => rig.UndoBlock?.Dispose()),
        ("the step undone", static rig => rig.Workspace.Undo.Undo()),
        ("draw flags switched on", static rig => SetFlags(rig, true)),
        ("draw flags switched off", static rig => SetFlags(rig, false)),
        ("the toolbar rebuilt", static rig => rig.Toolbar.BuildToolbar()),
        ("unsaved changes", static rig => rig.Workspace.Document.MarkChanged()),
        ("no unsaved changes", static rig => rig.Workspace.Document.MarkSaved()),
        ("no textures", static rig =>
        {
            rig.Workspace.Level.Settings.Textures.Clear();
            rig.Workspace.Document.AnnounceLoadedTexturesChange();
        }),
        ("a wad", static rig =>
        {
            rig.Workspace.Level.Settings.Wads.Add(InMemoryWad.Create(new Wad2()));
            rig.Workspace.Document.AnnounceLoadedWadsChange(false);
        }),
        ("a sound catalog", static rig =>
        {
            rig.Workspace.Level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog());
            rig.Workspace.Document.AnnounceLoadedSoundCatalogsChange(false);
        }),
        ("a bookmarked object", static rig => rig.Workspace.Picks.SetBookmark(rig.Handles.Door)),
        ("the bookmark removed", static rig => rig.Workspace.Picks.SetBookmark(null)),
        ("a new level", static rig => rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4))),
        ("a level of the second game", static rig => SetGame(rig, TRVersion.Game.TR2)),
        ("a level of the fourth game", static rig => SetGame(rig, TRVersion.Game.TR4)),
        ("a level of the extended engine of the fourth game", static rig => SetGame(rig, TRVersion.Game.TRNG)),
        ("a level of the first remaster", static rig => SetGame(rig, TRVersion.Game.TR1X)),
        ("a level of the fifth game", static rig => SetGame(rig, TRVersion.Game.TR5)),
        ("the step height controls for unsupported engines", static rig =>
        {
            _ = rig.Workspace.Settings.SetAsync(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, true).Result;
            rig.Workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        }),
        ("a level of the new engine", static rig => SetGame(rig, TRVersion.Game.TombEngine)),
        ("a panel hidden", static rig => rig.Workspace.Get<IShellCommands>().ToggleToolWindow("RoomOptions")),
        ("the tool palette hidden", static rig => rig.Workspace.Get<IShellCommands>().ToggleToolWindow("ToolPalette")),
        ("the statistics switched off", static rig =>
        {
            LayoutState layout = rig.Workspace.Settings.Get(UiStateSettings.CurrentLayout);
            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.CurrentLayout, layout with { ShowStats = !layout.ShowStats }).Result;
            rig.Workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        }),
        ("the panel shown again", static rig => rig.Workspace.Get<IShellCommands>().ToggleToolWindow("RoomOptions"))
    ];

    [TestMethod]
    public void EveryMenuItemOfTheWindowIsTheSameAsBefore_InEveryStepOfTheWalk()
    {
        StaUiThread.Run(() =>
        {
            using var rig = StartRig();
            var mismatches = new List<string>();
            int compared = 0;

            foreach (var (name, apply) in s_steps)
            {
                apply(rig);
                compared += CompareMenu(rig, name, mismatches);
            }

            Assert.IsTrue(rig.Menu.Count >= 150, $"The window has {rig.Menu.Count} menu items that run a command; the walk is meant for 150 or more.");
            Assert.IsTrue(compared > 0);
            Assert.AreEqual(0, mismatches.Count, $"{mismatches.Count} differences from the old menu in {s_steps.Length} steps ({rig.Menu.Count} items):\n" + string.Join("\n", mismatches.Take(60)));
        });
    }

    [TestMethod]
    public void EveryToolbarButtonIsTheSameAsBefore_InEveryStepOfTheWalk()
    {
        StaUiThread.Run(() =>
        {
            using var rig = StartRig();
            var mismatches = new List<string>();

            foreach (var (name, apply) in s_steps)
            {
                apply(rig);
                CompareToolbar(rig, name, mismatches);
            }

            Assert.AreEqual(0, mismatches.Count, $"{mismatches.Count} differences from the old toolbar in {s_steps.Length} steps ({ToolbarButtonRegistry.AllTokens.Count} tokens):\n" + string.Join("\n", mismatches.Take(60)));
        });
    }

    [TestMethod]
    public void TheWalkVisitsTheStatesThatTheRulesCareAbout()
    {
        StaUiThread.Run(() =>
        {
            using var rig = StartRig();
            var seen = new HashSet<string>();

            foreach (var (_, apply) in s_steps)
            {
                apply(rig);
                SurfaceRig.Pump();

                foreach (SurfaceRig.MenuEntry entry in rig.Menu)
                {
                    _ = seen.Add($"{entry.Command}:{entry.Item.Command.CanExecute(null)}:{entry.Item.Visibility}:{entry.Item.IsChecked}");
                }
            }

            // A rule that the walk never turns both ways is a rule that the table does not test.
            foreach (string command in new[] { "Undo", "Redo", "Copy", "Paste", "Delete", "StampObject", "SaveLevel", "SmoothFloor", "RemoveTextures", "RemoveWads", "ReloadSounds", "SelectBookmarkedObject", "EditObject" })
            {
                Assert.IsTrue(seen.Contains($"{command}:True:Visible:False"), command + " is never enabled in the walk.");
                Assert.IsTrue(seen.Contains($"{command}:False:Visible:False"), command + " is never disabled in the walk.");
            }

            foreach (string command in new[] { "AddSprite", "MakeQuickItemGroup", "AddBoxVolume", "GenerateObjectNames", "IncreaseStepHeight" })
            {
                Assert.IsTrue(seen.Any(entry => entry.StartsWith(command + ":", StringComparison.Ordinal) && entry.Contains(":Visible:", StringComparison.Ordinal)), command + " is never shown in the walk.");
                Assert.IsTrue(seen.Any(entry => entry.StartsWith(command + ":", StringComparison.Ordinal) && entry.Contains(":Collapsed:", StringComparison.Ordinal)), command + " is never hidden in the walk.");
            }

            Assert.IsTrue(seen.Any(static entry => entry.StartsWith("DrawWhiteTextureLightingOnly:", StringComparison.Ordinal) && entry.EndsWith(":True", StringComparison.Ordinal)));
            Assert.IsTrue(seen.Any(static entry => entry.StartsWith("ShowRoomOptions:", StringComparison.Ordinal) && entry.EndsWith(":False", StringComparison.Ordinal)));
            Assert.IsTrue(seen.Any(static entry => entry.StartsWith("ShowRoomOptions:", StringComparison.Ordinal) && entry.EndsWith(":True", StringComparison.Ordinal)));
        });
    }

    private static SurfaceRig StartRig()
    {
        var rig = SurfaceRig.Create();

        rig.Workspace.Undo.ClearAll();

        // The keys load on the thread of the window; the shortcut texts are there once they have.
        var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();

        UiPump.WaitUntil(() => shortcuts["Undo"].Length > 0, "the shortcut texts");
        SurfaceRig.Pump();

        return rig;
    }

    // ----- the walk -----

    private static void SelectSectors(SurfaceRig rig)
    {
        rig.Workspace.Selection.SelectRooms([rig.Handles.Hall]);
        rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 1, 2, 2), Arrow = ArrowType.EntireFace });
    }

    private static void ChangePortal(SurfaceRig rig, Action<PortalInstance> change)
    {
        change(rig.Handles.WallPortal);
        rig.Workspace.Document.AnnounceObjectChange(rig.Handles.WallPortal, ObjectChangeType.Change);
    }

    private static void SetClipboard(SurfaceRig rig, bool objects = false, bool sectors = false, bool rooms = false)
    {
        rig.Clipboard.Objects = objects;
        rig.Clipboard.Sectors = sectors;
        rig.Clipboard.Rooms = rooms;

        // What the window does when the system says that the clipboard changed.
        rig.Provider.GetRequiredService<CommandStateRelay>().NotifyClipboardChanged();
        rig.ToolbarOracle.NotifyClipboardChanged();
        rig.MenuOracle.UpdatePaste();
    }

    private static void SetFlags(SurfaceRig rig, bool value)
    {
        foreach (SettingDescriptor<bool> flag in ToolbarButtonRegistry.Specs.Select(static spec => spec.Flag).OfType<SettingDescriptor<bool>>())
            _ = rig.Workspace.Settings.SetAsync(flag, value).Result;

        foreach (var (_, flag) in ToolbarButtonRegistry.Specs.SelectMany(static spec => spec.Menu?.Items ?? []))
            _ = rig.Workspace.Settings.SetAsync(flag, value).Result;

        rig.Workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
    }

    private static void SetGame(SurfaceRig rig, TRVersion.Game game)
    {
        rig.Workspace.Level.Settings.GameVersion = game;
        rig.Workspace.Document.AnnounceGameVersionChange();
    }

    // ----- the comparison -----

    private static int CompareMenu(SurfaceRig rig, string step, List<string> mismatches)
    {
        SurfaceRig.Pump();

        var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();

        // First the state that the notices alone produced, with no menu opened: the old program set the state of the items from the events, and the search of the menu reads it while the menus are
        // closed. Opening the Edit menu would refresh the paste item and hide a trigger that is missing.
        foreach (SurfaceRig.MenuEntry entry in rig.Menu)
        {
            MenuItem real = entry.Item;
            MenuItem old = rig.MenuOracle.Item(entry.Command);
            string item = entry.Path + " > " + entry.Command;

            // The command is asked for the state that the item would show once its menu opens (WPF asks the command of an item again only while its menu is open), and the item itself is asked
            // for what it shows now: it follows the rule of the menu, so it is right while the menu is closed. It follows the rule of the table only, which equals what the command
            // says as long as no interactive command declares an availability of its own; a command that does will need the item to follow its command too.
            Check(mismatches, step, "menu", item, "enabled", old.IsEnabled, real.Command.CanExecute(null));
            Check(mismatches, step, "menu", item, "item enabled", old.IsEnabled, real.IsEnabled);
            Check(mismatches, step, "menu", item, "visibility", old.Visibility, real.Visibility);
        }

        Check(mismatches, step, "menu", "the separator of the step height items", "visibility", rig.MenuOracle.StepHeightSeparator.Visibility, StepHeightSeparator(rig).Visibility);

        // Then the menus open, which refreshes what the old program refreshed on opening: the paste item and the check marks.
        OpenMenus(rig);

        foreach (SurfaceRig.MenuEntry entry in rig.Menu)
        {
            string command = entry.Command;
            MenuItem real = entry.Item;
            MenuItem old = rig.MenuOracle.Item(command);
            CommandObj interactive = CommandHandler.GetCommand(command);
            string item = entry.Path + " > " + command;

            Check(mismatches, step, "menu", item, "enabled after opening", old.IsEnabled, real.Command.CanExecute(null));
            Check(mismatches, step, "menu", item, "item enabled after opening", old.IsEnabled, real.IsEnabled);
            Check(mismatches, step, "menu", item, "checked", old.IsChecked, real.IsChecked);
            Check(mismatches, step, "menu", item, "checkable", old.IsCheckable, real.IsCheckable);

            string header = interactive.Type == CommandType.Windows ? EditorSurfaceBindings.GetPanelName(interactive.Name) : interactive.FriendlyName;

            Check(mismatches, step, "menu", item, "header", header, real.Header?.ToString());
            Check(mismatches, step, "menu", item, "shortcut", shortcuts[command], real.InputGestureText);
            Check(mismatches, step, "menu", item, "command", command, (real.Command as SurfaceCommand)?.CommandId);
        }

        return rig.Menu.Count;
    }

    private static void OpenMenus(SurfaceRig rig)
    {
        // The old program read the paste item and the check marks when a menu opened; the real window gets the same event, which its handlers answer.
        foreach (string menu in new[] { "Edit", "View", "Window" })
        {
            MenuItem item = rig.Window.mainMenu.Items.OfType<MenuItem>().Single(top => top.Header as string == menu);

            item.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, item));
        }

        rig.MenuOracle.UpdatePaste();
        rig.MenuOracle.OpenViewMenu();
        rig.MenuOracle.OpenWindowMenu(rig.Menu.Select(static entry => entry.Command).Where(static command => CommandHandler.GetCommand(command).Type == CommandType.Windows), command => OldPanelShown(rig, command));

        SurfaceRig.Pump();
    }

    private static Separator StepHeightSeparator(SurfaceRig rig)
    {
        MenuItem transform = rig.Window.mainMenu.Items.OfType<MenuItem>().Single(static top => top.Header as string == "Transform");

        return transform.Items.OfType<Separator>().First();
    }

    // How the old window answered whether a panel is shown, on the same window.
    private static bool? OldPanelShown(SurfaceRig rig, string command)
    {
        LayoutState layout = rig.Workspace.Settings.Get(UiStateSettings.CurrentLayout);

        if (command == "ShowToolPalette")
        {
            FieldInfo field = typeof(MainWindow).GetField("_toolPalette", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("The window has no field _toolPalette.");
            object palette = field.GetValue(rig.Window) ?? throw new InvalidOperationException("The tool palette does not exist.");
            PropertyInfo shown = palette.GetType().GetProperty("IsShown") ?? throw new InvalidOperationException("The tool palette has no IsShown.");

            return shown.GetValue(palette) is true;
        }

        if (command == "ShowFlybyTimeline")
            return layout.ShowFlybyTimeline;

        if (command == "ShowStatistics")
            return layout.ShowStats;

        string name = command.StartsWith("Show", StringComparison.Ordinal) ? command[4..] : command;
        string contentId = char.ToLowerInvariant(name[0]) + name[1..];
        LayoutAnchorable? anchorable = rig.Window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(candidate => candidate.ContentId == contentId);

        return anchorable is null ? null : !anchorable.IsHidden;
    }

    private static void CompareToolbar(SurfaceRig rig, string step, List<string> mismatches)
    {
        SurfaceRig.Pump();

        var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();
        ToolBar toolBar = rig.Toolbar.ToolBarTray.ToolBars.Single();
        FrameworkElement[] items = [.. toolBar.Items.OfType<FrameworkElement>().Where(static item => item is not Separator)];

        Assert.AreEqual(ToolbarButtonRegistry.AllTokens.Count, items.Length, "The toolbar has a button for every token.");

        for (int i = 0; i < items.Length; i++)
        {
            ToolbarButtonRegistry.TryGet(ToolbarButtonRegistry.AllTokens[i], out ToolbarButtonSpec? spec);

            string where = spec.Token + " (" + spec.Command + ")";

            if (spec.Menu is { } menu)
            {
                ContextMenu dropdown = rig.Toolbar.FindMenu(spec.Token) ?? throw new InvalidOperationException($"The toolbar has no menu for {spec.Token}.");

                rig.ToolbarOracle.OpenMenu(menu);

                foreach (MenuItem real in dropdown.Items.OfType<MenuItem>())
                {
                    string command = EditorMenu.GetCommand(real) ?? throw new InvalidOperationException("An item of the dropdown has no command.");
                    MenuItem old = rig.ToolbarOracle.MenuItem(command);

                    Check(mismatches, step, "toolbar", spec.Token + " > " + command, "enabled", old.IsEnabled, real.Command.CanExecute(null));
                    Check(mismatches, step, "toolbar", spec.Token + " > " + command, "checked", old.IsChecked, real.IsChecked);
                    Check(mismatches, step, "toolbar", spec.Token + " > " + command, "checkable", old.IsCheckable, real.IsCheckable);
                    Check(mismatches, step, "toolbar", spec.Token + " > " + command, "command", command, (real.Command as SurfaceCommand)?.CommandId);
                    Check(mismatches, step, "toolbar", spec.Token + " > " + command, "shortcut", shortcuts[command], real.InputGestureText);
                }

                continue;
            }

            var button = (ButtonBase)items[i];
            ButtonBase old2 = rig.ToolbarOracle.Buttons[spec.Token];
            CommandObj interactive = CommandHandler.GetCommand(spec.Command);
            string shortcut = shortcuts[spec.Command];

            Check(mismatches, step, "toolbar", where, "can execute", old2.IsEnabled, button.Command.CanExecute(null));
            Check(mismatches, step, "toolbar", where, "enabled", old2.IsEnabled, button.IsEnabled);
            Check(mismatches, step, "toolbar", where, "command", spec.Command, (button.Command as SurfaceCommand)?.CommandId);
            Check(mismatches, step, "toolbar", where, "tool tip", shortcut.Length > 0 ? $"{interactive.FriendlyName} ({shortcut})" : interactive.FriendlyName, button.ToolTip as string);

            if (button is ToggleButton toggle)
                Check(mismatches, step, "toolbar", where, "checked", (old2 as ToggleButton)?.IsChecked == true, toggle.IsChecked == true);

            if (spec.Command == "Undo")
                Check(mismatches, step, "toolbar", where, "icon", IconSources.LoadLive(rig.ToolbarOracle.UndoIconKey), ((Image)button.Content).Source);
        }
    }

    private static void Check(List<string> mismatches, string step, string surface, string item, string property, object? expected, object? actual)
    {
        if (Equals(expected, actual) || s_acceptedDifferences.Contains($"{surface} | {item} | {property}"))
            return;

        mismatches.Add($"[{step}] {surface}: {item}: {property} was {expected} and is {actual}");
    }
}
