using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Navigation group: the claim of Search and of the widening of a half selection, and <c>view.focus</c>: run by an agent, it selects the room, the area or the object that it names, asks
/// the 3D view to look at it, answers what is selected and where the camera looks, and makes no undo step; <c>view.selection</c> reads the selection of the user without changing it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class NavigationCommandTests
{
    [TestMethod]
    public void TheGroupClaimsSearchAndTheWideningOfAHalfSelection()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<NavigationCommandContributor>(rig, ["Search", "WidenHalfSelection"]);
        });
    }

    [TestMethod]
    public void AFocusOnAnAreaSelectsTheRoomAndTheSectors_MovesTheCameraThere_AndMakesNoUndoStep()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            Room room = workspace.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var view = new RecordingCameraView();
            using IDisposable attachment = workspace.Get<CameraRequests>().Attach(view);

            workspace.Selection.SelectSectors(SectorSelection.None);

            CommandRunResult result = RunAsAgent(rig, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 4, \"z1\": 5}}");
            FocusResult? answer = result.ReadValue<FocusResult>();
            ViewFocus expected = ViewFocus.OfArea(room, new RectangleInt2(2, 3, 4, 5));

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreSame(room, workspace.Selection.Room);
            Assert.AreEqual(new RectangleInt2(2, 3, 4, 5), workspace.Selection.Sectors.Bounds);
            CollectionAssert.AreEqual(new[] { "focus" }, view.Requests, "The 3D view is asked once to move its camera.");
            Assert.AreEqual(expected, view.Focus);
            Assert.IsNotNull(answer);
            Assert.AreEqual(0, answer.Room);
            Assert.AreEqual(new Vector3(answer.CameraTarget.X, answer.CameraTarget.Y, answer.CameraTarget.Z), expected.Target);
            Assert.IsFalse(workspace.Undo.UndoPossible, "A focus changes no level data.");
        });
    }

    [TestMethod]
    public void AFocusOnAnObjectSelectsItAndItsRoom_AndAFocusThatNamesBothAnObjectAndARoomIsRefused()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            Room room = workspace.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var sink = new SinkInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) };

            room.AddObject(workspace.Level, sink);
            sink.LuaName = "focus_sink";

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunAsAgent(rig, "{\"room\": 0, \"object\": {\"luaName\": \"focus_sink\"}}").Outcome);
            Assert.IsNull(workspace.Selection.Object, "A refused focus selects nothing.");

            CommandRunResult result = RunAsAgent(rig, "{\"object\": {\"luaName\": \"focus_sink\"}}");
            FocusResult? answer = result.ReadValue<FocusResult>();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreSame(sink, workspace.Selection.Object);
            Assert.AreSame(room, workspace.Selection.Room);
            Assert.IsNotNull(answer);
            Assert.IsNotNull(answer.Object);
            Assert.AreEqual(ViewFocus.OfObject(sink, room).Distance, answer.CameraDistance);
        });
    }

    [TestMethod]
    public void TheSelectionIsReadWithoutChangingIt_TheSectorsAsAnAreaWithItsCells_AndAnObjectWithItsAddress()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            Room room = workspace.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var sink = new SinkInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) };
            var other = new SinkInstance { Position = new Vector3(3584.0f, 0.0f, 3584.0f) };

            room.AddObject(workspace.Level, sink);
            room.AddObject(workspace.Level, other);
            workspace.Selection.SelectRooms([room]);
            workspace.Selection.SelectSectors(new SectorSelection { Region = SectorRegion.FromRectangles([new RectangleInt2(2, 3, 4, 3), new RectangleInt2(2, 5, 2, 5)]) });

            SelectionResult sectors = ReadSelection(rig);

            Assert.AreEqual(0, sectors.Room);
            CollectionAssert.AreEqual(new[] { 0 }, sectors.Rooms.ToArray());
            Assert.AreEqual(new SectorRect(2, 3, 4, 5), sectors.Area, "The area is the bounds of the selected sectors.");
            Assert.IsNotNull(sectors.Cells, "The selection is not a whole rectangle, so its cells are listed.");
            Assert.AreEqual(4, sectors.Cells.Sum(static cell => (cell.X1 - cell.X0 + 1) * (cell.Z1 - cell.Z0 + 1)), "The cells cover the four selected sectors.");
            Assert.IsNull(sectors.Object);
            Assert.IsTrue(sectors.ShownIn3D);
            Assert.AreEqual(new RectangleInt2(2, 3, 4, 5), workspace.Selection.Sectors.Bounds, "The read leaves the selection as it was.");

            workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 2) });

            Assert.IsNull(ReadSelection(rig).Cells, "A whole rectangle is its area alone.");

            workspace.Selection.SelectObject(sink);

            SelectionResult single = ReadSelection(rig);
            ObjectResult described = workspace.Get<ObjectLookup>().Describe(sink);

            Assert.IsNotNull(single.Object);
            Assert.AreEqual(described.Object.Room, single.Object.Room);
            Assert.AreEqual(described.Object.Index, single.Object.Index);
            Assert.AreEqual(described.Fingerprint, single.ObjectFingerprint, "The fingerprint addresses the object in the objects commands.");
            Assert.AreNotEqual(sectors.Fingerprint, single.Fingerprint, "The fingerprint changes with the selection.");
            Assert.AreSame(sink, workspace.Selection.Object);

            workspace.Selection.SelectObject(new ObjectGroup([sink, other]));

            SelectionResult grouped = ReadSelection(rig);

            Assert.IsNull(grouped.Object, "A group is no single object.");
            Assert.IsNotNull(grouped.Group);
            Assert.AreEqual(2, grouped.Group.Count);
            Assert.AreEqual(0, grouped.MoreGrouped);
            Assert.IsFalse(workspace.Undo.UndoPossible, "A read changes no level data.");
        });
    }

    private static SelectionResult ReadSelection(GroupHostRig rig)
    {
        CommandRunResult result = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(NavigationCommandIds.Selection, null)).GetAwaiter().GetResult();

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);

        return result.ReadValue<SelectionResult>() ?? throw new InvalidOperationException("The read answers.");
    }

    private static CommandRunResult RunAsAgent(GroupHostRig rig, string argumentsJson)
        => rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(NavigationCommandIds.Focus, argumentsJson)).GetAwaiter().GetResult();
}
