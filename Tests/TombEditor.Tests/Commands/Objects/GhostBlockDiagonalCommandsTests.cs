using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>
/// The diagonal buttons and their keys act on the selected ghost blocks when a ghost block was selected last, and on the selected sectors otherwise. An edit is one undo step for all of them.
/// </summary>
[TestClass]
[DoNotParallelize]
public class GhostBlockDiagonalCommandsTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    [DataRow("SetDiagonalFloorStep", true, false, false)]
    [DataRow("SetDiagonalCeilingStep", false, true, false)]
    [DataRow("SetDiagonalWall", true, true, true)]
    public void AButtonActsOnWhatWasSelectedLast(string command, bool floor, bool ceiling, bool wall)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance ghostBlock = Add(editor, 4, 4);
        Sector drawn = editor.Level.Rooms[0].Sectors[2, 2];
        ICommand button = HostedCommands.GetCommand(command, editor);
        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) };
        editor.SelectedObject = ghostBlock;

        button.Execute(null);

        Assert.AreEqual(floor, ghostBlock.Floor.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(ceiling, ghostBlock.Ceiling.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(wall, ghostBlock.HasWallHalf);
        Assert.AreEqual(DiagonalSplit.None, drawn.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.None, drawn.Ceiling.DiagonalSplit);
        (SectorSurface, SectorSurface, bool) shape = (ghostBlock.Floor, ghostBlock.Ceiling, ghostBlock.HasWallHalf);

        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 3, 2)) };
        button.Execute(null);

        Assert.AreEqual(shape, (ghostBlock.Floor, ghostBlock.Ceiling, ghostBlock.HasWallHalf), "The sectors were selected last.");
        Assert.AreEqual(floor, drawn.Floor.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(ceiling, drawn.Ceiling.DiagonalSplit != DiagonalSplit.None);
    }

    [TestMethod]
    [DataRow("SetFloor", "SetDiagonalFloorStep")]
    [DataRow("SetFloor", "SetDiagonalWall")]
    [DataRow("SetCeiling", "SetDiagonalCeilingStep")]
    [DataRow("SetCeiling", "SetDiagonalWall")]
    public void APlainButtonTakesTheDiagonalOffTheGhostBlocksThatWereSelectedLast(string plain, string diagonal)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance first = Add(editor, 4, 4);
        GhostBlockInstance second = Add(editor, 5, 4);
        Sector drawn = editor.Level.Rooms[0].Sectors[2, 2];
        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) };
        HostedCommands.GetCommand(diagonal, editor).Execute(null);
        Sector stepped = drawn.Clone();
        editor.UndoManager.Selection.SelectObjects([first, second]);
        HostedCommands.GetCommand(diagonal, editor).Execute(null);
        Assert.IsTrue(first.HasDiagonal && second.HasDiagonal);
        editor.UndoManager.ClearAll();

        HostedCommands.GetCommand(plain, editor).Execute(null);

        Assert.IsFalse(first.HasDiagonal || first.HasWallHalf || second.HasDiagonal || second.HasWallHalf);
        AssertDrawnShape(stepped, drawn, "The drawn sector stays.");

        editor.UndoManager.Undo();

        Assert.IsTrue(first.HasDiagonal && second.HasDiagonal);
        Assert.AreEqual(diagonal == "SetDiagonalWall", first.HasWallHalf);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "It was one undo step.");

        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 3, 2)) };
        HostedCommands.GetCommand(plain, editor).Execute(null);

        Assert.IsTrue(first.HasDiagonal, "The sectors were selected last.");
        Assert.AreEqual(DiagonalSplit.None, (plain == "SetFloor" ? drawn.Floor : drawn.Ceiling).DiagonalSplit);
    }

    [TestMethod]
    [DataRow("SetFloor", "SetDiagonalCeilingStep", "The floor of")]
    [DataRow("SetCeiling", "SetDiagonalFloorStep", "The ceiling of")]
    public void APlainButtonWithoutADiagonalToRemoveChangesNothing_AndTheUserIsTold(string plain, string diagonal, string start)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance ghostBlock = Add(editor, 4, 4);
        Sector drawn = editor.Level.Rooms[0].Sectors[2, 2];
        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) };
        HostedCommands.GetCommand("SetDiagonalWall", editor).Execute(null);
        editor.SelectedObject = ghostBlock;
        HostedCommands.GetCommand(diagonal, editor).Execute(null);
        editor.UndoManager.ClearAll();
        var messages = new List<string>();
        editor.EditorEventRaised += raised => messages.AddRange(raised is Editor.MessageEvent message ? [message.Message] : []);

        HostedCommands.GetCommand(plain, editor).Execute(null);

        Assert.IsTrue(ghostBlock.HasDiagonal);
        Assert.AreEqual(SectorType.Wall, drawn.Type);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        StringAssert.StartsWith(messages.Single(), start);
    }

    [TestMethod]
    public void AnEditOfSeveralGhostBlocksIsOneUndoStep()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance first = Add(editor, 2, 2);
        GhostBlockInstance second = Add(editor, 4, 4);
        editor.UndoManager.Selection.SelectObjects([first, second]);
        editor.UndoManager.ClearAll();

        editor.Service<GhostBlockDiagonalCommands>().Set(DiagonalTarget.Wall);
        DiagonalSplit split = first.Floor.DiagonalSplit;
        editor.Service<GhostBlockDiagonalCommands>().Turn(editor.Service<GhostBlockDiagonalCommands>().GetTargets(second));

        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreNotEqual(split, first.Floor.DiagonalSplit);
        Assert.AreEqual(first.Floor, second.Floor);

        editor.Service<GhostBlockDiagonalCommands>().Remove(editor.Service<GhostBlockDiagonalCommands>().GetTargets(first));
        Assert.IsFalse(first.HasDiagonal || second.HasDiagonal);

        editor.UndoManager.Undo();
        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreNotEqual(split, first.Floor.DiagonalSplit);

        editor.UndoManager.Undo();
        Assert.AreEqual(split, first.Floor.DiagonalSplit);

        editor.UndoManager.Undo();
        Assert.IsFalse(first.HasDiagonal || second.HasDiagonal || first.HasWallHalf || second.HasWallHalf);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();
        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreEqual(split, second.Ceiling.DiagonalSplit);
    }

    [TestMethod]
    public void InADrawnWallNothingIsSet_AndTheUserIsTold()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance ghostBlock = Add(editor, 4, 4);
        ghostBlock.Sector.Type = SectorType.Wall;
        ghostBlock.Sector.Floor.DiagonalSplit = ghostBlock.Sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        editor.SelectedObject = ghostBlock;
        editor.UndoManager.ClearAll();
        var messages = new List<string>();
        editor.EditorEventRaised += raised => messages.AddRange(raised is Editor.MessageEvent message ? [message.Message] : []);

        editor.Service<GhostBlockDiagonalCommands>().Set(DiagonalTarget.FloorStep);

        Assert.IsFalse(ghostBlock.HasDiagonal);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        StringAssert.Contains(messages.Single(), "drawn wall");
    }

    [TestMethod]
    public void AContextMenuOverAGhostBlockThatIsNotSelectedActsOnThatOneAlone()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance selected = Add(editor, 2, 2);
        GhostBlockInstance other = Add(editor, 4, 4);
        editor.SelectedObject = selected;

        CollectionAssert.AreEqual(new[] { other }, editor.Service<GhostBlockDiagonalCommands>().GetTargets(other).ToArray());
        CollectionAssert.AreEqual(new[] { selected }, editor.Service<GhostBlockDiagonalCommands>().GetTargets(selected).ToArray());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheKeysOfTheTwoHalvesOfAStepMoveThoseOfAGhostBlock(bool floor)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        GhostBlockInstance ghostBlock = Add(editor, 4, 4);
        editor.SelectedObject = ghostBlock;
        ghostBlock.SetDiagonalStep(floor);
        editor.UndoManager.ClearAll();
        DiagonalSplit split = Offsets().DiagonalSplit;
        int main = Offsets().GetHeight(split.GetMainCorner());

        Raise(editor, floor, step: true);

        Assert.AreEqual(Click, Offsets().GetHeight(split.GetApex()));
        Assert.AreEqual(main, Offsets().GetHeight(split.GetMainCorner()));

        Raise(editor, floor, step: false);

        Assert.AreEqual(Click, Offsets().GetHeight(split.GetApex()));
        Assert.AreEqual(main + Click, Offsets().GetHeight(split.GetMainCorner()));

        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.AreEqual(0, Offsets().GetHeight(split.GetApex()));
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        SectorSurface Offsets() => floor ? ghostBlock.Floor : ghostBlock.Ceiling;
    }

    [TestMethod]
    public void TheKeysOfTheStepHalfDoNothingToAGhostBlockWithoutADiagonalAndToAnotherObject()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        GhostBlockInstance ghostBlock = Add(editor, 4, 4);
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(editor.Level, camera);
        System.Numerics.Vector3 place = camera.Position;
        editor.UndoManager.ClearAll();

        editor.SelectedObject = ghostBlock;
        Raise(editor, floor: true, step: true);
        editor.SelectedObject = camera;
        Raise(editor, floor: true, step: true);

        Assert.AreEqual(default, ghostBlock.Floor);
        Assert.AreEqual(place, camera.Position);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static void AssertDrawnShape(Sector expected, Sector actual, string message)
        => Assert.AreEqual((expected.Type, expected.Floor, expected.Ceiling), (actual.Type, actual.Floor, actual.Ceiling), message);

    private static GhostBlockInstance Add(Editor editor, int x, int z)
    {
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(x, z) };
        editor.Level.Rooms[0].AddObject(editor.Level, ghostBlock);

        return ghostBlock;
    }

    private static void Raise(Editor editor, bool floor, bool step)
        => editor.Service<GeometryInteractiveCommands>().Raise(floor ? SectorVerticalPart.QA : SectorVerticalPart.WS, 1, smooth: false, oppositeDiagonal: step);
}
