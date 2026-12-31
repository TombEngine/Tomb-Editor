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
/// The diagonal of a ghost block in a PRJ2 file: it comes back as it was, a ghost block without one keeps the bytes it always had, an older version reads the offsets of the four corners, and data
/// that this version does not know is reported.
/// </summary>
[TestClass]
public class Prj2GhostBlockDiagonalTests
{
    private const string FileName = "diagonals.prj2";
    private const int Click = Level.FullClickHeight;

    private static readonly byte[] s_chunkName = "TeGhostDiag"u8.ToArray();

    [TestMethod]
    public void StepsAndWallsComeBackAsTheyWere()
    {
        SectorSurface step = Halves(DiagonalSplit.XpZn, 3, 1);
        SectorSurface tilted = Halves(DiagonalSplit.XnZn, -2, 5);
        tilted.SetStepDiagonal(-300, 7 * Click);
        SectorSurface tiltedWall = Halves(DiagonalSplit.XnZp, 0, -3);
        tiltedWall.SetStepDiagonal(0, -1);

        (SectorSurface Floor, SectorSurface Ceiling, bool Wall)[] shapes =
        [
            (step, default, false),
            (default, step, false),
            (step, tilted, false),
            (tilted, step, false),
            (Halves(DiagonalSplit.XnZp, 0, 0), Halves(DiagonalSplit.XnZp, 0, 0), true),
            (tiltedWall, Halves(DiagonalSplit.XnZp, 0, 2), true)
        ];

        Level level = CreateLevel();

        for (int i = 0; i < shapes.Length; i++)
            Add(level, i + 1, shapes[i].Floor, shapes[i].Ceiling, shapes[i].Wall);

        Level loaded = Load(Save(level));

        for (int i = 0; i < shapes.Length; i++)
            Assert.IsTrue(GhostBlock(loaded, i + 1).HasShape(shapes[i].Floor, shapes[i].Ceiling, shapes[i].Wall), $"Shape {i}: {GhostBlock(loaded, i + 1).InfoMessage()}");

        Assert.IsFalse(loaded.Settings.HasUnknownData);

        byte[] again = Save(loaded);
        CollectionAssert.AreEqual(again, Save(Load(again)), "Saved once more, the file has the same bytes.");
    }

    [TestMethod]
    public void AGhostBlockWithoutADiagonalKeepsItsBytes()
    {
        Level level = CreateLevel();
        Add(level, 1, new SectorSurface { XnZp = Click, XpZn = -Click }, default, wallHalf: false);
        byte[] before = Save(level);

        Assert.AreEqual(0, before.AsSpan().Count(s_chunkName));

        GhostBlock(level, 1).SetDiagonalWall();
        Assert.AreEqual(1, Save(level).AsSpan().Count(s_chunkName));

        GhostBlock(level, 1).RemoveDiagonal();
        CollectionAssert.AreEqual(before, Save(level));
    }

    [TestMethod]
    public void AVersionThatDoesNotKnowTheDiagonalShowsTheFourCorners()
    {
        Level level = CreateLevel();
        Add(level, 1, Halves(DiagonalSplit.XpZn, 3, 1), default, wallHalf: false);
        byte[] file = Save(level);
        file[file.AsSpan().IndexOf(s_chunkName)] = (byte)'X';

        Level loaded = Load(file);

        Assert.AreEqual(new SectorSurface { XnZp = Click, XpZp = 3 * Click, XpZn = 3 * Click, XnZn = 3 * Click }, GhostBlock(loaded, 1).Floor);
        Assert.IsFalse(GhostBlock(loaded, 1).HasDiagonal);
        Assert.IsTrue(loaded.Settings.HasUnknownData);
    }

    [TestMethod]
    public void FlagsOfANewerVersionAreReported_AndTheDiagonalStays()
    {
        Level level = CreateLevel();
        Add(level, 1, Halves(DiagonalSplit.XnZp, 0, 0), Halves(DiagonalSplit.XnZp, 0, 0), wallHalf: true);
        byte[] file = Save(level);

        // The flags are the last two bytes of the chunk, whose size is stored after its name; bit 9 is the third one of the second byte.
        int size = file.AsSpan().IndexOf(s_chunkName) + s_chunkName.Length;
        file[size + file[size]] |= 0x04;

        Level loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.IsTrue(GhostBlock(loaded, 1).HasWallHalf);
    }

    [TestMethod]
    public void AWallWithoutADiagonalInTheCeilingIsReportedAndLeftOut()
    {
        Level level = CreateLevel();
        Add(level, 1, Halves(DiagonalSplit.XnZp, 0, 0), Halves(DiagonalSplit.XnZp, 0, 0), wallHalf: true);
        byte[] file = Save(level);
        int size = file.AsSpan().IndexOf(s_chunkName) + s_chunkName.Length;
        file[size + file[size] - 1] &= 0x87;

        Level loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.IsFalse(GhostBlock(loaded, 1).HasWallHalf);
        Assert.AreEqual(DiagonalSplit.XnZp, GhostBlock(loaded, 1).Floor.DiagonalSplit);
    }

    [TestMethod]
    public void ACopiedGhostBlockKeepsItsDiagonal()
    {
        Level level = CreateLevel();
        Add(level, 1, default, default, wallHalf: false);
        GhostBlock(level, 1).SetDiagonalWall();

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2OnlyObjects(stream, level, [GhostBlock(level, 1)]);
        stream.Position = 0;
        var pasted = (GhostBlockInstance)Prj2Loader.LoadFromPrj2OnlyObjects(FileName, level, stream, new Prj2Loader.Settings()).Objects.Single();

        Assert.IsTrue(pasted.HasWallHalf);
    }

    private static Level CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        builder.AddRoom("Ghosts", 9, 3, slot: 0);

        return builder.Build();
    }

    private static void Add(Level level, int x, SectorSurface floor, SectorSurface ceiling, bool wallHalf)
    {
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(x, 1) };
        ghostBlock.SetShape(floor, ceiling, wallHalf);
        level.Rooms[0].AddObject(level, ghostBlock);
    }

    private static GhostBlockInstance GhostBlock(Level level, int x)
        => level.Rooms[0].Sectors[x, 1].GhostBlock;

    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { XnZp = main * Click, XpZp = main * Click, XpZn = main * Click, XnZn = main * Click, DiagonalSplit = split };
        surface.SetHeight(split switch
        {
            DiagonalSplit.XnZp => SectorEdge.XpZn,
            DiagonalSplit.XpZp => SectorEdge.XnZn,
            DiagonalSplit.XpZn => SectorEdge.XnZp,
            _ => SectorEdge.XpZp
        }, step * Click);

        return surface;
    }

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);
        return Prj2Loader.LoadFromPrj2(FileName, stream, new CollectingProgressReporter(), CancellationToken.None, new Prj2Loader.Settings());
    }
}
