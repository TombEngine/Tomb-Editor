using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Features.DockableViews.RoomOptions;

/// <summary>The flip maps that the room options panel offers, and a room that has another one from another engine.</summary>
[TestClass]
[DoNotParallelize]
public class FlipMapListTests
{
    [TestMethod]
    public void AFlipMapThatIsNotOffered_StandsBehindTheOthers_UntilTheRoomGetsAnotherOne()
    {
        using Workspace workspace = Workspace.Create();
        workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;

        Room room = workspace.Room;
        workspace.Get<FlipRooms>().Make(room, 12);

        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        CollectionAssert.AreEqual(Enumerable.Range(0, 10).Append(12).Select(static flipMap => flipMap.ToString()).ToArray(), viewModel.FlipMaps.Skip(1).ToArray());
        Assert.AreEqual("12", viewModel.FlipMaps[viewModel.SelectedFlipMap]);

        viewModel.SelectedFlipMap = viewModel.FlipMaps.Count - 1;
        Assert.AreEqual(12, room.AlternateGroup, "Choosing what the room has changes nothing.");

        viewModel.SelectedFlipMap = 3;
        Assert.AreEqual(2, room.AlternateGroup);
        Assert.AreEqual("9", viewModel.FlipMaps[^1]);
        Assert.AreEqual("2", viewModel.FlipMaps[viewModel.SelectedFlipMap]);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 2, true)]
    [DataRow(TRVersion.Game.TR3, 2, true)]
    [DataRow(TRVersion.Game.TR4, 11, false)]
    [DataRow(TRVersion.Game.TR1X, 11, false)]
    [DataRow(TRVersion.Game.TRNG, 16, false)]
    public void AnEngineThatFlipsAllRoomsTogether_HasOneFlipMap_AndThePanelSaysWhy(TRVersion.Game version, int entries, bool hasTooltip)
    {
        using Workspace workspace = Workspace.Create();
        workspace.Level.Settings.GameVersion = version;

        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        Assert.AreEqual(entries, viewModel.FlipMaps.Count);
        Assert.AreEqual(hasTooltip, viewModel.FlipMapsTooltip?.Length > 0);
    }
}
