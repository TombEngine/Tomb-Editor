using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Tests.ExtensionHosting;
using TombLib.Extensions;
using TombLib.LevelData;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// Tools of extensions that change rooms while the button is held.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolRoomTests
{
    private const int SectorSize = RoomEditRig.SectorSize;

    [TestMethod]
    [Timeout(Patience)]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolThatBuildsARoomAtEachPoint_IsOneStep_AndEscapeTakesItBack(bool isCancelled)
    {
        List<LevelEditOutcome> outcomes = [];
        ILevelEdits? edits = null;
        Vector3 start = default;

        LevelTool tool = Tool("Build", async stroke =>
        {
            RoomId? last = null;

            await foreach (ToolPoint point in stroke.ReadAllAsync())
            {
                LevelChange[] changes = Build(point, start + new Vector3(0, 0, outcomes.Count * 4 * SectorSize), last, out RoomId made);

                last = made;
                outcomes.Add(await edits!.ApplyAsync(new LevelEdit("Room", changes)));
            }

            if (isCancelled)
                await Task.Delay(Timeout.Infinite, stroke.CancellationToken);
        });

        WithTools([tool], view =>
        {
            edits = view.Rig.Provider.GetForExtension<ILevelEdits>();
            start = view.Room.WorldPos - new Vector3(40 * SectorSize, 0, 0);

            Room pressed = view.Room;
            string before = view.Save();

            view.Choose(tool);
            view.User.IsDragging = view.User.IsDraggingWithLeftButton = true;
            view.Press(2, 2);
            view.Move(3, 2);
            view.Move(4, 2);
            view.Move(4, 4);
            view.WaitUntil(() => outcomes.Count == 4, "An edit for each point.");
            Assert.IsTrue(outcomes.All(static outcome => outcome.Kind == OutcomeKind.Done), string.Join("\n", outcomes));

            string after = view.Save();

            if (isCancelled)
            {
                view.Rig.Host.RunAsync(new CommandRunRequest("CancelAnyAction")).GetAwaiter().GetResult();
                Assert.IsTrue(before == view.Save(), "Escape");
            }

            view.Release(4, 4);
            view.User.IsDragging = view.User.IsDraggingWithLeftButton = false;
            view.WaitForWork();

            if (!isCancelled)
            {
                Assert.AreEqual("Build", view.Workspace.Undo.Bridge.NextUndoDescription);
                view.Workspace.Undo.Undo();
                Assert.IsTrue(before == view.Save(), "Undo");
                view.Workspace.Undo.Redo();
                Assert.IsTrue(after == view.Save(), "Redo");
                view.Workspace.Undo.Undo();
            }

            Assert.IsTrue(before == view.Save(), "The end");
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
            Assert.AreEqual(pressed, view.Workspace.Selection.Room);
            Assert.AreEqual(0, view.Errors.Count, string.Join(" ", view.Errors));
        });
    }

    // A room with a step, a trigger and an object, behind a portal to the one before, and a pit where the user points.
    private static LevelChange[] Build(ToolPoint point, Vector3 place, RoomId? before, out RoomId made)
    {
        made = RoomId.CreateNew();

        LevelChange[] changes =
        [
            new AddRoom(place, 6, 6, 1024) { Id = made },
            new ChangeSector(made, 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(256) } },
            new AddTrigger(made, new SectorArea(2, 2, 1, 1), new LevelTrigger { TargetType = LevelTriggerTargetType.FlipOn, Target = 1 }),
            new AddObject(LevelObjectKind.Memo, made, place + new Vector3(1.5f * SectorSize, 0, 1.5f * SectorSize)),
            new ChangeSector(point.Room, point.SectorX, point.SectorZ) { Floor = new SurfaceChange { Heights = new CornerHeights(-256) } }
        ];

        return before is { } other ? [.. changes, new AddPortal(made, PortalSide.South, new SectorArea(2, 0, 1, 1), other)] : changes;
    }
}
