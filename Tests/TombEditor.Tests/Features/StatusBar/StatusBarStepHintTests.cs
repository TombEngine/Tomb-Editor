using System.Numerics;
using TombEditor.Documents;
using TombEditor.Features.StatusBar;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.StatusBar;

/// <summary>
/// The hint of the status bar about a selected diagonal step that the engine of the level does not collide with as it is drawn. It follows the selection and the edits, and it does not change
/// again while an edit goes on.
/// </summary>
[TestClass]
[DoNotParallelize]
public class StatusBarStepHintTests
{
    private const int Click = 256;

    [TestMethod]
    public void TheHintFollowsTheSelectionAndTheShapeOfTheStep()
    {
        WithBar(TRVersion.Game.TR4, static (workspace, bar) =>
        {
            SetStep(workspace, 2, 2);

            Assert.AreEqual(string.Empty, bar.StepHintText, "Nothing is selected.");

            workspace.Selection.SelectSectors(Selected(1, 1, 2, 2));

            Assert.IsFalse(bar.HasStepHint, "The step is the same height at both ends.");

            SetStep(workspace, 1, 2);

            StringAssert.Contains(bar.StepHintText, "TR4");
            StringAssert.Contains(bar.StepHintText, "one step height");
            Assert.IsNotNull(bar.StepHintTooltip);

            SetStep(workspace, -1, 2);

            StringAssert.Contains(bar.StepHintText, "cross");

            workspace.Selection.SelectSectors(Selected(3, 3, 3, 3));

            Assert.IsFalse(bar.HasStepHint, "The step is not selected.");
            Assert.IsNull(bar.StepHintTooltip);
        });
    }

