using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Documents;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.Map2D;
using TombEditor.Features.StatisticsBar;
using TombEditor.Features.StatusBar;
using TombEditor.Features.Toolbar;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// How the 2D map, the status bar, the statistics bar, the toolbar and the flyby timeline react to a change of the state: in which order, how often and with which texts, and whether the map and the
/// toolbar are drawn or built anew.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class BarReactionTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    [TestMethod]
    public void TheMapAndTheBarsReactInTheirOrder_AndEachOnce() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        FixtureHandles handles = rig.Handles;
        var messenger = rig.Provider.GetRequiredService<IMessenger>();
        var log = new ReactionLog();

        var status = (StatusBarViewModel)rig.Window.statusBarView.DataContext;
        var statistics = workspace.MakePanel<StatisticsBarViewModel>();
        var timeline = (FlybyTimelineViewModel)rig.Window.flybyTimelineView.DataContext;
        Panel2DMap map = rig.Window.panel2DMap;
        object? menu = rig.Toolbar.FindMenu(ToolbarButtonRegistry.DrawObjectsToken);

        rig.Toolbar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        log.Follow("status", status);
        log.Follow("statistics", statistics);
        log.Follow("timeline", timeline);
        log.FollowCommandsAndItems("timeline", timeline);
        workspace.Hear(message => log.AddRange(HeardMessages.Lines(message)));

        workspace.Selection.SelectObject(null);
        SurfaceRig.Pump();
        Draw();
        menu = rig.Toolbar.FindMenu(ToolbarButtonRegistry.DrawObjectsToken);

        Step("another room is selected", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => workspace.Get<RoomNavigation>().SelectRooms([handles.Annex, handles.Upper]));
        Step("the first room is selected again", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Hall));
        Step("sectors are selected", () => workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 3) }));
        Step("a moveable is selected", () => workspace.Selection.SelectObject(handles.Door));
        Step("a ghost block is selected", () => workspace.Selection.SelectObject(handles.Ghost));
        Step("a ghost block changes", () => workspace.Document.AnnounceObjectChange(handles.Ghost!, ObjectChangeType.Change));
        Step("nothing is selected", () => workspace.Selection.SelectObject(null));
        Step("the name of the selected room changes", () =>
        {
            handles.Hall.Name = "Great hall";
            workspace.Document.AnnounceRoomPropertiesChange(handles.Hall);
        });
        Step("the properties of another room change", () => workspace.Document.AnnounceRoomPropertiesChange(handles.Annex));
        Step("the selected room moves", () =>
        {
            handles.Hall.Position += new VectorInt3(1, 0, 0);
            workspace.Document.AnnounceRoomPositionChange(handles.Hall);
        });
        Step("another room moves", () => workspace.Document.AnnounceRoomPositionChange(handles.Annex));
        Step("the geometry of the selected room changes", () => workspace.Document.AnnounceRoomGeometryChange(handles.Hall));
        Step("the geometry of another room changes", () => workspace.Document.AnnounceRoomGeometryChange(handles.Annex));
        Step("the sectors of the selected room change", () => workspace.Document.AnnounceRoomSectorPropertiesChange(handles.Hall));
        Step("the sectors of another room change", () => workspace.Document.AnnounceRoomSectorPropertiesChange(handles.Annex));
        Step("the list of rooms changes", workspace.Document.AnnounceRoomListChange);
        Step("a saved copy is written", () => messenger.Send(new AutoSaveCompletedMessage("bars.prj2", new DateTime(2000, 1, 2, 3, 4, 5), null)));
        Step("a saved copy cannot be written", () => messenger.Send(new AutoSaveCompletedMessage("bars.prj2", default, new IOException("The disk is full."))));
        Step("the level gets a file name", () =>
        {
            workspace.Level.Settings.LevelFilePath = @"C:\Levels\bars.prj2";
            workspace.Document.AnnounceFileName();
        });
        Step("the level has changes", () => workspace.Document.MarkChanged());
        Step("the step height changes", () =>
        {
            _ = workspace.Settings.SetAsync(GeneralSettings.StepHeight, 64).Result;
            workspace.Get<ISettingsAnnouncer>().AnnounceStepHeight(256, 64);
        });
        Step("the settings are applied", () => workspace.Get<ISettingsAnnouncer>().AnnounceApplied());
        Step("the settings of the toolbar are applied", () => workspace.Get<ISettingsAnnouncer>().AnnounceApplied(false, false, true));
        Step("the statistics are hidden", () =>
        {
            _ = workspace.Settings.SetAsync(UiStateSettings.CurrentLayout, workspace.Settings.Get(UiStateSettings.CurrentLayout) with { ShowStats = false }).Result;
            workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
        });
        Step("the map is shown", () => workspace.Modes.SwitchMode(EditorMode.Map2D));
        Step("another room is selected while the map is shown", () => workspace.Get<RoomNavigation>().SelectRoom(handles.Annex));
        Step("a room moves while the map is shown", () => workspace.Document.AnnounceRoomPositionChange(handles.Annex));
        Step("the geometry of a room changes while the map is shown", () => workspace.Document.AnnounceRoomGeometryChange(handles.Annex));
        Step("the list of rooms changes while the map is shown", workspace.Document.AnnounceRoomListChange);
        Step("an object is selected while the map is shown", () => workspace.Selection.SelectObject(handles.Statue));
        Step("the map is hidden", () => workspace.Modes.SwitchMode(EditorMode.Geometry));

        var first = new FlybyCameraInstance { Sequence = 7, Number = 0 };
        var second = new FlybyCameraInstance { Sequence = 7, Number = 1 };

        Step("flyby cameras are added", () =>
        {
            foreach (FlybyCameraInstance camera in new[] { first, second })
            {
                handles.Annex.AddObject(workspace.Level, camera);
                workspace.Document.AnnounceObjectChange(camera, ObjectChangeType.Add);
            }
        });
        Step("a flyby camera is selected", () => workspace.Selection.SelectObject(second));
        Step("a flyby camera changes", () =>
        {
            second.Speed = 3.0f;
            workspace.Document.AnnounceObjectChange(second, ObjectChangeType.Change);
        });
        Step("a flyby camera is removed", () =>
        {
            workspace.Selection.SelectObject(null);
            handles.Annex.RemoveObject(workspace.Level, second);
            workspace.Document.AnnounceObjectChange(second, ObjectChangeType.Remove, handles.Annex);
        });
        Step("the preview of a flyby starts", () => workspace.Get<ICameraRequests>().ToggleCameraPreview(true, first));
        Step("the preview of a flyby ends", () => workspace.Get<ICameraRequests>().ToggleCameraPreview(false));
        Step("the engine changes", workspace.Document.AnnounceGameVersionChange);
        Step("a second level opens", () => workspace.Open(FixtureLevel.CreateLevel().Level));
        Step("a third level opens, which is almost empty", () => workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4)));

        statistics.Cleanup();
        Golden.Verify(s_goldens, "BarReactions", log.ToString());

        void Step(string name, Action change)
        {
            log.Begin(name);
            change();

            // The pump draws what waits for it.
            bool isDrawn = !map.IsArrangeValid;

            SurfaceRig.Pump();

            if (isDrawn)
                log.Add("map is drawn");

            if (menu != rig.Toolbar.FindMenu(ToolbarButtonRegistry.DrawObjectsToken))
                log.Add("toolbar is built");

            menu = rig.Toolbar.FindMenu(ToolbarButtonRegistry.DrawObjectsToken);
            log.Add($"status: {status.SelectedRoomText} / {status.SelectionAreaText} / {status.SelectionSizeText} / {status.StepHintText} / {status.AutosaveFailed}");
            log.Add($"statistics: {string.Concat(statistics.Groups.SelectMany(static group => group).Select(static run => run.Text))} / {statistics.LimitWarning} / {statistics.IsVisible} {statistics.IsStatsVisible} {statistics.IsStepHeightVisible} {statistics.StepHeightIndex}");
            log.Add($"timeline: {timeline.SelectedSequence} of {string.Join(", ", timeline.AvailableSequences)} with {timeline.CameraList.Count}");
            Draw();
        }

        void Draw()
        {
            map.Measure(new Size(480.0, 400.0));
            map.Arrange(new Rect(0.0, 0.0, 480.0, 400.0));
        }
    });
}
