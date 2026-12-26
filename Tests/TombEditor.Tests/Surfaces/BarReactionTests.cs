using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.Map2D;
using TombEditor.Features.StatisticsBar;
using TombEditor.Features.StatusBar;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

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
        Editor editor = rig.Editor;
        FixtureHandles handles = rig.Handles;
        var messenger = rig.Provider.GetRequiredService<IMessenger>();
        var log = new ReactionLog();

        var status = (StatusBarViewModel)rig.Window.statusBarView.DataContext;
        var statistics = editor.MakePanel<StatisticsBarViewModel>();
        var timeline = (FlybyTimelineViewModel)rig.Window.flybyTimelineView.DataContext;
        Panel2DMap map = rig.Window.panel2DMap;
        object? menu = rig.Toolbar.DrawObjectsMenu;

        rig.Toolbar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        log.Follow("status", status);
        log.Follow("statistics", statistics);
        log.Follow("timeline", timeline);
        log.FollowCommandsAndItems("timeline", timeline);
        editor.EditorEventRaised += change => log.Add(change is Editor.MessageEvent message ? $"message {message.Type} {message.Message.ReplaceLineEndings(" ")}" : "event " + change.GetType().Name);

        editor.SelectedObject = null;
        SurfaceRig.Pump();
        Draw();
        menu = rig.Toolbar.DrawObjectsMenu;

        Step("another room is selected", () => editor.SelectRoom(handles.Annex));
        Step("a second room is selected with it", () => editor.SelectRooms([handles.Annex, handles.Upper]));
        Step("the first room is selected again", () => editor.SelectRoom(handles.Hall));
        Step("sectors are selected", () => editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 3) });
        Step("a moveable is selected", () => editor.SelectedObject = handles.Door);
        Step("a ghost block is selected", () => editor.SelectedObject = handles.Ghost);
        Step("a ghost block changes", () => editor.ObjectChange(handles.Ghost!, ObjectChangeType.Change));
        Step("nothing is selected", () => editor.SelectedObject = null);
        Step("the name of the selected room changes", () =>
        {
            handles.Hall.Name = "Great hall";
            editor.RoomPropertiesChange(handles.Hall);
        });
        Step("the properties of another room change", () => editor.RoomPropertiesChange(handles.Annex));
        Step("the selected room moves", () =>
        {
            handles.Hall.Position += new VectorInt3(1, 0, 0);
            editor.RoomPositionChange(handles.Hall);
        });
        Step("another room moves", () => editor.RoomPositionChange(handles.Annex));
        Step("the geometry of the selected room changes", () => editor.RoomGeometryChange(handles.Hall));
        Step("the geometry of another room changes", () => editor.RoomGeometryChange(handles.Annex));
        Step("the sectors of the selected room change", () => editor.RoomSectorPropertiesChange(handles.Hall));
        Step("the sectors of another room change", () => editor.RoomSectorPropertiesChange(handles.Annex));
        Step("the list of rooms changes", editor.RoomListChange);
        Step("a saved copy is written", () => messenger.Send(new AutoSaveCompletedMessage("bars.prj2", new DateTime(2000, 1, 2, 3, 4, 5), null)));
        Step("a saved copy cannot be written", () => messenger.Send(new AutoSaveCompletedMessage("bars.prj2", default, new IOException("The disk is full."))));
        Step("the level gets a file name", () =>
        {
            editor.Level.Settings.LevelFilePath = @"C:\Levels\bars.prj2";
            editor.LevelFileNameChange();
        });
        Step("the level has changes", () => editor.HasUnsavedChanges = true);
        Step("the step height changes", () =>
        {
            _ = editor.Settings.SetAsync(GeneralSettings.StepHeight, 64).Result;
            editor.StepHeightChange(256, 64);
        });
        Step("the settings are applied", () => editor.ConfigurationChange());
        Step("the settings of the toolbar are applied", () => editor.ConfigurationChange(false, false, true));
        Step("the statistics are hidden", () =>
        {
            _ = editor.Settings.SetAsync(UiStateSettings.CurrentLayout, editor.Settings.Get(UiStateSettings.CurrentLayout) with { ShowStats = false }).Result;
            editor.ConfigurationChange();
        });
        Step("the map is shown", () => editor.Mode = EditorMode.Map2D);
        Step("another room is selected while the map is shown", () => editor.SelectRoom(handles.Annex));
        Step("a room moves while the map is shown", () => editor.RoomPositionChange(handles.Annex));
        Step("the geometry of a room changes while the map is shown", () => editor.RoomGeometryChange(handles.Annex));
        Step("the list of rooms changes while the map is shown", editor.RoomListChange);
        Step("an object is selected while the map is shown", () => editor.SelectedObject = handles.Statue);
        Step("the map is hidden", () => editor.Mode = EditorMode.Geometry);

        var first = new FlybyCameraInstance { Sequence = 7, Number = 0 };
        var second = new FlybyCameraInstance { Sequence = 7, Number = 1 };

        Step("flyby cameras are added", () =>
        {
            foreach (FlybyCameraInstance camera in new[] { first, second })
            {
                handles.Annex.AddObject(editor.Level, camera);
                editor.ObjectChange(camera, ObjectChangeType.Add);
            }
        });
        Step("a flyby camera is selected", () => editor.SelectedObject = second);
        Step("a flyby camera changes", () =>
        {
            second.Speed = 3.0f;
            editor.ObjectChange(second, ObjectChangeType.Change);
        });
        Step("a flyby camera is removed", () =>
        {
            editor.SelectedObject = null;
            handles.Annex.RemoveObject(editor.Level, second);
            editor.ObjectChange(second, ObjectChangeType.Remove, handles.Annex);
        });
        Step("the preview of a flyby starts", () => editor.ToggleCameraPreview(true, first));
        Step("the preview of a flyby ends", () => editor.ToggleCameraPreview(false));
        Step("the engine changes", editor.GameVersionChange);
        Step("a second level opens", () => editor.Level = FixtureLevel.CreateLevel().Level);
        Step("a third level opens, which is almost empty", () => editor.Level = Level.CreateSimpleLevel(TRVersion.Game.TR4));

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

            if (menu != rig.Toolbar.DrawObjectsMenu)
                log.Add("toolbar is built");

            menu = rig.Toolbar.DrawObjectsMenu;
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