    [TestMethod]
    public void AGameWithOneSlopeSaysSoForAnUnevenStep()
    {
        WithBar(TRVersion.Game.TR2, static (workspace, bar) =>
        {
            workspace.Selection.SelectSectors(Selected(2, 2, 2, 2));
            SetStep(workspace, 1, 2);

            StringAssert.Contains(bar.StepHintText, "TR2 collides with one slope for both halves");
            StringAssert.Contains(bar.StepHintTooltip, "TR2 writes one slope for a whole floor or ceiling");
        });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Diagonal wall: TR1 does not support it")]
    [DataRow(TRVersion.Game.TR2, "Diagonal wall: TR2 does not support it")]
    [DataRow(TRVersion.Game.TR1X, "")]
    [DataRow(TRVersion.Game.TR2X, "")]
    public void ASelectedDiagonalWallHasAHint_OnlyInTheGamesWithoutTriangles(TRVersion.Game game, string expected)
    {
        WithBar(game, (workspace, bar) =>
        {
            workspace.Selection.SelectSectors(Selected(2, 2, 2, 2));
            workspace.Room.Sectors[2, 2].Type = SectorType.Wall;
            SetStep(workspace, 0, 0);

            Assert.AreEqual(expected, bar.StepHintText);
            Assert.AreEqual(expected.Length > 0, bar.StepHintTooltip?.Contains("Lara can walk into it", StringComparison.Ordinal) == true);
        });
    }

    [TestMethod]
    public void InTombEngineOnlyAStepWhoseHalvesCrossInTheMiddleHasAHint()
    {
        WithBar(TRVersion.Game.TombEngine, static (workspace, bar) =>
        {
            workspace.Selection.SelectSectors(Selected(2, 2, 2, 2));
            SetStep(workspace, 1, 2);

            Assert.IsFalse(bar.HasStepHint);

            SetStep(workspace, -1, 2);

            Assert.IsFalse(bar.HasStepHint, "The engine holds halves that cross.");

            SetStep(workspace, -1, 1);

            Assert.AreEqual("Diagonal step: Tomb Engine may not see it as a step", bar.StepHintText);
            StringAssert.Contains(bar.StepHintTooltip, "The heights are right in Tomb Engine");
        });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, "TR2 has no collision for its diagonal")]
    [DataRow(TRVersion.Game.TR4, "")]
    public void TheDiagonalOfASelectedGhostBlockHasAHintToo(TRVersion.Game game, string expected)
    {
        WithBar(game, (workspace, bar) =>
        {
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(3, 3) };
            workspace.Room.AddObject(workspace.Level, ghostBlock);
            workspace.Selection.SelectObject(ghostBlock);

            Assert.IsFalse(bar.HasStepHint, "The ghost block has no diagonal.");

            ghostBlock.SetDiagonalWall();
            workspace.Document.AnnounceObjectChange(ghostBlock, ObjectChangeType.Change);

            Assert.AreEqual(expected.Length > 0, bar.HasStepHint);
            StringAssert.Contains(bar.StepHintText, expected);

            workspace.Selection.SelectObject(null);

            Assert.IsFalse(bar.HasStepHint);
        });
    }

    [TestMethod]
    public void TheHintFollowsASelectedGhostBlockInARoomThatIsNotSelected()
    {
        WithBar(TRVersion.Game.TR2, static (workspace, bar) =>
        {
            var other = new Room(workspace.Level, 10, 10, Vector3.One);
            workspace.Level.AssignRoomToFree(other);
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(3, 3) };
            other.AddObject(workspace.Level, ghostBlock);
            workspace.Selection.SelectObject(ghostBlock);

            Assert.AreNotSame(other, workspace.Selection.Room);
            Assert.IsFalse(bar.HasStepHint, "The ghost block has no diagonal.");

            ghostBlock.SetDiagonalWall();
            workspace.Document.AnnounceRoomSectorPropertiesChange(other);

            Assert.IsTrue(bar.HasStepHint);
        });
    }

    [TestMethod]
    public void AGhostBlockThatIsCutAlongTheOtherLineThanTheDrawnStepHasAHint()
    {
        WithBar(TRVersion.Game.TombEngine, static (workspace, bar) =>
        {
            SetStep(workspace, 1, 1);
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(2, 2), Floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp } };
            workspace.Room.AddObject(workspace.Level, ghostBlock);
            workspace.Selection.SelectObject(ghostBlock);

            StringAssert.Contains(bar.StepHintText, "drawn");

            ghostBlock.TurnDiagonal();
            workspace.Document.AnnounceObjectChange(ghostBlock, ObjectChangeType.Change);

            Assert.IsFalse(bar.HasStepHint, bar.StepHintText);
        });
    }

    [TestMethod]
    public void TheHintChangesOnceWhileAnEditGoesOn()
    {
        WithBar(TRVersion.Game.TR4, static (workspace, bar) =>
        {
            workspace.Selection.SelectSectors(Selected(2, 2, 2, 2));
            int changes = 0;
            bar.PropertyChanged += (_, args) => changes += args.PropertyName == nameof(StatusBarViewModel.StepHintText) ? 1 : 0;

            for (int height = 2; height < 10; height++)
                SetStep(workspace, 1, height);

            Assert.AreEqual(1, changes);
        });
    }

    [TestMethod]
    [DataRow("merge")]
    [DataRow("merge, ghost block")]
    [DataRow("grow")]
    [DataRow("crop")]
    [DataRow("split")]
    public void TheBarStaysInTheRoomThatAnUndoOrARedoMakesSmaller(string operation)
    {
        WithBar(TRVersion.Game.TR4, (workspace, bar) =>
        {
            Room room = workspace.Room;
            (int width, int depth) = (room.NumXSectors, room.NumZSectors);
            var farCorner = new RectangleInt2(width - 3, depth - 3, width - 2, depth - 2);

            switch (operation)
            {
                case "merge" or "merge, ghost block":
                    var beside = new Room(workspace.Level, width, depth, workspace.Level.Settings.DefaultAmbientLight, "Beside") { Position = room.Position + new VectorInt3(width - 2, 0, 0) };
                    workspace.Level.Rooms[1] = beside;
                    var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(width - 3, 3) };
                    beside.AddObject(workspace.Level, ghostBlock);
                    ghostBlock.SetDiagonalWall();
                    workspace.Get<RoomMerging>().Merge([room, beside], static _ => true, static (_, _) => true);
                    workspace.Selection.SelectSectors(Selected(width, 2, width + 2, 4));

                    if (operation != "merge")
                        workspace.Selection.SelectObject(room.Sectors[(2 * width) - 5, 3].GhostBlock);

                    workspace.Undo.Undo();
                    break;

                case "grow":
                    workspace.Get<RoomCropping>().Crop(room, new RectangleInt2(0, 0, width + 3, depth - 1), useFloor: true);
                    workspace.Selection.SelectSectors(Selected(width, 2, width + 2, 4));
                    workspace.Undo.Undo();
                    break;

                case "crop":
                    workspace.Get<RoomCropping>().Crop(room, new RectangleInt2(0, 0, 7, 7), useFloor: true);
                    workspace.Undo.Undo();
                    workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(farCorner) });
                    workspace.Undo.Redo();
                    break;

                case "split":
                    workspace.Get<RoomSplitting>().Split(room, new RectangleInt2(1, 1, 5, depth - 2));
                    workspace.Undo.Undo();
                    workspace.Selection.SelectSectors(new SectorSelection { Region = new SectorRegion(farCorner) });
                    workspace.Undo.Redo();
                    break;
            }

            Assert.IsFalse(bar.HasStepHint);
        });
    }

    private static SectorSelection Selected(int x0, int z0, int x1, int z1)
        => new() { Region = new SectorRegion(new RectangleInt2(x0, z0, x1, z1)) };

    // The floor of (2, 2) as a flat main half at the height 0 and a step half at the given heights at the two ends of the diagonal, in clicks.
    private static void SetStep(Workspace workspace, int atLowXEnd, int atHighXEnd)
    {
        Room room = workspace.Room;
        room.Sectors[2, 2].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.Sectors[2, 2].Floor.SetStepDiagonal(atLowXEnd * Click, atHighXEnd * Click);
        workspace.Document.AnnounceRoomGeometryChange(room);
    }

    private static void WithBar(TRVersion.Game game, Action<Workspace, StatusBarViewModel> body)
    {
        using var services = new DialogServiceScope();

        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(game));
        var bar = workspace.MakePanel<StatusBarViewModel>();
        bar.ShowStepHints(ServiceLocator.ResolveService<ILocalizationService>());

        body(workspace, bar);
        bar.Cleanup();
    }
}
