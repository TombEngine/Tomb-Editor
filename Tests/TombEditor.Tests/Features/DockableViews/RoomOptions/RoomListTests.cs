using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Tests.Surfaces;
using TombEditor.Tests.Undo;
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
            Level level = rig.Editor.Level;
            Room first = level.Rooms[0] ?? throw new InvalidOperationException("The fixture has a room in the first slot.");
            int rooms = level.ExistingRooms.Count();

            // The flip room of a room is deleted with it.
            int deleted = first.Versions.Count();

            Assert.IsTrue(rooms > deleted, "The fixture has other rooms.");

            EditorActions.DeleteRooms([first]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0], "The slot stays empty.");
            Assert.AreEqual(rooms - deleted, level.ExistingRooms.Count(), "No room was made.");
            Assert.AreSame(rig.Editor.SelectedRoom, level.Rooms[((RoomListItem)list.SelectedItem).Slot], "The list shows the selected room.");
        });
    }

    [TestMethod]
    public void DeletingAnotherRoomWithThePanelOpen_KeepsTheSelectedRoom()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Editor.Level;
            Room added = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Added");
            int slot = level.AssignRoomToFree(added);

            rig.Editor.RoomListChange();
            rig.Editor.SelectRoom(level.ExistingRooms.First(room => room != level.Rooms[0] && room != added));
            SurfaceRig.Pump();

            Room selected = rig.Editor.SelectedRoom;
            var selections = new List<Room>();

            rig.Editor.EditorEventRaised += obj =>
            {
                if (obj is Editor.SelectedRoomChangedEvent)
                    selections.Add(rig.Editor.SelectedRoom);
            };

            EditorActions.DeleteRooms([added]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[slot]);
            Assert.AreSame(selected, rig.Editor.SelectedRoom);
            Assert.AreEqual(0, selections.Count, "The first room is not selected for a moment either.");
            Assert.AreSame(selected, level.Rooms[((RoomListItem)list.SelectedItem).Slot]);
        });
    }

    [TestMethod]
    public void ASearchSelectsTheRoomItFinds_NotTheRoomAtItsPlaceInTheFilteredList()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            SearchableComboBox list = ConnectedList(rig);
            Level level = rig.Editor.Level;
            Room target = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Quartzvault");
            int slot = level.AssignRoomToFree(target);

            Assert.AreNotEqual(0, slot);

            rig.Editor.RoomListChange();
            SurfaceRig.Pump();

            int rooms = level.ExistingRooms.Count();

            list.SearchText = "Quartzvault";
            list.FindNext();
            SurfaceRig.Pump();

            Assert.AreEqual(1, list.Matches.Count, "Only the room that matches is listed.");
            Assert.AreSame(target, rig.Editor.SelectedRoom);
            Assert.AreEqual(rooms, level.ExistingRooms.Count(), "A search makes no room.");

            // The numbers of the empty slots match too, but a search goes to rooms only. More steps than rooms, so the search starts again from the first.
            list.ClearFilter();
            list.SearchText = "1";

            for (int step = 0; step <= rooms; step++)
            {
                list.FindNext();
                SurfaceRig.Pump();
            }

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
            Level level = rig.Editor.Level;

            EditorActions.DeleteRooms([level.Rooms[0]!]);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0]);

            Room selected = rig.Editor.SelectedRoom;
            var selections = new List<Room>();

            rig.Editor.EditorEventRaised += obj =>
            {
                if (obj is Editor.SelectedRoomChangedEvent change)
                    selections.Add(change.Current);
            };

            list.SearchText = "No room has this name";
            list.FindNext();
            list.FindNext();
            SurfaceRig.Pump();

            Assert.AreEqual(0, list.Matches.Count);

            list.ClearFilter(true);
            SurfaceRig.Pump();

            Assert.IsNull(level.Rooms[0], "No room is made.");
            Assert.AreSame(selected, rig.Editor.SelectedRoom);
            Assert.AreEqual(0, selections.Count);
            Assert.AreSame(selected, level.Rooms[((RoomListItem)list.SelectedItem).Slot]);
        });
    }

    [TestMethod]
    public void AWriteOfTheListWhileItsItemsAreReplacedMakesNoRoom_AndAChoiceOfAnEmptySlotDoes()
    {
        using var headless = new NoApplicationScope();
        using var editor = UndoTestSupport.CreateEditor();
        Level level = editor.Level;
        Room second = new(level, 4, 4, level.Settings.DefaultAmbientLight, "Second");

        level.Rooms[1] = second;

        var model = new RoomOptionsViewModel(editor, new LocalizationService());

        // A list box can select the first of its new items by itself.
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RoomOptionsViewModel.Rooms))
                model.SelectedRoom = model.Rooms[0];
        };

        EditorActions.DeleteRooms([level.Rooms[0]!]);

        Assert.IsNull(level.Rooms[0], "The slot stays empty.");
        Assert.AreSame(second, editor.SelectedRoom);
        Assert.AreEqual(1, model.SelectedRoom?.Slot);

        model.SelectedRoom = model.Rooms[0];

        Assert.IsNotNull(level.Rooms[0], "The user picked the empty slot.");
        Assert.AreSame(level.Rooms[0], editor.SelectedRoom);
        Assert.AreEqual(0, model.SelectedRoom?.Slot);
    }

    // The room list of the panel of the main window. The window is never shown, so WPF connects the bindings of the panel when the dispatcher runs.
    private static SearchableComboBox ConnectedList(SurfaceRig rig)
    {
        SurfaceRig.Pump();

        var view = (RoomOptionsView)rig.Window.FindName("roomOptionsView");
        var list = (SearchableComboBox)view.FindName("RoomSearchComboBox");

        Assert.AreEqual(rig.Editor.Level.Rooms.Length, list.Items.Count, "The list is connected to the level.");
        Assert.AreSame(rig.Editor.SelectedRoom, rig.Editor.Level.Rooms[((RoomListItem)list.SelectedItem).Slot], "The list is connected to the selection.");

        return list;
    }
}
