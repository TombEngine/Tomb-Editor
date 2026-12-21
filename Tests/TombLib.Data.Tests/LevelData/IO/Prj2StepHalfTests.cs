using System.IO;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The step halves of diagonal splits in a PRJ2 file: a step half with heights of its own is saved in a chunk of its sector and comes back as it was,
/// a flat step writes no chunk (so the bytes of such a level are the ones it always had), and a reader that does not know the chunk skips it and
/// gets the flat step.
/// </summary>
[TestClass]
public class Prj2StepHalfTests
{
    private const string FileName = "steps.prj2";
    private const int Click = 256;

    [TestMethod]
    public void DetachedStepHalvesComeBackFromASavedLevelAsTheyWere()
    {
        Level level = CreateLevel(detached: true);
        string saved = Sectors(level);
        byte[] file = Save(level);

        Level loaded = Load(file);

        Assert.AreEqual(saved, Sectors(loaded), "The loaded sectors are the saved ones, step halves included.");
        Assert.AreEqual((-Click, -2 * Click), loaded.Rooms[0].Sectors[1, 1].Floor.GetStepDiagonal());
        Assert.AreEqual((20 * Click, 18 * Click), loaded.Rooms[0].Sectors[3, 3].Ceiling.GetStepDiagonal());
        Assert.IsFalse(loaded.Settings.HasUnknownData, "The chunk is one this version knows.");
    }

    [TestMethod]
    public void AStepHalfThatIsFlatAtItsApexIsSavedAsTheFlatStepItIs()
    {
        Level flat = CreateLevel(detached: false);
        Level detachedButFlat = CreateLevel(detached: false);

        foreach (Sector sector in detachedButFlat.Rooms[0].Sectors)
        {
            if (sector.Floor.DiagonalSplit != DiagonalSplit.None)
            {
                (int atLowXEnd, int atHighXEnd) = sector.Floor.GetStepDiagonal();
                sector.Floor.SetStepDiagonal(atLowXEnd, atHighXEnd);
            }
        }

        byte[] file = Save(flat);
        Level loaded = Load(file);

        CollectionAssert.AreEqual(file, Save(detachedButFlat), "No step half chunk is written for a step half at its apex.");
        Assert.AreEqual(Sectors(flat), Sectors(loaded), "A level without the chunk loads with its flat steps.");
        Assert.IsFalse(loaded.Rooms[0].Sectors[1, 1].Floor.StepHalfDetached);
    }

    [TestMethod]
    public void AReaderThatDoesNotKnowTheStepHalfChunkSkipsItAndKeepsTheRestOfTheSector()
    {
        Level level = CreateLevel(detached: true);
        byte[] file = Save(level);

        // Give the floor step half chunk of one sector an id that this version does not know, as the chunk is to an older version.
        int offset = IndexOf(file, ChunkBytes(Prj2Chunks.SectorFloorStepHalf, -Click, -2 * Click));
        Assert.IsTrue(offset >= 0, "The floor step half chunk is in the file.");
        file[offset + 1] = 13; // After the length of the id.

        Level loaded = Load(file);
        Sector sector = loaded.Rooms[0].Sectors[1, 1];

        Assert.IsTrue(loaded.Settings.HasUnknownData, "The reader reports data it does not know.");
        Assert.IsFalse(sector.Floor.StepHalfDetached, "The step half is the flat step.");
        Assert.AreEqual(level.Rooms[0].Sectors[1, 1].Floor.XnZp, sector.Floor.XnZp, "The floor corners of the sector are read.");
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Floor.DiagonalSplit);
        Assert.AreEqual((20 * Click, 18 * Click), loaded.Rooms[0].Sectors[3, 3].Ceiling.GetStepDiagonal(), "Every other step half chunk is read.");
    }

    /// <summary>
    /// A room with a diagonal floor step in each of the four directions and a diagonal ceiling step; with <paramref name="detached"/>, two of the
    /// floor steps and the ceiling step have heights of their own.
    /// </summary>
    private static Level CreateLevel(bool detached)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Steps", 6, 6, slot: 0, ceiling: 16 * Click);

        room.FloorCorners(1, 1, Click, 0, 0, 0, DiagonalSplit.XpZn)
            .FloorCorners(2, 1, 0, 0, Click, 0, DiagonalSplit.XnZp)
            .FloorCorners(3, 1, 0, 0, 0, Click, DiagonalSplit.XpZp)
            .FloorCorners(4, 1, 0, Click, 0, 0, DiagonalSplit.XnZn)
            .CeilingCorners(3, 3, 15 * Click, 16 * Click, 16 * Click, 16 * Click, DiagonalSplit.XnZn);

        if (detached)
        {
            Sector[,] sectors = room.Room.Sectors;

            sectors[1, 1].Floor.SetStepDiagonal(-Click, -2 * Click);
            sectors[3, 1].Floor.SetStepDiagonal(Click, 0);
            sectors[3, 3].Ceiling.SetStepDiagonal(20 * Click, 18 * Click);
        }

        return builder.Build();
    }

    /// <summary>A sector sub-chunk as the writer stores it: its id, its size in one byte, and the two heights.</summary>
    private static byte[] ChunkBytes(ChunkId id, int atLowXEnd, int atHighXEnd)
    {
        byte[] idBytes = Encode(writer => id.ToStream(writer));
        byte[] data = Encode(writer =>
        {
            LEB128.Write(writer, atLowXEnd);
            LEB128.Write(writer, atHighXEnd);
        });

        return [.. idBytes, (byte)data.Length, .. data];
    }

    private static byte[] Encode(Action<BinaryWriterFast> write)
    {
        using var stream = new MemoryStream();

        using (var writer = new BinaryWriterFast(stream))
            write(writer);

        return stream.ToArray();
    }

    private static int IndexOf(byte[] file, byte[] pattern)
    {
        for (int i = 0; i + pattern.Length <= file.Length; i++)
        {
            if (file.AsSpan(i, pattern.Length).SequenceEqual(pattern))
                return i;
        }

        return -1;
    }

    /// <summary>The lines of the level dump that describe sectors; the loader changes some settings (the file name among them) that do not matter here.</summary>
    private static string Sectors(Level level)
        => string.Join('\n', LevelTextDump.Create(level).Split('\n').Where(line => line.Contains(" sector[", StringComparison.Ordinal)));

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
