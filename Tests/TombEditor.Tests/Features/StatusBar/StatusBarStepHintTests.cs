using TestSupport;
using TombEditor.Features.StatusBar;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Tests.Characterization;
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
        WithBar(TRVersion.Game.TR4, static (editor, bar) =>
        {
            SetStep(editor, 2, 2);

            Assert.AreEqual(string.Empty, bar.StepHintText, "Nothing is selected.");

            editor.SelectedSectors = Selected(1, 1, 2, 2);

            Assert.IsFalse(bar.HasStepHint, "The step is the same height at both ends.");

            SetStep(editor, 1, 2);

            StringAssert.Contains(bar.StepHintText, "TR4");
            StringAssert.Contains(bar.StepHintText, "one step height");
            Assert.IsNotNull(bar.StepHintTooltip);

            SetStep(editor, -1, 2);

            StringAssert.Contains(bar.StepHintText, "cross");

            editor.SelectedSectors = Selected(3, 3, 3, 3);

            Assert.IsFalse(bar.HasStepHint, "The step is not selected.");
            Assert.IsNull(bar.StepHintTooltip);
        });
    }

    [TestMethod]
    public void AGameWithOneSlopeSaysSoForAnUnevenStep()
    {
        WithBar(TRVersion.Game.TR2, static (editor, bar) =>
        {
            editor.SelectedSectors = Selected(2, 2, 2, 2);
            SetStep(editor, 1, 2);

            StringAssert.Contains(bar.StepHintText, "TR2 collides with one slope for both halves");
            StringAssert.Contains(bar.StepHintTooltip, "TR2 writes one slope for a whole floor or ceiling");
        });
    }

    [TestMethod]
    public void InTombEngineOnlyAStepWhoseHalvesCrossInTheMiddleHasAHint()
    {
        WithBar(TRVersion.Game.TombEngine, static (editor, bar) =>
        {
            editor.SelectedSectors = Selected(2, 2, 2, 2);
            SetStep(editor, 1, 2);

            Assert.IsFalse(bar.HasStepHint);

            SetStep(editor, -1, 2);

            Assert.IsFalse(bar.HasStepHint, "The engine holds halves that cross.");

            SetStep(editor, -1, 1);

            Assert.AreEqual("Diagonal step: Tomb Engine may not see it as a step", bar.StepHintText);
            StringAssert.Contains(bar.StepHintTooltip, "The heights are right in Tomb Engine");
        });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, "TR2 has no collision for its diagonal")]
    [DataRow(TRVersion.Game.TR4, "")]
    public void TheDiagonalOfASelectedGhostBlockHasAHintToo(TRVersion.Game game, string expected)
    {
        WithBar(game, (editor, bar) =>
        {
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(3, 3) };
            editor.SelectedRoom.AddObject(editor.Level, ghostBlock);
            editor.SelectedObject = ghostBlock;

            Assert.IsFalse(bar.HasStepHint, "The ghost block has no diagonal.");

            ghostBlock.SetDiagonalWall();
            editor.ObjectChange(ghostBlock, ObjectChangeType.Change);

            Assert.AreEqual(expected.Length > 0, bar.HasStepHint);
            StringAssert.Contains(bar.StepHintText, expected);

            editor.SelectedObject = null;

            Assert.IsFalse(bar.HasStepHint);
        });
    }

    [TestMethod]
    public void AGhostBlockThatIsCutAlongTheOtherLineThanTheDrawnStepHasAHint()
    {
        WithBar(TRVersion.Game.TombEngine, static (editor, bar) =>
        {
            SetStep(editor, 1, 1);
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(2, 2), Floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp } };
            editor.SelectedRoom.AddObject(editor.Level, ghostBlock);
            editor.SelectedObject = ghostBlock;

            StringAssert.Contains(bar.StepHintText, "drawn");

            ghostBlock.TurnDiagonal();
            editor.ObjectChange(ghostBlock, ObjectChangeType.Change);

            Assert.IsFalse(bar.HasStepHint, bar.StepHintText);
        });
    }

    [TestMethod]
    public void TheHintChangesOnceWhileAnEditGoesOn()
    {
        WithBar(TRVersion.Game.TR4, static (editor, bar) =>
        {
            editor.SelectedSectors = Selected(2, 2, 2, 2);
            int changes = 0;
            bar.PropertyChanged += (_, args) => changes += args.PropertyName == nameof(StatusBarViewModel.StepHintText) ? 1 : 0;

            for (int height = 2; height < 10; height++)
                SetStep(editor, 1, height);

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
        WithBar(TRVersion.Game.TR4, (editor, bar) =>
        {
            Room room = editor.SelectedRoom;
            (int width, int depth) = (room.NumXSectors, room.NumZSectors);
            var farCorner = new RectangleInt2(width - 3, depth - 3, width - 2, depth - 2);

            switch (operation)
            {
                case "merge" or "merge, ghost block":
                    var beside = new Room(editor.Level, width, depth, editor.Level.Settings.DefaultAmbientLight, "Beside") { Position = room.Position + new VectorInt3(width - 2, 0, 0) };
                    editor.Level.Rooms[1] = beside;
                    var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(width - 3, 3) };
                    beside.AddObject(editor.Level, ghostBlock);
                    ghostBlock.SetDiagonalWall();
                    editor.Service<RoomMerging>().Merge([room, beside], static _ => true, static (_, _) => true);
                    editor.SelectedSectors = Selected(width, 2, width + 2, 4);

                    if (operation != "merge")
                        editor.SelectedObject = room.Sectors[(2 * width) - 5, 3].GhostBlock;

                    editor.UndoManager.Undo();
                    break;

                case "grow":
                    editor.Service<RoomCropping>().Crop(room, new RectangleInt2(0, 0, width + 3, depth - 1), useFloor: true);
                    editor.SelectedSectors = Selected(width, 2, width + 2, 4);
                    editor.UndoManager.Undo();
                    break;

                case "crop":
                    editor.Service<RoomCropping>().Crop(room, new RectangleInt2(0, 0, 7, 7), useFloor: true);
                    editor.UndoManager.Undo();
                    editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(farCorner) };
                    editor.UndoManager.Redo();
                    break;

                case "split":
                    editor.Service<RoomSplitting>().Split(room, new RectangleInt2(1, 1, 5, depth - 2));
                    editor.UndoManager.Undo();
                    editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(farCorner) };
                    editor.UndoManager.Redo();
                    break;
            }

            Assert.IsFalse(bar.HasStepHint);
        });
    }

    private static SectorSelection Selected(int x0, int z0, int x1, int z1)
        => new() { Region = new SectorRegion(new RectangleInt2(x0, z0, x1, z1)) };

    // The floor of (2, 2) as a flat main half at the height 0 and a step half at the given heights at the two ends of the diagonal, in clicks.
    private static void SetStep(Editor editor, int atLowXEnd, int atHighXEnd)
    {
        Room room = editor.SelectedRoom;
        room.Sectors[2, 2].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.Sectors[2, 2].Floor.SetStepDiagonal(atLowXEnd * Click, atHighXEnd * Click);
        editor.RoomGeometryChange(room);
    }

    private static void WithBar(TRVersion.Game game, Action<Editor, StatusBarViewModel> body)
    {
        using var services = new DialogServiceScope();
        Editor? previous = Editor.Instance;

        try
        {
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Quiet(), Level.CreateSimpleLevel(game));
            var bar = editor.MakePanel<StatusBarViewModel>();
            bar.ShowStepHints(ServiceLocator.ResolveService<ILocalizationService>());

            body(editor, bar);
            bar.Cleanup();
        }
        finally
        {
            Editor.Instance = previous;
        }
    }
}
