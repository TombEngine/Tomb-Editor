using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.StatusBar;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// What the views of the main window show after a change that made one of them change the state again while the others had not heard of it yet: the level that opens, the first switch to the map, a kind of object
/// that is hidden. The order in which the views hear a change decides what they show then.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewReactionTests
{
    [TestMethod]
    public void ThePaletteShowsTheColorsOfTheTextureOfALevelThatOpens_AndTheColorsOfTheLevelWhenItHasNoTexture()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            PaletteGrid palette = rig.Window.paletteView.PaletteGridControl;
            var color = new ColorC(10, 200, 30);

            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.PaletteTextureSamplingMode, true).Result;
            rig.Workspace.Get<ISettingsAnnouncer>().AnnounceApplied();

            // The palette takes the colors of the level first, and the texture panel then picks the texture whose colors replace them.
            (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel();
            handles.Texture.Image.Palette.Add(color);
            rig.Workspace.Open(level);

            Assert.AreEqual(color, palette.Palette.Single());
            Assert.AreEqual(palette.SelectedColorC, rig.Workspace.Picks.PaletteColor, "A new light takes the color that the palette has selected.");

            Level untextured = Level.CreateSimpleLevel();
            rig.Workspace.Open(untextured);

            Assert.IsTrue(untextured.Settings.Palette.Count > 1);
            CollectionAssert.AreEqual(untextured.Settings.Palette, palette.Palette);
            Assert.AreEqual(palette.SelectedColorC, rig.Workspace.Picks.PaletteColor);
        });

    [TestMethod]
    public void TheHintOfTheMapStaysWhenTheMapOpens_AndIsShownThreeTimes()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var shown = new List<string>();

            rig.Workspace.Hear(change =>
            {
                if (change is NotificationPostedMessage message)
                    shown.Add(message.Text);
                else if (change is NotificationsClearedMessage)
                    shown.Add(string.Empty);
            });

            for (int count = 1; count <= 4; count++)
            {
                shown.Clear();
                rig.Workspace.Modes.SwitchMode(EditorMode.Map2D);

                Assert.IsTrue(rig.Window.view2DDocument.IsActive);
                Assert.AreEqual(Math.Min(count, 3), rig.Workspace.Settings.Get(UiStateSettings.Map2DHintShownCount));

                // The switch takes the message of the 3D view away before the map says how it is used, so the hint is what stays.
                if (count <= 3)
                    StringAssert.Contains(shown[^1], "depth probe");
                else
                    Assert.IsTrue(shown.All(string.IsNullOrEmpty));

                rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);

                Assert.IsTrue(rig.Window.view3DDocument.IsActive);
                Assert.AreEqual(string.Empty, shown[^1], "The hint of the map does not stay in the 3D view.");
            }
        });

    [TestMethod]
    public void HidingTheKindOfTheSelectedObjectDeselectsIt_InEveryView_AndHidingAnotherKindKeepsIt()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var list = (ObjectListViewModel)rig.Window.objectListView.DataContext;

            (SettingDescriptor<bool> Shown, ObjectInstance Selected, SettingDescriptor<bool> Other)[] kinds =
            [
                (ViewportSettings.ShowStatics, rig.Handles.Statue, ViewportSettings.ShowMoveables),
                (ViewportSettings.ShowMoveables, rig.Handles.Door, ViewportSettings.ShowStatics),
                (ViewportSettings.ShowOtherObjects, rig.Handles.Light, ViewportSettings.ShowVolumes),
                (ViewportSettings.ShowVolumes, rig.Handles.BoxVolume!, ViewportSettings.ShowOtherObjects),
                (ViewportSettings.ShowGhostBlocks, rig.Handles.Ghost, ViewportSettings.ShowStatics)
            ];

            foreach ((SettingDescriptor<bool> shown, ObjectInstance selected, SettingDescriptor<bool> other) in kinds)
            {
                rig.Workspace.Selection.SelectObject(selected);
                Show(rig, other, false);

                Assert.AreSame(selected, rig.Workspace.Selection.Object, other.Id);
                Assert.AreSame(selected, list.SelectedItems.Single().Instance, other.Id);

                Show(rig, shown, false);

                Assert.IsNull(rig.Workspace.Selection.Object, shown.Id);
                Assert.AreEqual(0, list.SelectedItems.Count, shown.Id);

                Show(rig, shown, true);
                Show(rig, other, true);
            }
        });

    [TestMethod]
    public void ALevelThatOpensHasTheFlybySequenceThatTheTimelineShows()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var timeline = (FlybyTimelineViewModel)rig.Window.flybyTimelineView.DataContext;

            // The timeline shows the same number in both levels, so its own choice does not change, and the new level gets it all the same.
            ushort? before = timeline.SelectedSequence;
            rig.Workspace.Open(FixtureLevel.CreateLevel().Level);

            Assert.IsNotNull(timeline.SelectedSequence);
            Assert.AreEqual(before, timeline.SelectedSequence);
            Assert.AreEqual(timeline.SelectedSequence, rig.Workspace.Picks.FlybySequence);

            rig.Workspace.Open(Level.CreateSimpleLevel());

            Assert.IsNull(timeline.SelectedSequence);
            Assert.IsNull(rig.Workspace.Picks.FlybySequence);
        });

    [TestMethod]
    public void ALevelThatOpensEndsThePreviewOfACameraOfTheOldLevel()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var viewport = rig.Provider.GetRequiredService<IViewportService>();

            rig.Workspace.Get<ICameraRequests>().ToggleCameraPreview(true, rig.Handles.Camera);

            Assert.AreEqual(CameraPreviewType.Static, viewport.CameraPreview);

            rig.Workspace.Open(FixtureLevel.CreateLevel().Level);

            Assert.AreEqual(CameraPreviewType.None, viewport.CameraPreview);
        });

    [TestMethod]
    public void AToolThatIsOpenedAfterOtherLevelsWereOpen_HearsAChangeAfterTheViewsOfTheWindow()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();

            // Every level that closes takes services with it that listened to the editor, which leaves room among the listeners for the ones that come later.
            for (int level = 0; level < 2; level++)
                rig.Workspace.Open(FixtureLevel.CreateLevel().Level);

            (Level current, FixtureHandles handles) = FixtureLevel.CreateLevel();
            rig.Workspace.Open(current);

            var status = (StatusBarViewModel)rig.Window.statusBarView.DataContext;
            var list = (ObjectListViewModel)rig.Window.objectListView.DataContext;
            var heard = new List<string>();
            var tools = new List<SearchWindowViewModel>();

            for (int count = 0; count < 6; count++)
            {
                var tool = rig.Workspace.MakeTool<SearchWindowViewModel>();

                tool.Scope = SearchWindowViewModel.ScopeMode.ObjectsInSelectedRooms;

                tool.Rows.CollectionChanged += (_, _) => heard.Add($"{status.SelectedRoomText.Contains(rig.Workspace.Room.Name, StringComparison.Ordinal)} {list.Objects.All(entry => entry.Instance.Room == rig.Workspace.Selection.Room)} {list.Objects.Count}");
                tools.Add(tool);
            }

            rig.Workspace.Get<RoomNavigation>().SelectRoom(handles.Annex);

            Assert.IsTrue(heard.Count >= tools.Count);
            Assert.AreEqual($"True True {list.Objects.Count}", string.Join('\n', heard.Distinct()), "Every tool hears of the room when the status bar and the object list show it.");

            var sink = new SinkInstance();

            heard.Clear();
            handles.Annex.AddObject(current, sink);
            rig.Workspace.Document.AnnounceObjectChange(sink, ObjectChangeType.Add);

            Assert.IsTrue(list.Objects.Any(entry => entry.Instance == sink));
            Assert.AreEqual(tools.Count, heard.Count);
            Assert.AreEqual($"True True {list.Objects.Count}", string.Join('\n', heard.Distinct()), "Every tool hears of the object when the object list shows it.");

            foreach (SearchWindowViewModel tool in tools)
                tool.Dispose();
        });

    private static void Show(SurfaceRig rig, SettingDescriptor<bool> kind, bool shown)
    {
        _ = rig.Workspace.Settings.SetAsync(kind, shown).Result;
        rig.Workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
    }
}
