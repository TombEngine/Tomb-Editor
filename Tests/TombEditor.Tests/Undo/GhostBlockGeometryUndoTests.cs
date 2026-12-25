using TombEditor.Commands;
using TombEditor.SectorEditing;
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
        AssertTheTurnIsUndone(editor => SetDiagonal(editor, target), editor => SetDiagonal(editor, target));
    }

    [TestMethod]
    public void TurningADiagonalWallIsUndoneTogetherWithItsGhostBlock()
        => AssertTheTurnIsUndone(editor => SetDiagonal(editor, DiagonalTarget.Wall), editor => SetDiagonal(editor, DiagonalTarget.Wall));

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TurningASectorWithTheMouseIsUndoneTogetherWithItsGhostBlock(bool floor)
        => AssertTheTurnIsUndone(_ => { }, editor => editor.Service<SectorGestures>().Turn(editor.Level.Rooms[0], new RectangleInt2(s_place, s_place), floor));

    [TestMethod]
    public void AGhostBlockThatTheEditLeavesAloneIsNotAnnounced()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        AddGhostBlock(editor, room);

        editor.UndoManager.PushGeometryChanged(room);
        room.Sectors[8, 8].Floor.SetHeight(Level.FullClickHeight);

        Assert.AreEqual(0, CountGhostBlockChanges(editor, editor.UndoManager.Undo));
    }

    [TestMethod]
    public void AnEditThatChangesOnlyTheGhostBlockOfASector_IsAStep()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        GhostBlockInstance ghostBlock = AddGhostBlock(editor, room);
        SectorSurface before = ghostBlock.Floor;
        editor.UndoManager.ClearAll();

        CollectionAssert.AreEqual(new[] { room }, editor.UndoManager.RecordGeometry([room], () => ghostBlock.Floor = new SectorSurface { XnZp = 1280 }).ToArray());

        editor.UndoManager.Undo();
        Assert.AreEqual(before, ghostBlock.Floor);
    }

    [TestMethod]
    public void AMoveMakesAnUndoStepOnlyWhenAVisibleCornerMoves()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        GhostBlockInstance ghostBlock = AddGhostBlock(editor, room);
        SectorSurface before = ghostBlock.Floor;
        Sector sector = room.Sectors[s_place.X, s_place.Y];

        void Raise(int clicks)
            => GeometryInteractiveCommands.Raise(new CommandArgs { Editor = editor, Window = null }, SectorVerticalPart.QA, clicks, false, false);

        sector.Type = SectorType.Wall;
        editor.SelectedObject = ghostBlock;
        ghostBlock.SelectedCorner = SectorEdge.XnZp;
        editor.UndoManager.ClearAll();

        // A full wall hides every corner.
        Raise(1);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.AreEqual(before, ghostBlock.Floor);

        // A diagonal wall hides the selected corner, so the three others move.
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        Raise(0);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        Raise(1);
        Assert.AreEqual(new SectorSurface { XnZp = 256, XpZp = 768, XpZn = 1024, XnZn = 1280 }, ghostBlock.Floor);

        editor.UndoManager.Undo();
        Assert.AreEqual(before, ghostBlock.Floor);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static void AssertTheTurnIsUndone(Action<Editor> prepare, Action<Editor> turn)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];

        prepare(editor);
        GhostBlockInstance ghostBlock = AddGhostBlock(editor, room);
        (SectorSurface Floor, SectorSurface Ceiling) before = (ghostBlock.Floor, ghostBlock.Ceiling);
        editor.UndoManager.ClearAll();

        turn(editor);
        (SectorSurface Floor, SectorSurface Ceiling) turned = (ghostBlock.Floor, ghostBlock.Ceiling);
        Assert.AreNotEqual(before, turned, "The edit turns the ghost block.");

        Assert.AreEqual(1, CountGhostBlockChanges(editor, editor.UndoManager.Undo));
        Assert.AreEqual(before, (ghostBlock.Floor, ghostBlock.Ceiling));

        Assert.AreEqual(1, CountGhostBlockChanges(editor, editor.UndoManager.Redo));
        Assert.AreEqual(turned, (ghostBlock.Floor, ghostBlock.Ceiling));

        editor.UndoManager.Undo();
        Assert.AreEqual(before, (ghostBlock.Floor, ghostBlock.Ceiling));
    }

    private static int CountGhostBlockChanges(Editor editor, Action action)
    {
        int count = 0;

        void Count(IEditorEvent raised)
        {
            if (raised is Editor.ObjectChangedEvent { Object: GhostBlockInstance })
                count++;
        }

        editor.EditorEventRaised += Count;
        action();
        editor.EditorEventRaised -= Count;

        return count;
    }

    private static void SetDiagonal(Editor editor, DiagonalTarget target)
        => SectorServices.For(editor).SetDiagonal(new SetDiagonalArguments(0, SectorRect.From(new RectangleInt2(s_place, s_place)), target));

    // Four different offsets on each surface, so that every turn shows.
    private static GhostBlockInstance AddGhostBlock(Editor editor, Room room)
    {
        var ghostBlock = new GhostBlockInstance
        {
            SectorPosition = s_place,
            Floor = new SectorSurface { XnZp = 256, XpZp = 512, XpZn = 768, XnZn = 1024 },
            Ceiling = new SectorSurface { XnZp = -256, XpZp = -512, XpZn = -768, XnZn = -1024 }
        };

        room.AddObject(editor.Level, ghostBlock);
        return ghostBlock;
    }
}
