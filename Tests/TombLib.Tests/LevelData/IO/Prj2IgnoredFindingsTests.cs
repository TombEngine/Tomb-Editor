using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.IO;
using TombLib.LevelData.RoomEditing;

namespace TombLib.Tests.LevelData.IO;

/// <summary>
/// The ignored messages of the level checks in a PRJ2 file: those of the level and of each room come back with their notes, also the ones that no check of this version has, and a level that ignores nothing is saved
/// without a chunk for them.
/// </summary>
[TestClass]
public class Prj2IgnoredFindingsTests
{
    [TestMethod]
    public void TheMessagesOfTheLevelAndOfItsRoomsAreSavedAndLoaded()
    {
        Level level = LevelWithRooms();
        level.Settings.IgnoredFindings = IgnoredFindings.None.Add("Sleeping.Never", "a platform moves here").Add("Lara.None", string.Empty);
        level.Rooms[2].IgnoredFindings = IgnoredFindings.None.Add("BentSurfaces.Bent", "\u6545\u610f \U0001F469\u200D\U0001F680 \u017B\u00F3\u0142w");

        Level loaded = Load(Save(level));

        CollectionAssert.AreEqual(level.Settings.IgnoredFindings, loaded.Settings.IgnoredFindings);
        CollectionAssert.AreEqual(level.Rooms[2].IgnoredFindings, loaded.Rooms[2].IgnoredFindings);
        Assert.IsTrue(loaded.Rooms[0].IgnoredFindings.IsEmpty && loaded.Rooms[1].IgnoredFindings.IsEmpty);
        Assert.IsFalse(loaded.Settings.HasUnknownData, "Every chunk of the list is one the format declares.");
    }

    [TestMethod]
    public void AMessageThatNoCheckHas_AndANoteThatIsTooLong_AreKeptOverASave()
    {
        Level level = LevelWithRooms();
        string note = new('x', IgnoredFindings.MaxNoteLength * 3);
        level.Settings.IgnoredFindings = IgnoredFindings.None.Add("FromLater.Message", note);
        level.Rooms[1].IgnoredFindings = IgnoredFindings.None.Add("FromLater.Other", note);

        Level loaded = Load(Save(Load(Save(level))));

        Assert.AreEqual(note, loaded.Settings.IgnoredFindings["FromLater.Message"]);
        Assert.AreEqual(note, loaded.Rooms[1].IgnoredFindings["FromLater.Other"]);
        Assert.IsFalse(loaded.Settings.HasUnknownData);
    }

    [TestMethod]
    public void ALevelThatIgnoresNothingHasNoChunkForIt_AlsoAfterAMessageWasIgnoredForAWhile()
    {
        Level level = LevelWithRooms();
        byte[] file = Save(level);

        Assert.IsFalse(Dump(file).Contains("TeIgnored", StringComparison.Ordinal));

        level.Settings.IgnoredFindings = level.Settings.IgnoredFindings.Add("Lara.None", string.Empty);
        level.Rooms[1].IgnoredFindings = level.Rooms[1].IgnoredFindings.Add("Lara.None", string.Empty);
        string dump = Dump(Save(level));

        Assert.IsTrue(dump.Contains("TeIgnoredFindings", StringComparison.Ordinal));
        Assert.IsFalse(dump.Contains("TeIgnoredNote", StringComparison.Ordinal), "No note, no chunk for it.");

        level.Settings.IgnoredFindings = level.Settings.IgnoredFindings.Remove("Lara.None");
        level.Rooms[1].IgnoredFindings = level.Rooms[1].IgnoredFindings.Remove("Lara.None");

        CollectionAssert.AreEqual(file, Save(level));
    }

    [TestMethod]
    public void TheMessagesOfARoomStayWithIt_WhenRoomsAreMovedDeletedAndCopied()
    {
        Level level = LevelWithRooms();
        level.Rooms[2].IgnoredFindings = IgnoredFindings.None.Add("BentSurfaces.Bent", "on purpose");
        Room copy = RoomCopy.Create(level.Rooms[2], level);
        copy.Name = "Copy";

        // The list goes on by itself in the copy and in the room.
        level.Rooms[2].IgnoredFindings = level.Rooms[2].IgnoredFindings.Add("Lara.None", string.Empty);
        level.Rooms[5] = level.Rooms[2];
        level.Rooms[1] = null;
        level.Rooms[2] = copy;

        Level loaded = Load(Save(level));
        Room[] rooms = [.. loaded.Rooms.Where(static room => room is not null)];

        Assert.AreEqual("BentSurfaces.Bent, Lara.None", Ids("Room 2"));
        Assert.AreEqual("BentSurfaces.Bent", Ids("Copy"));
        Assert.AreEqual(string.Empty, Ids(level.Rooms[0].Name));

        string Ids(string name) => string.Join(", ", rooms.Single(room => room.Name == name).IgnoredFindings.Keys);
    }

    private static Level LevelWithRooms()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        for (int slot = 1; slot <= 2; slot++)
            level.Rooms[slot] = new Room(level, 6, 6, Vector3.One, "Room " + slot) { Position = new VectorInt3(slot * 30, 0, 0) };

        return level;
    }

    private static string Dump(byte[] file)
        => ChunkTreeDump.Create(file, Prj2Chunks.MagicNumber, Prj2Chunks.ChunkList);

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file);

        return Prj2Loader.LoadFromPrj2("level.prj2", stream, null, CancellationToken.None,
            new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true });
    }
}
