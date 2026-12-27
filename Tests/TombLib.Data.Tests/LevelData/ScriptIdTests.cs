using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.RoomEditing;

namespace TombLib.Data.Tests.LevelData;

/// <summary>Which rooms bring script IDs into a level: only the TRNG games know objects by them, and an ID that a level has already stays in its file.</summary>
[TestClass]
public class ScriptIdTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR3, false)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TRNGCE, true)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    public void ACopyOfARoom_HasIdsOnlyWhereTheGameKnowsThem(TRVersion.Game game, bool hasId)
    {
        Level level = LevelWithCamera(game, 7);
        Room copy = RoomCopy.Create(level.Rooms[0], level);

        Assert.AreEqual(hasId, IdOfCamera(copy) is not null);
        Assert.AreEqual(7u, IdOfCamera(level.Rooms[0]), "The room that was copied stays as it is.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, null)]
    [DataRow(TRVersion.Game.TRNG, 7)]
    [DataRow(TRVersion.Game.TombEngine, null)]
    public void RoomsOfAnotherLevel_BringTheirIdsOnlyWhereTheGameKnowsThem(TRVersion.Game game, int? expected)
    {
        Level level = Level.CreateSimpleLevel(game);
        Level other = LevelWithCamera(TRVersion.Game.TRNG, 7);
        Room room = other.Rooms[0];

        level.MergeFrom(other, true);

        Assert.AreSame(level, room.Level);
        Assert.AreEqual((uint?)expected, IdOfCamera(room));
        Assert.AreEqual(expected is not null, level.GlobalScriptingIdsTable[7] is not null, "The table of the level says the same.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    public void AnIdThatALevelHasAlready_StaysInItsFile(TRVersion.Game game)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, LevelWithCamera(game, 7));
        stream.Position = 0;

        Level loaded = Prj2Loader.LoadFromPrj2("level.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());

        Assert.AreEqual(7u, IdOfCamera(loaded.Rooms[0]));
    }

    private static Level LevelWithCamera(TRVersion.Game game, uint scriptId)
    {
        Level level = Level.CreateSimpleLevel(game);

        level.Rooms[0].AddObject(level, new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f), ScriptId = scriptId });

        return level;
    }

    private static uint? IdOfCamera(Room room)
        => room.Objects.OfType<CameraInstance>().Single().ScriptId;
}
