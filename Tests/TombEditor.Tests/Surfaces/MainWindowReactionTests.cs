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
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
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
        Workspace workspace = rig.Workspace;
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
        workspace.Hear(message => log.AddRange(HeardMessages.Lines(message)));

        // What the start of the window left waiting.
        Step("the window was made", static () => { });
        Step("the level has changes", () => workspace.Document.MarkChanged());
        Step("the level gets a file name", () =>
        {
            workspace.Level.Settings.LevelFilePath = @"C:\Levels\window.prj2";
            workspace.Document.AnnounceFileName();
        });
        Step("the level is saved", () => workspace.Document.MarkSaved());
        Step("the map is shown", () => workspace.Modes.SwitchMode(EditorMode.Map2D));
        Step("the 3D view is shown", () => workspace.Modes.SwitchMode(EditorMode.Geometry));
        Step("another mode of the 3D view", () => workspace.Modes.SwitchMode(EditorMode.Lighting));
        Step("objects are placed", () => workspace.Modes.SwitchMode(EditorMode.ObjectPlacement));
        Step("another tool", () => workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Eraser }));
        Step("objects are no longer placed", () => workspace.Modes.SwitchMode(EditorMode.Geometry));
        Step("a moveable is selected", () => workspace.Selection.SelectObject(handles.Door));
        Step("the moveables are hidden", () =>
        {
            Set(ViewportSettings.ShowMoveables, false);
            workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        });
        Step("the moveables are shown", () =>
        {
            Set(ViewportSettings.ShowMoveables, true);
            Set(ViewportSettings.ShowPortals, true);
            workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        });
        Step("a portal changes", () => workspace.Document.AnnounceObjectChange(handles.Door, ObjectChangeType.Change));
        Step("a sector is selected", () => workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(1, 1) }));
        Step("another room is selected", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => workspace.Get<RoomNavigation>().SelectRooms([handles.Annex, handles.Upper]));
        Step("the properties of a room change", () => workspace.Document.AnnounceRoomPropertiesChange(handles.Annex));
        Step("the list of rooms changes", workspace.Document.AnnounceRoomListChange);
        Step("an object is bookmarked", () => workspace.Picks.SetBookmark(handles.Door));
        Step("the wads change", () => workspace.Document.AnnounceLoadedWadsChange());
        Step("the textures change", () => workspace.Document.AnnounceLoadedTexturesChange());
        Step("the sounds change", () => workspace.Document.AnnounceLoadedSoundCatalogsChange());
        Step("the engine changes", workspace.Document.AnnounceGameVersionChange);
        Step("an undo step is made", () => workspace.Undo.PushObjectCreated(handles.Statue));
        Step("the camera flies", () => workspace.Get<TombEditor.Viewport.IViewportService>().SetFlyMode(true));
        Step("the camera lands", () => workspace.Get<TombEditor.Viewport.IViewportService>().SetFlyMode(false));
        Step("a panel is toggled", () => workspace.Get<TombEditor.Shell.IShellCommands>().ToggleToolWindow("ObjectList"));
        Step("the tool palette is toggled", () => workspace.Get<TombEditor.Shell.IShellCommands>().ToggleToolWindow("ToolPalette"));
        Step("the timeline is toggled", () =>
        {
            LayoutState layout = workspace.Settings.Get(UiStateSettings.CurrentLayout);

            _ = workspace.Settings.SetAsync(UiStateSettings.CurrentLayout, layout with { ShowFlybyTimeline = !layout.ShowFlybyTimeline }).Result;
            workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        });
        Step("a saved copy cannot be written", () => messenger.Send(new AutoSaveCompletedMessage("window.prj2", default, new IOException("The disk is full."))));
        Step("a second level opens", () => workspace.Open(FixtureLevel.CreateLevel().Level));
        Step("the second level has changes", () => workspace.Document.MarkChanged());

        Golden.Verify(s_goldens, "MainWindowReactions", log.ToString());

        void Set(SettingDescriptor<bool> setting, bool value)
            => _ = workspace.Settings.SetAsync(setting, value).Result;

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
                + $"moveables {view.ShowMoveables}, portals {view.ShowPortals}, selected {workspace.Selection.Object?.GetType().Name}");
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
