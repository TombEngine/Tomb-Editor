using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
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
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance ghostBlock = Add(workspace, 4, 4);
        Sector drawn = workspace.Level.Rooms[0].Sectors[2, 2];
        ICommand button = HostedCommands.GetCommand(command, workspace.Get<ILevelSessionHost>());
        workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) });
        workspace.Selection.SelectObject(ghostBlock);

        button.Execute(null);

        Assert.AreEqual(floor, ghostBlock.Floor.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(ceiling, ghostBlock.Ceiling.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(wall, ghostBlock.HasWallHalf);
        Assert.AreEqual(DiagonalSplit.None, drawn.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.None, drawn.Ceiling.DiagonalSplit);
        (SectorSurface, SectorSurface, bool) shape = (ghostBlock.Floor, ghostBlock.Ceiling, ghostBlock.HasWallHalf);

        workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 3, 2)) });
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
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance first = Add(workspace, 4, 4);
        GhostBlockInstance second = Add(workspace, 5, 4);
        Sector drawn = workspace.Level.Rooms[0].Sectors[2, 2];
        workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) });
        HostedCommands.GetCommand(diagonal, workspace.Get<ILevelSessionHost>()).Execute(null);
        Sector stepped = drawn.Clone();
        workspace.Undo.Selection.SelectObjects([first, second]);
        HostedCommands.GetCommand(diagonal, workspace.Get<ILevelSessionHost>()).Execute(null);
        Assert.IsTrue(first.HasDiagonal && second.HasDiagonal);
        workspace.Undo.ClearAll();

        HostedCommands.GetCommand(plain, workspace.Get<ILevelSessionHost>()).Execute(null);

        Assert.IsFalse(first.HasDiagonal || first.HasWallHalf || second.HasDiagonal || second.HasWallHalf);
        AssertDrawnShape(stepped, drawn, "The drawn sector stays.");

        workspace.Undo.Undo();

        Assert.IsTrue(first.HasDiagonal && second.HasDiagonal);
        Assert.AreEqual(diagonal == "SetDiagonalWall", first.HasWallHalf);
        Assert.IsFalse(workspace.Undo.UndoPossible, "It was one undo step.");

        workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 3, 2)) });
        HostedCommands.GetCommand(plain, workspace.Get<ILevelSessionHost>()).Execute(null);

        Assert.IsTrue(first.HasDiagonal, "The sectors were selected last.");
        Assert.AreEqual(DiagonalSplit.None, (plain == "SetFloor" ? drawn.Floor : drawn.Ceiling).DiagonalSplit);
    }

    [TestMethod]
    [DataRow("SetFloor", "SetDiagonalCeilingStep", "The floor of")]
    [DataRow("SetCeiling", "SetDiagonalFloorStep", "The ceiling of")]
    public void APlainButtonWithoutADiagonalToRemoveChangesNothing_AndTheUserIsTold(string plain, string diagonal, string start)
    {
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance ghostBlock = Add(workspace, 4, 4);
        Sector drawn = workspace.Level.Rooms[0].Sectors[2, 2];
        workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) });
        HostedCommands.GetCommand("SetDiagonalWall", workspace.Get<ILevelSessionHost>()).Execute(null);
        workspace.Selection.SelectObject(ghostBlock);
        HostedCommands.GetCommand(diagonal, workspace.Get<ILevelSessionHost>()).Execute(null);
        workspace.Undo.ClearAll();
        var messages = new List<string>();
        workspace.Hear(raised => messages.AddRange(raised is NotificationPostedMessage message ? [message.Text] : []));

        HostedCommands.GetCommand(plain, workspace.Get<ILevelSessionHost>()).Execute(null);

        Assert.IsTrue(ghostBlock.HasDiagonal);
        Assert.AreEqual(SectorType.Wall, drawn.Type);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        StringAssert.StartsWith(messages.Single(), start);
    }

    [TestMethod]
    public void AnEditOfSeveralGhostBlocksIsOneUndoStep()
    {
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance first = Add(workspace, 2, 2);
        GhostBlockInstance second = Add(workspace, 4, 4);
        workspace.Undo.Selection.SelectObjects([first, second]);
        workspace.Undo.ClearAll();

        workspace.Get<GhostBlockDiagonalCommands>().Set(DiagonalTarget.Wall);
        DiagonalSplit split = first.Floor.DiagonalSplit;
        workspace.Get<GhostBlockDiagonalCommands>().Turn(workspace.Get<GhostBlockDiagonalCommands>().GetTargets(second));

        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreNotEqual(split, first.Floor.DiagonalSplit);
        Assert.AreEqual(first.Floor, second.Floor);

        workspace.Get<GhostBlockDiagonalCommands>().Remove(workspace.Get<GhostBlockDiagonalCommands>().GetTargets(first));
        Assert.IsFalse(first.HasDiagonal || second.HasDiagonal);

        workspace.Undo.Undo();
        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreNotEqual(split, first.Floor.DiagonalSplit);

        workspace.Undo.Undo();
        Assert.AreEqual(split, first.Floor.DiagonalSplit);

        workspace.Undo.Undo();
        Assert.IsFalse(first.HasDiagonal || second.HasDiagonal || first.HasWallHalf || second.HasWallHalf);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();
        Assert.IsTrue(first.HasWallHalf && second.HasWallHalf);
        Assert.AreEqual(split, second.Ceiling.DiagonalSplit);
    }

    [TestMethod]
    public void InADrawnWallNothingIsSet_AndTheUserIsTold()
    {
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance ghostBlock = Add(workspace, 4, 4);
        ghostBlock.Sector.Type = SectorType.Wall;
        ghostBlock.Sector.Floor.DiagonalSplit = ghostBlock.Sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        workspace.Selection.SelectObject(ghostBlock);
        workspace.Undo.ClearAll();
        var messages = new List<string>();
        workspace.Hear(raised => messages.AddRange(raised is NotificationPostedMessage message ? [message.Text] : []));

        workspace.Get<GhostBlockDiagonalCommands>().Set(DiagonalTarget.FloorStep);

        Assert.IsFalse(ghostBlock.HasDiagonal);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        StringAssert.Contains(messages.Single(), "drawn wall");
    }

    [TestMethod]
    public void AContextMenuOverAGhostBlockThatIsNotSelectedActsOnThatOneAlone()
    {
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance selected = Add(workspace, 2, 2);
        GhostBlockInstance other = Add(workspace, 4, 4);
        workspace.Selection.SelectObject(selected);

        CollectionAssert.AreEqual(new[] { other }, workspace.Get<GhostBlockDiagonalCommands>().GetTargets(other).ToArray());
        CollectionAssert.AreEqual(new[] { selected }, workspace.Get<GhostBlockDiagonalCommands>().GetTargets(selected).ToArray());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheKeysOfTheTwoHalvesOfAStepMoveThoseOfAGhostBlock(bool floor)
    {
        using Workspace workspace = Workspace.Create();
        GhostBlockInstance ghostBlock = Add(workspace, 4, 4);
        workspace.Selection.SelectObject(ghostBlock);
        ghostBlock.SetDiagonalStep(floor);
        workspace.Undo.ClearAll();
        DiagonalSplit split = Offsets().DiagonalSplit;
        int main = Offsets().GetHeight(split.GetMainCorner());

        Raise(workspace, floor, step: true);

        Assert.AreEqual(Click, Offsets().GetHeight(split.GetApex()));
        Assert.AreEqual(main, Offsets().GetHeight(split.GetMainCorner()));

        Raise(workspace, floor, step: false);

        Assert.AreEqual(Click, Offsets().GetHeight(split.GetApex()));
        Assert.AreEqual(main + Click, Offsets().GetHeight(split.GetMainCorner()));

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, Offsets().GetHeight(split.GetApex()));
        Assert.IsFalse(workspace.Undo.UndoPossible);

        SectorSurface Offsets() => floor ? ghostBlock.Floor : ghostBlock.Ceiling;
    }

    [TestMethod]
    public void TheKeysOfTheStepHalfDoNothingToAGhostBlockWithoutADiagonalAndToAnotherObject()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        GhostBlockInstance ghostBlock = Add(workspace, 4, 4);
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(workspace.Level, camera);
        System.Numerics.Vector3 place = camera.Position;
        workspace.Undo.ClearAll();

        workspace.Selection.SelectObject(ghostBlock);
        Raise(workspace, floor: true, step: true);
        workspace.Selection.SelectObject(camera);
        Raise(workspace, floor: true, step: true);

        Assert.AreEqual(default, ghostBlock.Floor);
        Assert.AreEqual(place, camera.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void AssertDrawnShape(Sector expected, Sector actual, string message)
        => Assert.AreEqual((expected.Type, expected.Floor, expected.Ceiling), (actual.Type, actual.Floor, actual.Ceiling), message);

    private static GhostBlockInstance Add(Workspace workspace, int x, int z)
    {
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(x, z) };
        workspace.Level.Rooms[0].AddObject(workspace.Level, ghostBlock);

        return ghostBlock;
    }

    private static void Raise(Workspace workspace, bool floor, bool step)
        => workspace.Get<GeometryInteractiveCommands>().Raise(floor ? SectorVerticalPart.QA : SectorVerticalPart.WS, 1, smooth: false, oppositeDiagonal: step);
}
