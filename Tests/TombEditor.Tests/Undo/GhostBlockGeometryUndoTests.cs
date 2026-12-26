using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.SectorEditing;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Undo;

/// <summary>
/// An edit of the geometry that turns a sector turns the offsets of its ghost block too, so its undo step holds them: undo brings the offsets back and redo turns them again.
/// </summary>
[TestClass]
[DoNotParallelize]
public class GhostBlockGeometryUndoTests
{
    private static readonly VectorInt2 s_place = new(4, 4);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TurningADiagonalStepIsUndoneTogetherWithItsGhostBlock(bool ceiling)
    {
        DiagonalTarget target = ceiling ? DiagonalTarget.CeilingStep : DiagonalTarget.FloorStep;
        AssertTheTurnIsUndone(workspace => SetDiagonal(workspace, target), workspace => SetDiagonal(workspace, target));
    }

    [TestMethod]
    public void TurningADiagonalWallIsUndoneTogetherWithItsGhostBlock()
        => AssertTheTurnIsUndone(workspace => SetDiagonal(workspace, DiagonalTarget.Wall), workspace => SetDiagonal(workspace, DiagonalTarget.Wall));

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TurningASectorWithTheMouseIsUndoneTogetherWithItsGhostBlock(bool floor)
        => AssertTheTurnIsUndone(_ => { }, workspace => workspace.Get<SectorGestures>().Turn(workspace.Level.Rooms[0], new RectangleInt2(s_place, s_place), floor));

    [TestMethod]
    public void AGhostBlockThatTheEditLeavesAloneIsNotAnnounced()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        AddGhostBlock(workspace, room);

        workspace.Undo.PushGeometryChanged(room);
        room.Sectors[8, 8].Floor.SetHeight(Level.FullClickHeight);

        Assert.AreEqual(0, CountGhostBlockChanges(workspace, workspace.Undo.Undo));
    }

    [TestMethod]
    public void AnEditThatChangesOnlyTheGhostBlockOfASector_IsAStep()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        GhostBlockInstance ghostBlock = AddGhostBlock(workspace, room);
        SectorSurface before = ghostBlock.Floor;
        workspace.Undo.ClearAll();

        CollectionAssert.AreEqual(new[] { room }, workspace.Undo.RecordGeometry([room], () => ghostBlock.Floor = new SectorSurface { XnZp = 1280 }).ToArray());

        workspace.Undo.Undo();
        Assert.AreEqual(before, ghostBlock.Floor);
    }

    [TestMethod]
    public void AMoveMakesAnUndoStepOnlyWhenAVisibleCornerMoves()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        GhostBlockInstance ghostBlock = AddGhostBlock(workspace, room);
        SectorSurface before = ghostBlock.Floor;
        Sector sector = room.Sectors[s_place.X, s_place.Y];

        void Raise(int clicks)
            => workspace.Get<GeometryInteractiveCommands>().Raise(SectorVerticalPart.QA, clicks, false, false);

        sector.Type = SectorType.Wall;
        workspace.Selection.SelectObject(ghostBlock);
        ghostBlock.SelectedCorner = SectorEdge.XnZp;
        workspace.Undo.ClearAll();

        // A full wall hides every corner.
        Raise(1);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.AreEqual(before, ghostBlock.Floor);

        // A diagonal wall hides the selected corner, so the three others move.
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        Raise(0);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        Raise(1);
        Assert.AreEqual(new SectorSurface { XnZp = 256, XpZp = 768, XpZn = 1024, XnZn = 1280 }, ghostBlock.Floor);

        workspace.Undo.Undo();
        Assert.AreEqual(before, ghostBlock.Floor);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void AssertTheTurnIsUndone(Action<Workspace> prepare, Action<Workspace> turn)
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];

        prepare(workspace);
        GhostBlockInstance ghostBlock = AddGhostBlock(workspace, room);
        (SectorSurface Floor, SectorSurface Ceiling) before = (ghostBlock.Floor, ghostBlock.Ceiling);
        workspace.Undo.ClearAll();

        turn(workspace);
        (SectorSurface Floor, SectorSurface Ceiling) turned = (ghostBlock.Floor, ghostBlock.Ceiling);
        Assert.AreNotEqual(before, turned, "The edit turns the ghost block.");

        Assert.AreEqual(1, CountGhostBlockChanges(workspace, workspace.Undo.Undo));
        Assert.AreEqual(before, (ghostBlock.Floor, ghostBlock.Ceiling));

        Assert.AreEqual(1, CountGhostBlockChanges(workspace, workspace.Undo.Redo));
        Assert.AreEqual(turned, (ghostBlock.Floor, ghostBlock.Ceiling));

        workspace.Undo.Undo();
        Assert.AreEqual(before, (ghostBlock.Floor, ghostBlock.Ceiling));
    }

    private static int CountGhostBlockChanges(Workspace workspace, Action action)
    {
        int count = 0;

        void Count(object raised)
        {
            if (raised is ObjectChangedMessage { Object: GhostBlockInstance })
                count++;
        }

        using (workspace.Hear(Count))
            action();

        return count;
    }

    private static void SetDiagonal(Workspace workspace, DiagonalTarget target)
        => workspace.Get<UserSectorServices>().SetDiagonal(new SetDiagonalArguments(0, SectorRect.From(new RectangleInt2(s_place, s_place)), target));

    // Four different offsets on each surface, so that every turn shows.
    private static GhostBlockInstance AddGhostBlock(Workspace workspace, Room room)
    {
        var ghostBlock = new GhostBlockInstance
        {
            SectorPosition = s_place,
            Floor = new SectorSurface { XnZp = 256, XpZp = 512, XpZn = 768, XnZn = 1024 },
            Ceiling = new SectorSurface { XnZp = -256, XpZp = -512, XpZn = -768, XnZn = -1024 }
        };

        room.AddObject(workspace.Level, ghostBlock);
        return ghostBlock;
    }
}
