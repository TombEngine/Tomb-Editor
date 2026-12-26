using DarkUI.WPF.CustomControls;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Features.DockableViews.RoomOptions;

/// <summary>
/// The room list of the Room Options panel follows the rooms of the level and never makes a room by itself: only a choice of an empty slot by the user makes one.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomListTests
{
    [TestMethod]
    public void DeletingTheRoomOfTheFirstSlotWithThePanelOpen_LeavesTheSlotEmpty()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Workspace.Level;
            Room first = level.Rooms[0] ?? throw new InvalidOperationException("The fixture has a room in the first slot.");
            int rooms = level.ExistingRooms.Count();

            // The flip room of a room is deleted with it.
            int deleted = first.Versions.Count();

            Assert.IsTrue(rooms > deleted, "The fixture has other rooms.");

            rig.Workspace.Get<RoomDeletion>().Delete([first]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0], "The slot stays empty.");
            Assert.AreEqual(rooms - deleted, level.ExistingRooms.Count(), "No room was made.");
            AssertShowsSelectedRoom(rig, list);
        });
    }

    [TestMethod]
    public void DeletingAnotherRoomWithThePanelOpen_KeepsTheSelectedRoom()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Workspace.Level;
            Room added = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Added");
            int slot = level.AssignRoomToFree(added);

            rig.Workspace.Document.AnnounceRoomListChange();
            rig.Workspace.Get<RoomNavigation>().SelectRoom(level.ExistingRooms.First(room => room != level.Rooms[0] && room != added));
            SurfaceRig.Pump();

            Room selected = rig.Workspace.Room;
            var selections = new List<Room>();

            rig.Workspace.Hear(obj =>
            {
                if (obj is RoomSelectionChangedMessage)
                    selections.Add(rig.Workspace.Room);
            });

            rig.Workspace.Get<RoomDeletion>().Delete([added]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[slot]);
            Assert.AreSame(selected, rig.Workspace.Selection.Room);
            Assert.AreEqual(0, selections.Count, "The first room is not selected for a moment either.");
            Assert.AreSame(selected, level.Rooms[((RoomListItem)list.SelectedItem).Slot]);
        });
    }

    [TestMethod]
    public void TheListShowsTheSelectedRoomOfEveryLevelThatIsOpened()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);

            foreach (TRVersion.Game version in new[] { TRVersion.Game.TRNG, TRVersion.Game.TombEngine, TRVersion.Game.TombEngine, TRVersion.Game.TR2 })
            {
                rig.Workspace.Open(Level.CreateSimpleLevel(version));
                SurfaceRig.Pump();
                AssertShowsSelectedRoom(rig, list);
            }
        });
    }

    [TestMethod]
    public void TheListShowsTheSelectedRoomWithItsNewName()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);

            rig.Workspace.Room.Name = "Renamed";
            rig.Workspace.Document.AnnounceRoomListChange();
            SurfaceRig.Pump();

            AssertShowsSelectedRoom(rig, list);
            Assert.AreEqual("0: Renamed", list.SelectedItem.ToString());
        });
    }

    [TestMethod]
    public void EveryBoxShowsItsEntry_AfterALevelOfAnEngineWithOtherEntriesIsOpened()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new RoomOptionsView();
            TestPanels.Of(rig.Workspace).Attach(view);

            using (new ShownView(view, width: 340.0, height: 700.0))
            {
                foreach (TRVersion.Game version in new[] { TRVersion.Game.TRNG, TRVersion.Game.TR2X, TRVersion.Game.TombEngine, TRVersion.Game.TR3X, TRVersion.Game.TRNG })
                {
                    Level level = Level.CreateSimpleLevel(version);
                    RoomProperties properties = level.Rooms[0].Properties;

                    properties.LightEffect = RoomLightEffect.Movement;
                    properties.Reverberation = 4;

                    if (version is TRVersion.Game.TRNG)
                    {
                        properties.Type = RoomType.Rain;
                        properties.TypeStrength = 1;
                    }

                    rig.Workspace.Open(level);
                    ShownView.Pump();

                    ComboBox[] boxes = [.. ShownView.Find<ComboBox>(view)];

                    Assert.AreEqual(6, boxes.Length);

                    foreach (ComboBox box in boxes)
                    {
                        Assert.AreNotEqual(-1, box.SelectedIndex, version.ToString());
                        Assert.AreEqual(box.Items[box.SelectedIndex], box.SelectedItem, version.ToString());
                        Assert.AreEqual(box.SelectedItem.ToString(), box.SelectionBoxItem?.ToString(), version.ToString());
                    }
                }
            }

            view.Cleanup();
        });
    }

    [TestMethod]
    public void ASearchSelectsTheRoomItFinds_NotTheRoomAtItsPlaceInTheFilteredList()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Workspace.Level;
            Room target = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Quartzvault");
            int slot = level.AssignRoomToFree(target);

            Assert.AreNotEqual(0, slot);

            rig.Workspace.Document.AnnounceRoomListChange();
            SurfaceRig.Pump();

            int rooms = level.ExistingRooms.Count();

            list.SearchText = "Quartzvault";
            Assert.AreEqual(1, list.Matches.Count, "Only the room that matches is listed.");
            Assert.AreNotSame(target, rig.Workspace.Selection.Room, "The search alone selects no room.");

            list.SelectedItem = list.Matches[0];
            SurfaceRig.Pump();

            Assert.AreSame(target, rig.Workspace.Selection.Room);
            Assert.AreEqual(rooms, level.ExistingRooms.Count(), "A search makes no room.");

            // The numbers of the empty slots match too, but a search goes to rooms only.
            list.SearchText = "1";
            SurfaceRig.Pump();

            Assert.AreEqual(rooms, level.ExistingRooms.Count(), "A search by number makes no room.");
            Assert.AreNotEqual(0, list.Matches.Count);
            Assert.IsTrue(list.Matches.Cast<RoomListItem>().All(item => level.Rooms[item.Slot] is not null), "The empty slots are not found.");

            list.ClearFilter(true);
        });
    }

    [TestMethod]
    public void ASearchThatFindsNothingLeavesTheFirstSlotEmpty_AndTheRoomSelected()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Workspace.Level;

            rig.Workspace.Get<RoomDeletion>().Delete([level.Rooms[0]!]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0]);

            Room selected = rig.Workspace.Room;
            var selections = new List<Room>();

            rig.Workspace.Hear(obj =>
            {
                if (obj is RoomSelectionChangedMessage change)
                    selections.Add(change.Current[0]);
            });

            list.SearchText = "No room has this name";
            SurfaceRig.Pump();
            Assert.AreEqual(0, list.Matches.Count);

            list.ClearFilter(true);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0], "No room is made.");
            Assert.AreSame(selected, rig.Workspace.Selection.Room);
            Assert.AreEqual(0, selections.Count);
            Assert.AreSame(selected, level.Rooms[((RoomListItem)list.SelectedItem).Slot]);
        });
    }

    [TestMethod]
    public void AWriteOfTheListWhileItsItemsAreReplacedMakesNoRoom_AndAChoiceOfAnEmptySlotDoes()
    {
        using var headless = new NoApplicationScope();
        using var workspace = Workspace.Create();
        Level level = workspace.Level;
        Room second = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Second");

        level.Rooms[1] = second;

        var model = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        // A list box can select the first of its new items by itself.
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RoomOptionsViewModel.Rooms))
                model.SelectedRoom = model.Rooms[0];
        };

        workspace.Get<RoomDeletion>().Delete([level.Rooms[0]!]);

        Assert.IsNull(level.Rooms[0], "The slot stays empty.");
        Assert.AreSame(second, workspace.Selection.Room);
        Assert.AreEqual(1, model.SelectedRoom?.Slot);

        model.SelectedRoom = model.Rooms[0];

        Assert.IsNotNull(level.Rooms[0], "The user picked the empty slot.");
        Assert.AreSame(level.Rooms[0], workspace.Selection.Room);
        Assert.AreEqual(0, model.SelectedRoom?.Slot);
    }

    // The room list of the panel of the main window. The window is never shown, so WPF connects the bindings of the panel when the dispatcher runs.
    // The box shows the item at its place: with an item and no place it is empty.
    private static void AssertShowsSelectedRoom(SurfaceRig rig, SearchableComboBox list)
    {
        Assert.AreEqual(Array.IndexOf(rig.Workspace.Level.Rooms, rig.Workspace.Room), list.SelectedIndex);
        Assert.AreEqual(list.Items[list.SelectedIndex], list.SelectedItem);
    }

    private static SearchableComboBox ConnectedList(SurfaceRig rig)
    {
        SurfaceRig.Pump();

        var view = (RoomOptionsView)rig.Window.FindName("roomOptionsView");
        var list = (SearchableComboBox)view.FindName("RoomSearchComboBox");

        Assert.AreEqual(rig.Workspace.Level.Rooms.Length, list.Items.Count, "The list is connected to the level.");
        Assert.AreSame(rig.Workspace.Selection.Room, rig.Workspace.Level.Rooms[((RoomListItem)list.SelectedItem).Slot], "The list is connected to the selection.");

        return list;
    }
}
