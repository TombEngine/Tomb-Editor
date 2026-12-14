using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.Toolbar;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;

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
/// table says what changed on purpose; there is none now.
/// </para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class SurfaceParityTests
{
    // Differences from the old rules that were decided, as "step | surface | item | property": the reason is in the decision log of the surfaces step.
    private static readonly HashSet<string> s_acceptedDifferences = [];

    private static readonly (string Name, Action<SurfaceRig> Apply)[] s_steps =
    [
        ("the editor as it opens", static _ => { }),
        ("a room with a sector area selected", static rig => SelectSectors(rig)),
        ("a moveable selected", static rig => rig.Editor.SelectedObject = rig.Handles.Door),
        ("a static selected, with the sectors still selected", static rig => rig.Editor.SelectedObject = rig.Handles.Statue),
        ("a trigger selected, which is a sector based object", static rig => rig.Editor.SelectedObject = rig.Handles.SwitchTrigger),
        ("a ghost block selected, which is a sector based object that is spatial", static rig => rig.Editor.SelectedObject = rig.Handles.Ghost),
        ("a portal selected", static rig => rig.Editor.SelectedObject = rig.Handles.WallPortal),
        ("the portal made solid", static rig => ChangePortal(rig, portal => portal.Opacity = PortalOpacity.SolidFaces)),
        ("the portal made traversable", static rig => ChangePortal(rig, portal => portal.Opacity = PortalOpacity.TraversableFaces)),
        ("the portal made a mirror", static rig => ChangePortal(rig, portal => portal.Effect = PortalEffectType.ClassicMirror)),
        ("the portal made solid by its action", static _ => EditorActions.SetPortalOpacity(PortalOpacity.SolidFaces, UndoTestSupport.Owner)),
        ("the portal change undone", static rig => rig.Editor.UndoManager.Undo()),
        ("the object selection cleared", static rig => rig.Editor.SelectedObject = null),
        ("the 2D map", static rig => rig.Editor.Mode = EditorMode.Map2D),
        ("the 2D map with an object selected", static rig => rig.Editor.SelectedObject = rig.Handles.Statue),
        ("the texture mode", static rig => rig.Editor.Mode = EditorMode.FaceEdit),
        ("the lighting mode", static rig => rig.Editor.Mode = EditorMode.Lighting),
        ("the object placement mode", static rig => rig.Editor.Mode = EditorMode.ObjectPlacement),
        ("the geometry mode", static rig => rig.Editor.Mode = EditorMode.Geometry),
        ("the flip room selected", static rig => rig.Editor.SelectedRooms = [rig.Handles.Flipped]),
        ("the room that has a flip room selected", static rig => rig.Editor.SelectedRooms = [rig.Handles.Hall]),
        ("a flip room created", static rig =>
        {
            rig.Editor.SelectedRooms = [rig.Handles.Annex];
            EditorActions.AlternateRoomEnable(rig.Handles.Annex, 7);
        }),
        ("the flip room creation undone", static rig => rig.Editor.UndoManager.Undo()),
        ("the flip room creation redone", static rig => rig.Editor.UndoManager.Redo()),
        ("the flip room removed", static rig => EditorActions.AlternateRoomDisable(rig.Handles.Annex)),
        ("objects on the clipboard", static rig => SetClipboard(rig, objects: true)),
        ("sectors on the clipboard", static rig => SetClipboard(rig, sectors: true)),
        ("rooms on the clipboard", static rig => SetClipboard(rig, rooms: true)),
        ("rooms on the clipboard, in the 2D map", static rig =>
        {
            rig.Editor.Mode = EditorMode.Map2D;
            SetClipboard(rig, rooms: true);
        }),
        ("an empty clipboard", static rig =>
        {
            rig.Editor.Mode = EditorMode.Geometry;
            SetClipboard(rig);
        }),
        ("a step that can be undone", static rig => CommandHandler.GetCommand("FlattenFloor").Execute(new CommandArgs { Editor = rig.Editor })),
        ("a step that can be undone again", static rig => CommandHandler.GetCommand("FlattenCeiling").Execute(new CommandArgs { Editor = rig.Editor })),
        ("undo blocked by a tool that edits a copy", static rig => rig.UndoBlock = rig.Editor.UndoManager.BlockUndo("A tool is editing.")),
        ("the block released", static rig => rig.UndoBlock?.Dispose()),
        ("the step undone", static rig => rig.Editor.UndoManager.Undo()),
        ("draw flags switched on", static rig => SetFlags(rig, true)),
        ("draw flags switched off", static rig => SetFlags(rig, false)),
        ("the toolbar rebuilt", static rig => rig.Toolbar.BuildToolbar()),
        ("unsaved changes", static rig => rig.Editor.HasUnsavedChanges = true),
        ("no unsaved changes", static rig => rig.Editor.HasUnsavedChanges = false),
        ("no textures", static rig =>
        {
            rig.Editor.Level.Settings.Textures.Clear();
            rig.Editor.LoadedTexturesChange();
        }),
        ("a wad", static rig =>
        {
            rig.Editor.Level.Settings.Wads.Add(UndoTestSupport.CreateReferencedWad(new Wad2()));
            rig.Editor.LoadedWadsChange(false);
        }),
        ("a sound catalog", static rig =>
        {
            rig.Editor.Level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog());
            rig.Editor.LoadedSoundsCatalogsChange(false);
        }),
        ("a bookmarked object", static rig => rig.Editor.BookmarkedObject = rig.Handles.Door),
        ("the bookmark removed", static rig => rig.Editor.BookmarkedObject = null),
        ("a new level", static rig => rig.Editor.Level = Level.CreateSimpleLevel(TRVersion.Game.TR4)),
        ("a level of the second game", static rig => SetGame(rig, TRVersion.Game.TR2)),
        ("a level of the fourth game", static rig => SetGame(rig, TRVersion.Game.TR4)),
        ("a level of the extended engine of the fourth game", static rig => SetGame(rig, TRVersion.Game.TRNG)),
        ("a level of the first remaster", static rig => SetGame(rig, TRVersion.Game.TR1X)),
        ("a level of the fifth game", static rig => SetGame(rig, TRVersion.Game.TR5)),
        ("the step height controls for unsupported engines", static rig =>
        {
            rig.Editor.Configuration.Editor_EnableStepHeightControlsForUnsupportedEngines = true;
            rig.Editor.ConfigurationChange();
        }),
        ("a level of the new engine", static rig => SetGame(rig, TRVersion.Game.TombEngine)),
        ("a panel hidden", static rig => rig.Editor.ToggleToolWindow("RoomOptions")),
        ("the tool palette hidden", static rig => rig.Editor.ToggleToolWindow("ToolPalette")),
        ("the statistics switched off", static rig =>
        {
            rig.Editor.Configuration.Window_Layout.ShowStats = !rig.Editor.Configuration.Window_Layout.ShowStats;
            rig.Editor.ConfigurationChange();
        }),
        ("the panel shown again", static rig => rig.Editor.ToggleToolWindow("RoomOptions"))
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

            Assert.IsTrue(rig.Menu.Count >= 150, $"The window has {rig.Menu.Count} menu items that run a command; the walk is meant for the 150 of the survey.");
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

        rig.Editor.UndoManager.ClearAll();

        // The keys load on the thread of the window; the shortcut texts are there once they have.
        var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();

        UiPump.WaitUntil(() => shortcuts["Undo"].Length > 0, "the shortcut texts");
        SurfaceRig.Pump();

        return rig;
    }

    // ----- the walk -----

    private static void SelectSectors(SurfaceRig rig)
    {
        rig.Editor.SelectedRooms = [rig.Handles.Hall];
        rig.Editor.SelectedSectors = new SectorSelection { Area = new RectangleInt2(1, 1, 2, 2), Arrow = ArrowType.EntireFace };
    }

    private static void ChangePortal(SurfaceRig rig, Action<PortalInstance> change)
    {
        change(rig.Handles.WallPortal);
        rig.Editor.ObjectChange(rig.Handles.WallPortal, ObjectChangeType.Change);
    }

    private static void SetClipboard(SurfaceRig rig, bool objects = false, bool sectors = false, bool rooms = false)
    {
        rig.Clipboard.Objects = objects;
        rig.Clipboard.Sectors = sectors;
        rig.Clipboard.Rooms = rooms;

        // What the window does when the system says that the clipboard changed.
        rig.Provider.GetRequiredService<CommandStateRelay>().NotifyClipboardChanged();
        rig.ToolbarOracle.NotifyClipboardChanged();
    }

    private static void SetFlags(SurfaceRig rig, bool value)
    {
        Configuration configuration = rig.Editor.Configuration;

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs.Where(static spec => spec.ConfigFlag is not null))
            typeof(Configuration).GetProperty(spec.ConfigFlag!)!.SetValue(configuration, value);

        foreach (var (_, flag) in ToolbarButtonRegistry.DrawObjectsItems)
            typeof(Configuration).GetProperty(flag)!.SetValue(configuration, value);

        rig.Editor.ConfigurationChange();
    }

    private static void SetGame(SurfaceRig rig, TRVersion.Game game)
    {
        rig.Editor.Level.Settings.GameVersion = game;
        rig.Editor.GameVersionChange();
    }

    // ----- the comparison -----

    private static int CompareMenu(SurfaceRig rig, string step, List<string> mismatches)
    {
        OpenMenus(rig);

        var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();

        foreach (SurfaceRig.MenuEntry entry in rig.Menu)
        {
            string command = entry.Command ?? string.Empty;
            MenuItem real = entry.Item;
            MenuItem old = rig.MenuOracle.Item(command);
            CommandObj legacy = CommandHandler.GetCommand(command);

            // An item of a menu that was never opened is not loaded, and WPF hooks the command of an item when it loads, so its IsEnabled can be stale until the menu opens (the items of an
            // open menu load and read the command). What the item shows once its menu opens is what its command says now, so the command is what is compared; SurfaceHostTests checks a loaded item.
            Check(mismatches, step, "menu", entry.Path + " > " + command, "enabled", old.IsEnabled, real.Command.CanExecute(null));
            Check(mismatches, step, "menu", entry.Path + " > " + command, "item enabled", old.IsEnabled, real.IsEnabled);
            Check(mismatches, step, "menu", entry.Path + " > " + command, "visibility", old.Visibility, real.Visibility);
            Check(mismatches, step, "menu", entry.Path + " > " + command, "checked", old.IsChecked, real.IsChecked);
            Check(mismatches, step, "menu", entry.Path + " > " + command, "checkable", old.IsCheckable, real.IsCheckable);

            string header = legacy.Type == CommandType.Windows ? legacy.Name.Replace("Show", string.Empty).SplitCamelcase() : legacy.FriendlyName;

            Check(mismatches, step, "menu", entry.Path + " > " + command, "header", header, real.Header?.ToString());
            Check(mismatches, step, "menu", entry.Path + " > " + command, "shortcut", shortcuts[command], real.InputGestureText);
            Check(mismatches, step, "menu", entry.Path + " > " + command, "command", command, (real.Command as SurfaceCommand)?.CommandId);
        }

        // The divider of the step height items follows the two items.
        Check(mismatches, step, "menu", "the separator of the step height items", "visibility", rig.MenuOracle.StepHeightSeparator.Visibility, StepHeightSeparator(rig).Visibility);

        return rig.Menu.Count;
    }

    private static void OpenMenus(SurfaceRig rig)
    {
        SurfaceRig.Pump();

        // The old program read the paste item and the check marks when a menu opened; the real window gets the same event, which its handlers answer.
        foreach (string menu in new[] { "Edit", "View", "Window" })
        {
            MenuItem item = rig.Window.mainMenu.Items.OfType<MenuItem>().Single(top => top.Header as string == menu);

            item.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, item));
        }

        rig.MenuOracle.UpdatePaste();
        rig.MenuOracle.OpenViewMenu();
        rig.MenuOracle.OpenWindowMenu(rig.Menu.Where(static entry => CommandHandler.GetCommand(entry.Command!).Type == CommandType.Windows).Select(static entry => entry.Command!), command => OldPanelShown(rig, command));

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
        Configuration configuration = rig.Editor.Configuration;

        if (command == "ShowToolPalette")
        {
            object palette = typeof(MainWindow).GetField("_toolPalette", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Window)!;

            return (bool)palette.GetType().GetProperty("IsShown")!.GetValue(palette)!;
        }

        if (command == "ShowFlybyTimeline")
            return configuration.Window_Layout.ShowFlybyTimeline;

        if (command == "ShowStatistics")
            return configuration.Window_Layout.ShowStats;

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

            if (spec.Kind == ToolbarButtonKind.DrawObjectsMenu)
            {
                ContextMenu dropdown = rig.Toolbar.DrawObjectsMenu ?? throw new InvalidOperationException("The toolbar has no dropdown that draws objects.");

                rig.ToolbarOracle.OpenDrawObjectsMenu();

                foreach (MenuItem real in dropdown.Items.OfType<MenuItem>())
                {
                    string command = EditorMenu.GetCommand(real)!;
                    MenuItem old = rig.ToolbarOracle.DrawObjectsItem(command);

                    Check(mismatches, step, "toolbar", "draw objects > " + command, "enabled", old.IsEnabled, real.Command.CanExecute(null));
                    Check(mismatches, step, "toolbar", "draw objects > " + command, "checked", old.IsChecked, real.IsChecked);
                    Check(mismatches, step, "toolbar", "draw objects > " + command, "checkable", old.IsCheckable, real.IsCheckable);
                    Check(mismatches, step, "toolbar", "draw objects > " + command, "command", command, (real.Command as SurfaceCommand)?.CommandId);
                    Check(mismatches, step, "toolbar", "draw objects > " + command, "shortcut", shortcuts[command], real.InputGestureText);
                }

                continue;
            }

            var button = (ButtonBase)items[i];
            ButtonBase old2 = rig.ToolbarOracle.Buttons[spec.Token];
            CommandObj legacy = CommandHandler.GetCommand(spec.Command);
            string shortcut = shortcuts[spec.Command];

            Check(mismatches, step, "toolbar", where, "can execute", old2.IsEnabled, button.Command.CanExecute(null));
            Check(mismatches, step, "toolbar", where, "enabled", old2.IsEnabled, button.IsEnabled);
            Check(mismatches, step, "toolbar", where, "command", spec.Command, (button.Command as SurfaceCommand)?.CommandId);
            Check(mismatches, step, "toolbar", where, "tool tip", shortcut.Length > 0 ? $"{legacy.FriendlyName} ({shortcut})" : legacy.FriendlyName, button.ToolTip as string);

            if (button is ToggleButton toggle)
                Check(mismatches, step, "toolbar", where, "checked", (old2 as ToggleButton)?.IsChecked == true, toggle.IsChecked == true);

            if (spec.Command == "Undo")
                Check(mismatches, step, "toolbar", where, "icon", IconSources.LoadLive(rig.ToolbarOracle.UndoIconKey), ((Image)button.Content).Source);
        }
    }

    private static void Check(List<string> mismatches, string step, string surface, string item, string property, object? expected, object? actual)
    {
        if (Equals(expected, actual) || s_acceptedDifferences.Contains($"{step} | {surface} | {item} | {property}"))
            return;

        mismatches.Add($"[{step}] {surface}: {item}: {property} was {expected} and is {actual}");
    }
}
