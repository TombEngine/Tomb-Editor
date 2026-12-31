using System.Numerics;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.ObjectList;

/// <summary>
/// The rows of the object list and the selection of the editor are one: several rows are the group that picking the objects in the 3D view makes, so the commands of the menus and the keys
/// act on all of them in one undo step, and what is selected elsewhere shows in the list.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectListViewModelTests
{
    [TestMethod]
    public void SeveralRowsAreTheGroupThatThe3DViewMakes_AndOneRowIsItsObject()
    {
        using var scenario = new RoomStructureScenario();
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, scenario.Camera, scenario.Light));

        var group = scenario.Workspace.Selected<ObjectGroup>();
        CollectionAssert.AreEquivalent(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light }, group.ToArray());
        Assert.AreSame(scenario.Camera, group.RootObject);
        Assert.IsFalse(list.EditObjectCommand.CanExecute(null));

        list.SelectRows(Rows(list, scenario.Light));

        Assert.AreSame(scenario.Light, scenario.Workspace.Selection.Object);
        Assert.IsTrue(list.EditObjectCommand.CanExecute(null));

        list.SelectRows([]);

        Assert.IsNull(scenario.Workspace.Selection.Object);
        Assert.IsFalse(list.DeleteObjectsCommand.CanExecute(null));
    }

    [TestMethod]
    public void ASelectionMadeElsewhereShowsItsRowsOfTheRoom()
    {
        using var scenario = new RoomStructureScenario();
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        scenario.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(scenario.Camera);
        scenario.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(scenario.Light);

        CollectionAssert.AreEquivalent(new ObjectInstance[] { scenario.Camera, scenario.Light }, Selected(list));

        // An object of another room joins the group: it has no row, and the group stays as it is.
        scenario.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(scenario.FarCamera);

        CollectionAssert.AreEquivalent(new ObjectInstance[] { scenario.Camera, scenario.Light }, Selected(list));
        Assert.AreEqual(3, scenario.Workspace.Selected<ObjectGroup>().Count());

        scenario.Workspace.Get<RoomNavigation>().SelectRoom(scenario.Room2);

        CollectionAssert.AreEqual(new ObjectInstance[] { scenario.FarCamera }, Selected(list));

        // Rows that the user selects replace everything that was selected.
        list.SelectRows(Rows(list, scenario.FarCamera));

        Assert.AreSame(scenario.FarCamera, scenario.Workspace.Selection.Object);
    }

    [TestMethod]
    public void TheDeleteCommandTakesEveryRow_AlsoThoseThatNoGroupHolds_InOneUndoStep()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, ghost, scenario.Camera, scenario.Light));
        scenario.AssertRoundTrip(() => CommandHandler.GetCommand("Delete").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>())));

        Assert.AreEqual(0, scenario.Room1.Objects.Count);
        Assert.AreEqual(0, scenario.Room1.GhostBlocks.Count());
        Assert.AreEqual(0, list.Objects.Count);
        Assert.AreEqual(0, list.SelectedItems.Count);
        Assert.IsNull(scenario.Workspace.Selection.Object);
    }

    [TestMethod]
    public void AMoveCommandTakesEveryRowThatCanMove_InOneUndoStep()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();
        Vector3 camera = scenario.Camera.Position;
        Vector3 light = scenario.Light.Position;
        var step = new Vector3(Level.SectorSizeUnit, 0, 0);

        list.SelectRows(Rows(list, scenario.Camera, scenario.Light, ghost));
        ObjectEntry[] rows = [.. list.Objects];

        CommandHandler.GetCommand("MoveObjectRight").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>()));

        Assert.AreEqual(camera + step, scenario.Camera.Position);
        Assert.AreEqual(light + step, scenario.Light.Position);
        CollectionAssert.AreEqual(rows, list.Objects, "A move keeps the rows, and with them the focus of the list.");
        CollectionAssert.AreEquivalent(new ObjectInstance[] { scenario.Camera, scenario.Light, ghost }, Selected(list));

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(camera, scenario.Camera.Position);
        Assert.AreEqual(light, scenario.Light.Position);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AnObjectThatLeavesTheRoomLeavesTheOtherRowsSelected()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, ghost, scenario.Light));
        scenario.Workspace.Get<ObjectDeletion>().Delete([scenario.Light]);

        CollectionAssert.AreEqual(new ObjectInstance[] { ghost }, Selected(list));
        CollectionAssert.AreEqual(new ObjectInstance[] { ghost }, scenario.Workspace.Undo.Selection.GetSingleObjects().ToArray());
    }

    [TestMethod]
    public void AMemberThatIsDeletedOnItsOwnLeavesTheSelection_AndTheNextDeleteTakesTheRestInOneUndoStep()
    {
        using var scenario = new RoomStructureScenario();
        var otherLight = new LightInstance(LightType.Point) { Position = new Vector3(7168.0f, 512.0f, 7168.0f) };
        scenario.Room1.AddObject(scenario.Level, otherLight);
        _ = scenario.Workspace.Settings.SetAsync(InterfaceSettings.WarnBeforeDeletingObjects, false).Result;
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, scenario.Light, otherLight, scenario.Camera));

        // The context menu of the 3D view deletes the clicked object alone.
        scenario.Workspace.Get<ObjectDeletion>().Delete([scenario.Light]);
        scenario.Workspace.Undo.ClearAll();

        CollectionAssert.AreEquivalent(new ObjectInstance[] { otherLight, scenario.Camera }, Selected(list));
        CollectionAssert.AreEquivalent(new ObjectInstance[] { otherLight, scenario.Camera }, scenario.Workspace.Undo.Selection.GetSingleObjects().ToArray());

        scenario.AssertRoundTrip(() => list.DeleteObjectsCommand.Execute(null));

        Assert.AreEqual(0, scenario.Room1.Objects.Count);
        Assert.IsNull(scenario.Workspace.Selection.Object);
    }

    [TestMethod]
    public void ALightThatIsLeftAloneIsSelectedAsItself()
    {
        using var scenario = new RoomStructureScenario();
        var otherLight = new LightInstance(LightType.Point) { Position = new Vector3(7168.0f, 512.0f, 7168.0f) };
        scenario.Room1.AddObject(scenario.Level, otherLight);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, scenario.Light, otherLight));
        scenario.Workspace.Get<ObjectDeletion>().Delete([scenario.Light]);

        CollectionAssert.AreEqual(new ObjectInstance[] { otherLight }, Selected(list));
        Assert.AreSame(otherLight, scenario.Workspace.Selection.Object, "The lighting panel shows the light only when it is selected as itself.");
    }

    [TestMethod]
    public void TheDeleteOfAGroupSelectsNoMemberOnTheWay()
    {
        using var scenario = new RoomStructureScenario();
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();
        var selected = new List<ObjectInstance>();

        list.SelectRows(Rows(list, scenario.Camera, scenario.Light));
        scenario.Workspace.Hear(raised =>
        {
            if (raised is ObjectSelectionChangedMessage change)
                selected.Add(change.Current);
        });
        scenario.Workspace.Get<ObjectDeletion>().Delete(scenario.Workspace.Undo.Selection.Objects);

        CollectionAssert.AreEqual(new ObjectInstance[] { null }, selected);
    }

    [TestMethod]
    public void SeveralGhostBlocksAreNeitherCopiedNorCut()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        GhostBlockInstance otherGhost = AddGhostBlock(scenario, 5);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();
        int messages = 0;

        list.SelectRows(Rows(list, ghost, otherGhost));
        scenario.Workspace.Hear(raised => messages += raised is NotificationPostedMessage ? 1 : 0);

        CommandHandler.GetCommand("Copy").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>()));
        CommandHandler.GetCommand("Cut").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>()));

        Assert.AreEqual(2, messages, "Each command says why it does nothing.");
        CollectionAssert.AreEquivalent(new[] { ghost, otherGhost }, scenario.Room1.GhostBlocks.ToArray());
        CollectionAssert.AreEqual(new ObjectInstance[] { ghost, otherGhost }, Selected(list));
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void TheRaiseCommandTakesEverySelectedGhostBlock_InOneUndoStep()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        GhostBlockInstance otherGhost = AddGhostBlock(scenario, 5);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, ghost, otherGhost));
        scenario.AssertRoundTrip(() => CommandHandler.GetCommand("RaiseQA1Click").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>())));

        Assert.AreEqual(scenario.Workspace.Document.IncrementReference, ghost.Floor.XnZn);
        Assert.AreEqual(scenario.Workspace.Document.IncrementReference, otherGhost.Floor.XnZn);
        CollectionAssert.AreEqual(new ObjectInstance[] { ghost, otherGhost }, Selected(list));

        // Beside an object that can move, the ghost blocks stay as they are.
        float height = scenario.Light.Position.Y;

        list.SelectRows(Rows(list, scenario.Light, ghost));
        CommandHandler.GetCommand("RaiseQA1Click").Execute(new CommandArgs(null, scenario.Workspace.Get<LevelSession>()));

        Assert.AreEqual(height + scenario.Workspace.Document.IncrementReference, scenario.Light.Position.Y);
        Assert.AreEqual(scenario.Workspace.Document.IncrementReference, ghost.Floor.XnZn);
    }

    [TestMethod]
    public void AResizedRoomHasRowsForItsNewGhostBlocks_WhichCanBeSelected()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, ghost));
        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(1, 1, 8, 8), true));

        ObjectInstance[] AllOfTheRoom() => [.. scenario.Room1.Objects, .. scenario.Room1.GhostBlocks];

        CollectionAssert.AreEquivalent(AllOfTheRoom(), list.Objects.Select(static row => row.Instance).ToArray());
        ObjectEntry row = list.Objects.Single(static row => row.Instance is GhostBlockInstance);
        Assert.AreNotSame(ghost, row.Instance, "The room has a copy now.");
        CollectionAssert.AreEqual(new[] { row.Instance }, Selected(list));

        list.SelectRows([]);
        list.SelectRows([row]);
        Assert.AreSame(row.Instance, scenario.Workspace.Selection.Object);

        scenario.Workspace.Undo.Undo();
        CollectionAssert.AreEquivalent(AllOfTheRoom(), list.Objects.Select(static other => other.Instance).ToArray());
    }

    [TestMethod]
    public void ASplitGhostBlockHasOneRow()
    {
        using var scenario = new RoomStructureScenario();
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();

        list.SelectRows(Rows(list, ghost));
        ObjectInstance copy = scenario.Workspace.Get<SectorObjectSplit>().Split(ghost, ghost.Area);

        Assert.AreEqual(1, list.Objects.Count(static row => row.Instance is GhostBlockInstance));
        CollectionAssert.AreEqual(new[] { copy }, Selected(list));

        scenario.Workspace.Undo.Undo();
        CollectionAssert.AreEqual(scenario.Room1.GhostBlocks.ToArray(), list.Objects.Select(static row => row.Instance).OfType<GhostBlockInstance>().ToArray());
    }

    [TestMethod]
    public void OnlyObjectsAndGhostBlocksHaveARow()
    {
        using var scenario = new RoomStructureScenario();
        var list = scenario.Workspace.MakePanel<ObjectListViewModel>();
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Camera, Target = scenario.Camera };

        scenario.Room1.AddObject(scenario.Level, trigger);
        scenario.Workspace.Document.AnnounceObjectChange(trigger, ObjectChangeType.Add);
        GhostBlockInstance ghost = AddGhostBlock(scenario);
        scenario.Workspace.Document.AnnounceObjectChange(ghost, ObjectChangeType.Add);

        CollectionAssert.AreEqual(new ObjectInstance[] { scenario.Camera, scenario.Light, ghost }, list.Objects.Select(static row => row.Instance).ToArray());
    }

    private static GhostBlockInstance AddGhostBlock(RoomStructureScenario scenario, int x = 4)
    {
        var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(x, 4) };

        scenario.Room1.AddObject(scenario.Level, ghost);

        return ghost;
    }

    private static ObjectEntry[] Rows(ObjectListViewModel list, params ObjectInstance[] instances)
        => [.. instances.Select(instance => list.Objects.Single(row => row.Instance == instance))];

    private static ObjectInstance[] Selected(ObjectListViewModel list)
        => [.. list.SelectedItems.Select(static row => row.Instance)];
}
