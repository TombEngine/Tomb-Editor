using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The arrows of the slides and the marks of the illegal slopes are part of the drawn room, which the 3D view renews with <see cref="RoomSectorPropertiesChangedMessage"/>. So every undo and redo of
/// a ghost block, which is what Lara slides on, announces that change after it is done.
/// </summary>
[TestClass]
[DoNotParallelize]
public class GhostBlockSlideUndoTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly VectorInt2 s_place = new(4, 4);

    [TestMethod]
    public void MovingACorner()
        => AssertTheArrowsFollow(static workspace => Place(workspace, new GhostBlockInstance()), static workspace =>
        {
            workspace.Level.Rooms[0].GhostBlocks.Single().SelectedCorner = SectorEdge.XnZp;
            workspace.Get<GeometryInteractiveCommands>().Raise(SectorVerticalPart.QA, 4 * Click, false, false);
        });

    [TestMethod]
    public void AddingAndPasting()
        => AssertTheArrowsFollow(static _ => { }, static workspace => Place(workspace, Sloped()));

    [TestMethod]
    public void Deleting()
        => AssertTheArrowsFollow(static workspace => Place(workspace, Sloped()), static workspace => workspace.Get<ObjectDeletion>().Delete([.. workspace.Level.Rooms[0].GhostBlocks]));

    private static void AssertTheArrowsFollow(Action<Workspace> prepare, Action<Workspace> edit)
    {
        using Workspace workspace = Workspace.Create();

        prepare(workspace);
        workspace.Undo.ClearAll();
        Direction before = Arrow(workspace);

        edit(workspace);
        Direction after = Arrow(workspace);
        Assert.AreNotEqual(before, after, "The edit changes the slide.");

        Assert.AreEqual(before, ArrowDrawnAfter(workspace, workspace.Undo.Undo), "undo");
        Assert.AreEqual(before, Arrow(workspace), "undo");
        Assert.AreEqual(after, ArrowDrawnAfter(workspace, workspace.Undo.Redo), "redo");
        Assert.AreEqual(after, Arrow(workspace), "redo");
    }

    // Gets the arrow as it is when the view hears of the room for the last time.
    private static Direction? ArrowDrawnAfter(Workspace workspace, Action action)
    {
        Direction? drawn = null;

        void Draw(object message)
        {
            if (message is RoomSectorPropertiesChangedMessage changed && changed.Room == workspace.Level.Rooms[0])
                drawn = Arrow(workspace);
        }

        using (workspace.Hear(Draw))
            action();

        return drawn;
    }

    private static Direction Arrow(Workspace workspace)
        => SlideDirections.OfFloor(workspace.Level.Rooms[0], s_place)[0];

    private static void Place(Workspace workspace, GhostBlockInstance ghostBlock)
        => workspace.Get<ObjectServices>().Place(workspace.Level.Rooms[0], s_place, ghostBlock);

    private static GhostBlockInstance Sloped()
        => new() { Floor = new SectorSurface { XnZp = 4 * Click, XpZp = 4 * Click } };
}
