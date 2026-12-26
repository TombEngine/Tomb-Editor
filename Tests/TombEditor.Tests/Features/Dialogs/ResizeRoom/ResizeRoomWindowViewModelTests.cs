using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.ResizeRoom;

/// <summary>The size that OK gives is the size that the window shows, also after rooms above the limit of the engine are no longer allowed.</summary>
[TestClass]
[DoNotParallelize]
public class ResizeRoomWindowViewModelTests
{
    [TestMethod]
    public void SwitchingLargeRoomsOff_CutsTheNumbersToTheLimit()
    {
        using var scope = new DialogServiceScope();
        using Editor editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR2);
        Room room = editor.SelectedRoom;
        var viewModel = Create(editor, room);

        viewModel.AllowOversizedRooms = true;
        viewModel.ExpandXPositive = 60;
        viewModel.ExpandZNegative = 2;

        Assert.IsTrue(viewModel.IsOversized);

        viewModel.AllowOversizedRooms = false;

        Assert.AreEqual(viewModel.RecommendedDimensions - room.NumXSectors, viewModel.ExpandXPositive);
        Assert.AreEqual(viewModel.MaxXPositive, viewModel.ExpandXPositive);
        Assert.AreEqual(0, viewModel.ExpandXNegative);
        Assert.AreEqual(2, viewModel.ExpandZNegative, "A side that fits stays.");
        Assert.AreEqual(viewModel.RecommendedDimensions, viewModel.NewArea.Width + 1);
    }

    [TestMethod]
    public void ARoomThatIsTooLargeAlready_KeepsItsSizeAndSaysSo()
    {
        using var scope = new DialogServiceScope();
        using Editor editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR2);
        Room room = editor.SelectedRoom;

        room.Resize(editor.Level, new RectangleInt2(0, 0, 69, room.NumZSectors - 1), 0, 12);

        var viewModel = Create(editor, room);

        Assert.IsTrue(viewModel.AllowOversizedRooms);
        Assert.IsTrue(viewModel.IsOversized);
        Assert.AreEqual(70, viewModel.NewArea.Width + 1);
        Assert.IsTrue(viewModel.MaxXPositive >= 0 && viewModel.MaxXNegative >= 0, "The boxes can show 0.");

        viewModel.AllowOversizedRooms = false;

        Assert.AreEqual(viewModel.RecommendedDimensions, viewModel.NewArea.Width + 1);
        Assert.AreEqual(viewModel.MaxXPositive, viewModel.ExpandXPositive);
    }

    private static ResizeRoomWindowViewModel Create(Editor editor, Room room)
        => editor.MakeWindow<ResizeRoomWindowViewModel>(room, new RectangleInt2(0, 0, room.NumXSectors - 1, room.NumZSectors - 1));
}
