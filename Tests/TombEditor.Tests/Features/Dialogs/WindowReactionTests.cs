using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.Features.Dialogs.Options;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Features.Dialogs;

/// <summary>
/// What an open window does when the state changes under it, such as by an agent, an undo or a file that is loaded again: every property that its view model announces, every change of a list, and
/// the events that the change ends in, in their order. A window that listens twice, or no longer, changes the golden.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WindowReactionTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    // The windows that wait for an answer of the user, with the object that is selected before.
    internal static readonly (string Command, TRVersion.Game Version, Func<FixtureHandles, ObjectInstance?> Object)[] s_modalWindows =
    [
        ("EditLevelSettings", TRVersion.Game.TombEngine, static _ => null),
        ("EditOptions", TRVersion.Game.TombEngine, static _ => null),
        ("RemapTexture", TRVersion.Game.TombEngine, static _ => null),
        ("CropRoom", TRVersion.Game.TombEngine, static _ => null),
        ("SelectRoomsByTags", TRVersion.Game.TombEngine, static _ => null),
        ("AddTrigger", TRVersion.Game.TombEngine, static handles => handles.Door),
        ("EditObjectTransform", TRVersion.Game.TombEngine, static handles => handles.Door),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.Door),
        ("EditObject", TRVersion.Game.TRNG, static handles => handles.Statue),
        ("EditObject", TRVersion.Game.TR2, static handles => AddSprite(handles.Hall)),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.Camera),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.FlybyFirst),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.Sink),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.SoundSource),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.Memo),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.Imported),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.SwitchTrigger),
        ("EditObject", TRVersion.Game.TombEngine, static handles => handles.WallPortal)
    ];

    // The windows that stay open while the user works on, in the order in which the test opens them.
    internal static readonly (string Command, Func<FixtureHandles, ObjectInstance?> Object)[] s_tools =
    [
        ("Search", static _ => null),
        ("SearchTextures", static _ => null),
        ("ApplyRoomProperties", static _ => null),
        ("SearchAndReplaceObjects", static handles => handles.Door),
        ("EditVolumeEventSets", static _ => null),
        ("EditAnimationRanges", static _ => null)
    ];

    [TestMethod]
    public void AModalWindowReactsToEachChangeOnce() => StaUiThread.Run(static () =>
    {
        using AppThemeService themes = ThemingTestHost.Create();
        using var rig = SurfaceRig.Create(configure: services => services.AddSingleton(themes));
        using var windows = new CommandWindows(rig);
        var log = new ReactionLog();
        FixtureHandles handles = rig.Handles;

        // The log hears each event before the windows do, because it is there first and stays.
        rig.Editor.EditorEventRaised += change => log.Add("event " + change.GetType().Name);

        foreach ((string command, TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject) in s_modalWindows)
            During(() => windows.Run(command), version, getObject, command);

        During(() => ((TexturePanelViewModel)rig.Window.texturePanelView.DataContext).BumpMapsCommand.Execute(null), TRVersion.Game.TR4, static _ => null, "the texture panel");
        During(() => ((TexturePanelViewModel)rig.Window.texturePanelView.DataContext).TextureSoundsCommand.Execute(null), TRVersion.Game.TR4, static _ => null, "the texture panel");

        Golden.Verify(s_goldens, "ModalWindowReactions", log.ToString());

        void During(Action open, TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject, string source)
        {
            log.Begin(source + ": its level opens");

            // Each window gets a level of its own.
            (Level level, handles) = FixtureLevel.CreateLevel(version);
            rig.Editor.Level = level;
            rig.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(4, 4) };
            rig.Editor.SelectedObject = getObject(handles);
            SurfaceRig.Pump();

            CommandWindows.During(open, source + " " + rig.Editor.SelectedObject?.GetType().Name, view =>
            {
                string name = view.GetType().Name;

                Follow(log, name, view.DataContext);

                foreach ((string step, Action change) in Changes(rig.Editor, handles))
                {
                    log.Begin(name + ": " + step);
                    change();
                    SurfaceRig.Pump();
                }

                log.Begin(name + ": it closes");
            });
        }
    });

    // A second start of the program hands its level to this one, which opens it and closes the windows, also the modal ones.
    [TestMethod]
    public void AModalWindowThatClosesAfterAnotherLevelOpened_LeavesThatLevelAlone() => StaUiThread.Run(static () =>
    {
        using AppThemeService themes = ThemingTestHost.Create();
        using var rig = SurfaceRig.Create(configure: services => services.AddSingleton(themes));
        using var windows = new CommandWindows(rig);
        var changed = new List<string>();

        foreach ((string command, TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject) in s_modalWindows)
        {
            (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(version);

            rig.Editor.Level = level;
            rig.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(4, 4) };
            rig.Editor.SelectedObject = getObject(handles);
            SurfaceRig.Pump();

            string name = command + " " + rig.Editor.SelectedObject?.GetType().Name;

            CommandWindows.During(() => windows.Run(command), name, _ =>
            {
                rig.Editor.Level = FixtureLevel.CreateLevel(version).Level;
                SurfaceRig.Pump();
            });

            if (rig.Editor.HasUnsavedChanges || rig.Editor.UndoManager.UndoPossible)
                changed.Add(name);
        }

        Assert.AreEqual(string.Empty, string.Join(", ", changed));
    });

    [TestMethod]
    [DataRow("EditGlobalEventSets")]
    [DataRow("EditObject")]
    [DataRow("")]
    public void TheOpenToolsReactToEachChangeOnce_InTheirOrder(string only) => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        using var windows = new CommandWindows(rig);
        var log = new ReactionLog();

        foreach ((string command, Func<FixtureHandles, ObjectInstance?> getObject) in only.Length == 0 ? s_tools : [(only, static handles => handles.BoxVolume)])
        {
            rig.Editor.SelectedObject = getObject(rig.Handles);

            DialogView view = windows.Open(command);

            Follow(log, view.GetType().Name, view.DataContext);
        }

        rig.Editor.EditorEventRaised += change => log.Add("event " + change.GetType().Name);

        FixtureHandles handles = rig.Handles;

        Run(string.Empty);
        (Level level, handles) = FixtureLevel.CreateLevel();
        Step("a second level opens", () => rig.Editor.Level = level);
        Run("the second level: ");
        Step("a third level opens, which is almost empty", () => rig.Editor.Level = Level.CreateSimpleLevel(TRVersion.Game.TR4));

        foreach (DialogView view in CommandWindows.OpenViews())
            Step(view.GetType().Name + " closes", () => CommandWindows.Close(view));

        Golden.Verify(s_goldens, "ToolWindowReactions" + only, log.ToString());

        void Run(string prefix)
        {
            foreach ((string step, Action change) in Changes(rig.Editor, handles))
                Step(prefix + step, change);
        }

        void Step(string step, Action change)
        {
            log.Begin(step);
            change();
            SurfaceRig.Pump();
        }
    });

    private static void Follow(ReactionLog log, string name, object model)
    {
        log.Follow(name, model);
        log.FollowCommandsAndItems(name, model);

        if (model is not OptionsWindowViewModel options)
            return;

        foreach (OptionItem item in options.Tabs.SelectMany(static tab => tab.Groups).SelectMany(static group => group.Items))
            item.PropertyChanged += (_, e) => log.Add($"{name} {item.Label}.{e.PropertyName}");
    }

    private static SpriteInstance AddSprite(Room room)
    {
        var sprite = new SpriteInstance();

        room.AddObject(room.Level, sprite);

        return sprite;
    }

    private static IEnumerable<(string Step, Action Change)> Changes(Editor editor, FixtureHandles handles)
    {
        var added = new SinkInstance();
        Room extra = new(editor.Level, 6, 6, editor.Level.Settings.DefaultAmbientLight, "Extra");

        yield return ("another room is selected", () => editor.SelectRoom(handles.Annex));
        yield return ("a second room is selected with it", () => editor.SelectRooms([handles.Annex, handles.Upper]));
        yield return ("the first room is selected again", () => editor.SelectRoom(handles.Hall));
        yield return ("sectors are selected", () => editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(3, 3) });
        yield return ("a static is selected", () => editor.SelectedObject = handles.Statue);
        yield return ("a volume is selected", () => editor.SelectedObject = handles.BoxVolume);
        yield return ("a light is selected", () => editor.SelectedObject = handles.Light);
        yield return ("nothing is selected", () => editor.SelectedObject = null);
        yield return ("an object is added", () =>
        {
            handles.Hall.AddObject(editor.Level, added);
            editor.ObjectChange(added, ObjectChangeType.Add);
        });
        yield return ("an object changes", () => editor.ObjectChange(added, ObjectChangeType.Change));
        yield return ("an object is removed", () =>
        {
            handles.Hall.RemoveObject(editor.Level, added);
            editor.ObjectChange(added, ObjectChangeType.Remove, handles.Hall);
        });
        yield return ("a room is added", () =>
        {
            editor.Level.Rooms[20] = extra;
            editor.RoomListChange();
        });
        yield return ("a room is removed", () =>
        {
            editor.Level.Rooms[20] = null;
            editor.RoomListChange();
        });
        yield return ("the properties of a room change", () => editor.RoomPropertiesChange(handles.Hall));
        yield return ("the geometry of a room changes", () => editor.RoomGeometryChange(handles.Hall));
        yield return ("a texture of a room changes", () => editor.RoomTextureChange(handles.Hall));
        yield return ("a texture is picked", () => editor.SelectedTexture = new TextureArea { Texture = handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16), DoubleSided = true });
        yield return ("the settings are applied", () =>
        {
            _ = editor.Settings.SetAsync(GeneralSettings.AllowMultipleInstances, !editor.Settings.Get(GeneralSettings.AllowMultipleInstances)).Result;
            editor.ConfigurationChange();
        });
        yield return ("the wads are loaded again", () => editor.LoadedWadsChange(false));
        yield return ("the sound catalogs are loaded again", () => editor.LoadedSoundsCatalogsChange(false));
        yield return ("the textures are loaded again", () => editor.LoadedTexturesChange(null, false));
        yield return ("the imported geometry is loaded again", () => editor.LoadedImportedGeometriesChange(false));
        yield return ("the script is loaded again", editor.LoadedScriptsChange);
        yield return ("the event sets change", editor.EventSetsChange);
        yield return ("the animated textures change", editor.AnimatedTexturesChange);
        yield return ("the engine changes", editor.GameVersionChange);
        yield return ("the level settings are replaced", () =>
        {
            TombLib.LevelData.LevelSettings settings = editor.Level.Settings.Clone();
            settings.GameEnableQuickStartFeature ^= true;
            editor.UpdateLevelSettings(settings);
        });
    }
}
