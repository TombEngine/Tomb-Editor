using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Commands;
using TombEditor.Controls.Panel3D;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// How the main window and the relay of the command states react to a change of the state: the title, the document in front, the toolbox of the object brush, the switches of the 3D view, the messages,
/// and the commands whose items are read again.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed partial class MainWindowReactionTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    [TestMethod]
    public void TheWindowReactsToEachChangeOnce() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        Editor editor = rig.Editor;
        FixtureHandles handles = rig.Handles;
        MainWindow window = rig.Window;
        var messenger = rig.Provider.GetRequiredService<IMessenger>();
        var log = new ReactionLog();
        var notices = new List<string>();
        var view = (Panel3D)window.panel3DHost.Child;
        var states = rig.Provider.GetRequiredService<InteractiveCommandStates>();
        FloatingToolbox brush = GetToolbox(window, "_objectBrushToolbox");

        rig.Host.Runner.CommandStateChanged += (_, e) => notices.Add(e.CommandId ?? "all");
        DependencyPropertyDescriptor.FromProperty(Window.TitleProperty, typeof(Window)).AddValueChanged(window, (_, _) => log.Add("title " + ReadTitle(window)));
        window.view2DDocument.PropertyChanged += (_, e) => LogActivation("2D", window.view2DDocument.IsActive, e.PropertyName);
        window.view3DDocument.PropertyChanged += (_, e) => LogActivation("3D", window.view3DDocument.IsActive, e.PropertyName);
        editor.EditorEventRaised += change => log.Add(change is Editor.MessageEvent message ? $"message {message.Type} {message.Message.ReplaceLineEndings(" ")}" : "event " + change.GetType().Name);

        // What the start of the window left waiting.
        Step("the window was made", static () => { });
        Step("the level has changes", () => editor.HasUnsavedChanges = true);
        Step("the level gets a file name", () =>
        {
            editor.Level.Settings.LevelFilePath = @"C:\Levels\window.prj2";
            editor.LevelFileNameChange();
        });
        Step("the level is saved", () => editor.HasUnsavedChanges = false);
        Step("the map is shown", () => editor.Mode = EditorMode.Map2D);
        Step("the 3D view is shown", () => editor.Mode = EditorMode.Geometry);
        Step("another mode of the 3D view", () => editor.Mode = EditorMode.Lighting);
        Step("objects are placed", () => editor.Mode = EditorMode.ObjectPlacement);
        Step("another tool", () => editor.Tool = new EditorTool { Tool = EditorToolType.Eraser });
        Step("objects are no longer placed", () => editor.Mode = EditorMode.Geometry);
        Step("a moveable is selected", () => editor.SelectedObject = handles.Door);
        Step("the moveables are hidden", () =>
        {
            Set(ViewportSettings.ShowMoveables, false);
            editor.ConfigurationChange();
        });
        Step("the moveables are shown", () =>
        {
            Set(ViewportSettings.ShowMoveables, true);
            Set(ViewportSettings.ShowPortals, true);
            editor.ConfigurationChange();
        });
        Step("a portal changes", () => editor.ObjectChange(handles.Door, ObjectChangeType.Change));
        Step("a sector is selected", () => editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(1, 1) });
        Step("another room is selected", () => editor.SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => editor.SelectRooms([handles.Annex, handles.Upper]));
        Step("the properties of a room change", () => editor.RoomPropertiesChange(handles.Annex));
        Step("the list of rooms changes", editor.RoomListChange);
        Step("an object is bookmarked", () => editor.BookmarkedObject = handles.Door);
        Step("the wads change", () => editor.LoadedWadsChange());
        Step("the textures change", () => editor.LoadedTexturesChange());
        Step("the sounds change", () => editor.LoadedSoundsCatalogsChange());
        Step("the engine changes", editor.GameVersionChange);
        Step("an undo step is made", () => editor.UndoManager.PushObjectCreated(handles.Statue));
        Step("the camera flies", () => editor.Service<TombEditor.Viewport.IViewportService>().SetFlyMode(true));
        Step("the camera lands", () => editor.Service<TombEditor.Viewport.IViewportService>().SetFlyMode(false));
        Step("a panel is toggled", () => editor.Service<TombEditor.Shell.IShellCommands>().ToggleToolWindow("ObjectList"));
        Step("the tool palette is toggled", () => editor.Service<TombEditor.Shell.IShellCommands>().ToggleToolWindow("ToolPalette"));
        Step("the timeline is toggled", () =>
        {
            LayoutState layout = editor.Settings.Get(UiStateSettings.CurrentLayout);

            _ = editor.Settings.SetAsync(UiStateSettings.CurrentLayout, layout with { ShowFlybyTimeline = !layout.ShowFlybyTimeline }).Result;
            editor.ConfigurationChange();
        });
        Step("a saved copy cannot be written", () => messenger.Send(new AutoSaveCompletedMessage("window.prj2", default, new IOException("The disk is full."))));
        Step("a second level opens", () => editor.Level = FixtureLevel.CreateLevel().Level);
        Step("the second level has changes", () => editor.HasUnsavedChanges = true);

        Golden.Verify(s_goldens, "MainWindowReactions", log.ToString());

        void Set(SettingDescriptor<bool> setting, bool value)
            => _ = editor.Settings.SetAsync(setting, value).Result;

        void LogActivation(string document, bool isActive, string? property)
        {
            if (property == "IsActive")
                log.Add($"{document} is active {isActive}");
        }

        void Step(string name, Action change)
        {
            log.Begin(name);
            notices.Clear();
            change();
            log.Add("before the turn ends: " + notices.Count);
            SurfaceRig.Pump();

            log.Add("commands: " + string.Join(", ", notices.GroupBy(static id => id).OrderBy(static group => group.Key, StringComparer.Ordinal).Select(static group => group.Key + (group.Count() > 1 ? " x" + group.Count() : string.Empty))));
            log.Add($"now: {ReadTitle(window)}, brush {brush.IsShown}, timeline {states.IsChecked("ShowFlybyTimeline")}, 2D {window.view2DDocument.IsActive}, 3D {window.view3DDocument.IsActive}, "
                + $"moveables {view.ShowMoveables}, portals {view.ShowPortals}, selected {editor.SelectedObject?.GetType().Name}");
        }
    });

    // The version of the product changes with each release.
    private static string ReadTitle(MainWindow window)
        => ProductVersion().Replace(window.Title, "Tomb Editor - ");

    [GeneratedRegex("^Tomb Editor .*? - ")]
    private static partial Regex ProductVersion();

    private static FloatingToolbox GetToolbox(MainWindow window, string field)
        => (FloatingToolbox)(typeof(MainWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(window) ?? throw new MissingFieldException(nameof(MainWindow), field));
}
