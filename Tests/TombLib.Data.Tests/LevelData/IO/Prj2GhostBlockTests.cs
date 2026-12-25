using System.IO;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// Ghost blocks in a PRJ2 file. A ghost block that acts on a diagonal wall is saved with a chunk of its own beside the chunk that every version reads; without that chunk the file is from a
/// version where it had no effect, so its offsets are set to zero and the loader says where. Every other ghost block is saved in the bytes it always had.
/// </summary>
[TestClass]
public class Prj2GhostBlockTests
{
    private const string FileName = "ghosts.prj2";
    private const int Click = Level.FullClickHeight;

    private static readonly byte[] s_chunkName = "TeGhostDiag"u8.ToArray();

    [TestMethod]
    public void AGhostBlockOnADiagonalWallComesBackWithItsOffsets()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), Even(-Click));

        // Also when only the offset without effect is set, the one in the solid half.
        AddGhostBlock(level, 2, 1, new SectorSurface { XnZp = Click }, default);

        Level loaded = Load(Save(level), out List<string> warnings);

        Assert.AreEqual(Even(Click), GhostBlock(loaded, 1, 1).Floor);
        Assert.AreEqual(Even(-Click), GhostBlock(loaded, 1, 1).Ceiling);
        Assert.AreEqual(Click, GhostBlock(loaded, 2, 1).Floor.XnZp);
        Assert.IsFalse(loaded.Settings.HasUnknownData);
        Assert.AreEqual(0, warnings.Count, string.Join('\n', warnings));
    }

    [TestMethod]
    public void OnlyAGhostBlockWithOffsetsOnADiagonalWallIsSavedInTheNewForm()
    {
        // A flat floor, a diagonal step, a full wall, and a diagonal wall without offsets.
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, default, default);
        AddGhostBlock(level, 1, 2, Even(Click), default);
        AddGhostBlock(level, 2, 2, Even(Click), Even(-Click));
        AddGhostBlock(level, 3, 2, Even(Click), default);
        Assert.AreEqual(0, CountChunks(Save(level)));

        AddGhostBlock(level, 2, 1, default, new SectorSurface { XpZn = -Click });
        Assert.AreEqual(1, CountChunks(Save(level)));
    }

    [TestMethod]
    public void TheOffsetsOfAnOldFileOnDiagonalWallsAreSetToZero_AndOneWarningNamesTheSectors()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), default);
        AddGhostBlock(level, 2, 1, default, Even(-Click));
        AddGhostBlock(level, 1, 2, Even(Click), default);
        AddGhostBlock(level, 2, 2, Even(Click), Even(-Click));
        AddGhostBlock(level, 3, 2, Even(Click), default);
        string drawn = Drawn(level);

        Level loaded = Load(AsOldFile(Save(level)), out List<string> warnings);

        foreach (int x in new[] { 1, 2 })
        {
            Assert.IsTrue(loaded.Rooms[0].Sectors[x, 1].IsDiagonalWall);
            Assert.IsFalse(GhostBlock(loaded, x, 1).HasOffsets, "The ghost block stays and has no offsets.");
        }

        // The ones on a flat floor, on a diagonal step and on a full wall are as they were.
        Assert.AreEqual(Even(Click), GhostBlock(loaded, 1, 2).Floor);
        Assert.AreEqual(Even(Click), GhostBlock(loaded, 2, 2).Floor);
        Assert.AreEqual(Even(-Click), GhostBlock(loaded, 2, 2).Ceiling);
        Assert.AreEqual(Even(Click), GhostBlock(loaded, 3, 2).Floor);
        Assert.AreEqual(drawn, Drawn(loaded), "The drawn sectors are as they were.");

        string warning = warnings.Single();
        StringAssert.StartsWith(warning, "The version of Tomb Editor that saved these rooms ignored ghost blocks on diagonal walls; now they move the floor and ceiling in front of the wall. " +
            "The offsets of these ghost blocks were therefore set to zero:\n");
        Assert.AreEqual(warning, loaded.RepairMessage);
        StringAssert.Contains(warning, "Ghosts [1, 1] [2, 1]");
        Assert.IsFalse(warning.Contains("[1, 2]", StringComparison.Ordinal) || warning.Contains("[3, 2]", StringComparison.Ordinal), warning);

        loaded = Load(Save(loaded), out warnings);
        Assert.IsNull(loaded.RepairMessage);
        Assert.AreEqual(0, warnings.Count, "Once saved, nothing is left to repair.");
    }

    [TestMethod]
    public void AGhostBlockOfAFlippedRoomIsRepairedToo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Ghosts", 4, 4, slot: 0).DiagonalWall(1, 1, DiagonalSplit.XpZp);
        Room flipped = builder.AddFlipRoom(room.Room, 1).Room;
        Level level = builder.Build();
        flipped.AddObject(level, new GhostBlockInstance { SectorPosition = new VectorInt2(1, 1), Floor = Even(Click), Ceiling = Even(-Click) });

        Level loaded = Load(AsOldFile(Save(level)), out List<string> warnings);

        Room repaired = loaded.Rooms[0].AlternateRoom;
        Assert.IsFalse(repaired.Sectors[1, 1].GhostBlock.HasOffsets);
        StringAssert.Contains(warnings.Single(), repaired + " [1, 1]");
    }

    [TestMethod]
    public void AGhostBlockOfTheFirstFormInAFileIsRepairedToo()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), Even(-Click));
        AddGhostBlock(level, 1, 2, Even(Click), Even(-Click));

        Level loaded = Load(InTheFirstForm(AsOldFile(Save(level))), out List<string> warnings);

        Assert.IsFalse(GhostBlock(loaded, 1, 1).HasOffsets);
        Assert.AreEqual(Even(Click), GhostBlock(loaded, 1, 2).Floor);
        Assert.AreEqual(Even(-Click), GhostBlock(loaded, 1, 2).Ceiling);
        StringAssert.EndsWith(warnings.Single(), "Ghosts [1, 1]");
    }

    [TestMethod]
    public void ARoomWhoseNumberIsInTheFileTwiceIsRepairedToo()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), default);

        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        level.Rooms[1] = builder.AddRoom("Second", 4, 4, slot: 1).DiagonalWall(1, 1, DiagonalSplit.XpZp).Room;
        level.Rooms[1].AddObject(level, new GhostBlockInstance { SectorPosition = new VectorInt2(1, 1), Floor = Even(Click) });

        Level loaded = Load(WithTheNumberOfTheFirstRoom(AsOldFile(Save(level))), out List<string> warnings);

        Assert.AreEqual(2, loaded.ExistingRooms.Count);
        Assert.IsFalse(loaded.ExistingRooms.Any(static room => room.Sectors[1, 1].GhostBlock.HasOffsets));
        StringAssert.Contains(warnings.Single(), "Second [1, 1]");
    }

    [TestMethod]
    public void AVersionThatDoesNotKnowTheNewChunkStillShowsTheGhostBlockAndReportsUnknownData()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 2, Even(Click), default);
        AddGhostBlock(level, 1, 1, Even(Click), default);

        Level loaded = Load(AsOldFile(Save(level)), out _);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.AreEqual(2, loaded.Rooms[0].GhostBlocks.Count());
    }

    [TestMethod]
    public void FlagsOfANewerVersionAreReportedAsUnknownData()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), default);
        byte[] file = Save(level);

        // The flags are the last byte of the chunk, whose size is stored after its name. The ceiling has a split that no version knows.
        int size = file.AsSpan().IndexOf(s_chunkName) + s_chunkName.Length;
        file[size + 1 + file[size] - 1] = 7 << 3;

        Level loaded = Load(file, out _);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.AreEqual(Even(Click), GhostBlock(loaded, 1, 1).Floor, "The offsets that this version knows are kept.");
    }

    [TestMethod]
    public void ACopiedGhostBlockKeepsItsOffsets()
    {
        Level level = CreateLevel();
        AddGhostBlock(level, 1, 1, Even(Click), default);

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2OnlyObjects(stream, level, [GhostBlock(level, 1, 1)]);
        stream.Position = 0;
        ObjectInstance pasted = Prj2Loader.LoadFromPrj2OnlyObjects(FileName, level, stream, new Prj2Loader.Settings()).Objects.Single();

        Assert.AreEqual(Even(Click), ((GhostBlockInstance)pasted).Floor);
    }

    // Two diagonal walls in the first row; a flat floor, a diagonal step and a full wall in the second.
    private static Level CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Ghosts", 6, 4, slot: 0);

        room.DiagonalWall(1, 1, DiagonalSplit.XpZp)
            .DiagonalWall(2, 1, DiagonalSplit.XnZp)
            .FloorCorners(2, 2, 2 * Click, 2 * Click, 0, 2 * Click, DiagonalSplit.XnZp)
            .Walls(new RectangleInt2(3, 2, 3, 2));

        return builder.Build();
    }

    private static void AddGhostBlock(Level level, int x, int z, SectorSurface floor, SectorSurface ceiling)
        => level.Rooms[0].AddObject(level, new GhostBlockInstance { SectorPosition = new VectorInt2(x, z), Floor = floor, Ceiling = ceiling });

    private static GhostBlockInstance GhostBlock(Level level, int x, int z)
        => level.Rooms[0].Sectors[x, z].GhostBlock;

    private static SectorSurface Even(int offset)
        => new() { XnZp = offset, XpZp = offset, XpZn = offset, XnZn = offset };

    private static string Drawn(Level level)
        => string.Join('\n', level.Rooms[0].Sectors.Cast<Sector>().Select(sector => $"{sector.Type} {Heights(sector.Floor)} {Heights(sector.Ceiling)}"));

    private static string Heights(SectorSurface surface)
        => $"{surface.DiagonalSplit} {surface.XnZp} {surface.XpZp} {surface.XpZn} {surface.XnZn}";

    // The file with the new chunks under a name that no version knows, as they are to an older version.
    private static byte[] AsOldFile(byte[] file)
    {
        byte[] old = [.. file];

        for (int index = old.AsSpan().IndexOf(s_chunkName); index >= 0; index = old.AsSpan().IndexOf(s_chunkName))
            old[index] = (byte)'X';

        return old;
    }

    // The file with its ghost blocks in the first form: under the name of the current chunk without its number, and in clicks. The size and the offsets are
    // written with more bytes than they need, so that the chunk is as long as it was. All offsets have to be one click up or down.
    private static byte[] InTheFirstForm(byte[] file)
    {
        byte[] first = [.. file];
        byte[] currentName = "TeGhost2"u8.ToArray();
        int nameLength = currentName.Length - 1;

        for (int name = first.AsSpan().IndexOf(currentName); name >= 0; name = first.AsSpan().IndexOf(currentName))
        {
            first[name - 1] = (byte)nameLength;

            // The two bytes of the size move to the place of the number, and an empty one follows them.
            first[name + nameLength] = first[name + nameLength + 1];
            first[name + nameLength + 1] = (byte)(first[name + nameLength + 2] | 0x80);
            first[name + nameLength + 2] = 0;

            // The number of the object and the two of the sector, then the eight offsets.
            for (int i = 0; i < 8; i++)
            {
                Span<byte> offset = first.AsSpan(name + nameLength + 6 + 2 * i, 2);
                bool up = offset.SequenceEqual<byte>([0x80, 0x02]);
                Assert.IsTrue(up || offset.SequenceEqual<byte>([0x80, 0x7E]), "The offset is one click.");
                (offset[0], offset[1]) = up ? ((byte)0x81, (byte)0x00) : ((byte)0xFF, (byte)0x7F);
            }
        }

        return first;
    }

    // The file with the number of its first room on its last room too, as a damaged file can have it.
    private static byte[] WithTheNumberOfTheFirstRoom(byte[] file)
    {
        byte[] damaged = [.. file];
        byte[] chunk = [3, .. "TeI"u8];
        int value = chunk.Length + 1;

        damaged[damaged.AsSpan().LastIndexOf(chunk) + value] = damaged[damaged.AsSpan().IndexOf(chunk) + value];

        return damaged;
    }

    private static int CountChunks(byte[] file)
        => file.AsSpan().Count(s_chunkName);

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file, out List<string> warnings)
    {
        using var stream = new MemoryStream(file, writable: false);
        var reporter = new CollectingProgressReporter();
        Level level = Prj2Loader.LoadFromPrj2(FileName, stream, reporter, CancellationToken.None, new Prj2Loader.Settings());
        warnings = reporter.Warnings;

        return level;
    }
}
