using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Commands.Navigation;
using TombEditor.Navigation;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Navigation group: the claim of Search and of the widening of a half selection, and <c>view.focus</c>: run by an agent, it selects the room, the area or the object that it names, asks
/// the 3D view to look at it, answers what is selected and where the camera looks, and makes no undo step.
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
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            Room room = editor.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var focusEvents = new List<FocusViewEvent>();

            editor.SelectedSectors = SectorSelection.None;
            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is FocusViewEvent focus)
                    focusEvents.Add(focus);
            };

            CommandRunResult result = RunAsAgent(rig, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 4, \"z1\": 5}}");
            FocusResult? answer = result.ReadValue<FocusResult>();
            ViewFocus expected = ViewFocus.OfArea(room, new RectangleInt2(2, 3, 4, 5));

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreSame(room, editor.SelectedRoom);
            Assert.AreEqual(new RectangleInt2(2, 3, 4, 5), editor.SelectedSectors.Bounds);
            Assert.AreEqual(1, focusEvents.Count, "The 3D view is asked once to move its camera.");
            Assert.AreEqual(expected, focusEvents[0].Focus);
            Assert.IsNotNull(answer);
            Assert.AreEqual(0, answer.Room);
            Assert.AreEqual(new Vector3(answer.CameraTarget.X, answer.CameraTarget.Y, answer.CameraTarget.Z), expected.Target);
            Assert.IsFalse(editor.UndoManager.UndoPossible, "A focus changes no level data.");
        });
    }

    [TestMethod]
    public void AFocusOnAnObjectSelectsItAndItsRoom_AndAFocusThatNamesBothAnObjectAndARoomIsRefused()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            Room room = editor.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var sink = new SinkInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) };

            room.AddObject(editor.Level, sink);
            sink.LuaName = "focus_sink";

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunAsAgent(rig, "{\"room\": 0, \"object\": {\"luaName\": \"focus_sink\"}}").Outcome);
            Assert.IsNull(editor.SelectedObject, "A refused focus selects nothing.");

            CommandRunResult result = RunAsAgent(rig, "{\"object\": {\"luaName\": \"focus_sink\"}}");
            FocusResult? answer = result.ReadValue<FocusResult>();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreSame(sink, editor.SelectedObject);
            Assert.AreSame(room, editor.SelectedRoom);
            Assert.IsNotNull(answer);
            Assert.IsNotNull(answer.Object);
            Assert.AreEqual(ViewFocus.OfObject(sink, room).Distance, answer.CameraDistance);
        });
    }

    private static CommandRunResult RunAsAgent(GroupHostRig rig, string argumentsJson)
        => rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(NavigationCommandIds.Focus, argumentsJson)).GetAwaiter().GetResult();
}
