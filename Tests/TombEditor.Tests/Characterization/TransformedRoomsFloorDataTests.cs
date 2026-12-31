using TestSupport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// After rotating or mirroring rooms, the floor data of the classic compiler must be buildable for the trigger of a room that stayed: the trigger holds
/// a transformed room, and the compiler looks the room up in its table of the rooms of the level, so an old room instance throws there.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TransformedRoomsFloorDataTests
{
    /// <summary>Gets the commands of the cases.</summary>
    public static IEnumerable<object[]> Commands
        => [["RotateRoomsClockwise"], ["MirrorRoomsX"]];

    [TestMethod]
    [DynamicData(nameof(Commands), DynamicDataSourceType.Property)]
    public void TheFloorDataOfTheTriggerOfAnUntouchedRoomIsBuiltAfterTheTransformation(string command)
    {
        NgCatalogLoader.EnsureLoaded();

        CommandCase commandCase = CommandCases.Find(command, "room-in-timer");
        (int words, bool existsInLevel) = CommandRunner.Run(commandCase, execution =>
        {
            Level level = execution.Workspace.Level;
            TriggerInstance trigger = execution.Handles.Island.Triggers.Single();

            // The fixture is a different game version; the extended trigger set is the one that can hold a room in the timer.
            level.Settings.GameVersion = TRVersion.Game.TRNG;

            return (ClassicFloorData.Build(level, execution.Handles.Island, new VectorInt2(2, 2)).Count, trigger.Timer is Room { ExistsInLevel: true });
        });

        Assert.IsTrue(existsInLevel, "The trigger holds a room that is no longer part of the level.");
        Assert.IsTrue(words > 0, "The trigger was not compiled.");
    }
}
