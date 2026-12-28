using System.IO;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>A level with diagonal steps of every shape, also beside portals and in flip rooms, compiles to the same file after it was saved and loaded.</summary>
[TestClass]
[DoNotParallelize]
public class SavedStepsCompileTests
{
    private const string FileName = "steps.prj2";
    private const int Click = Level.FullClickHeight;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AStepWithASplitAndAStepPastItsMainHalfCompileAlike(TRVersion.Game version)
    {
        AssertCompilesAlike(version, builder =>
        {
            RoomBuilder steps = builder.AddRoom("Steps", 10, 10, ceiling: 20 * Click);

            for (int x = 1; x < 9; x++)
            {
                for (int z = 1; z < 4; z++)
                    steps.Room.Sectors[x, z].Floor.SetHeight(8 * Click);
            }

            for (int i = 0; i < s_splits.Length; i++)
            {
                DiagonalSplit split = s_splits[i];

                // The sectors around it are as high as its main half, so its extra split cuts only the wall between the halves.
                Sector cut = steps.Room.Sectors[2 * i + 1, 2];
                cut.Floor.DiagonalSplit = split;
                cut.Floor.SetHeight(split.GetApex(), 0);
                cut.ExtraFloorSplits.Add(new SectorSplit(4 * Click));

                // A flat step with one corner of its main half lowered past the step half.
                Sector past = steps.Room.Sectors[2 * i + 1, 6];
                past.Floor.SetHeight(4 * Click);
                past.Floor.DiagonalSplit = split;
                past.Floor.SetHeight(split.GetApex(), 0);
                past.Floor.SetHeight(split.GetDiagonalCorners().AtLowXEnd, -3 * Click);
            }

            foreach (Sector sector in steps.Room.Sectors)
                sector.FixHeights();
        });
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TR4, 2)]
    [DataRow(TRVersion.Game.TombEngine, 1)]
    [DataRow(TRVersion.Game.TombEngine, 2)]
    public void RandomStepsCompileAlike(TRVersion.Game version, int seed)
    {
        const int RoomsPerSide = 6;

        var shapes = new RandomRooms(seed, maxSplits: 3);

        AssertCompilesAlike(version, builder =>
        {
            for (int i = 0; i < RoomsPerSide * RoomsPerSide; i++)
                shapes.Create(builder.Level, i % RoomsPerSide * RandomRooms.Size, i / RoomsPerSide * RandomRooms.Size);
        });
    }

    // Pairs of rooms with a wall portal between them. In turn none, the first, the second and both have a flip room; the walls keep the splits that they had before the portal.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void RoomsBesideAPortalCompileAlike(TRVersion.Game version)
    {
        const int Pairs = 24;
        const int Last = RandomRooms.Size - 1;

        var shapes = new RandomRooms(seed: 3, maxSplits: 3);

        AssertCompilesAlike(version, builder =>
        {
            for (int i = 0; i < Pairs; i++)
            {
                int x = i % 6 * 2 * RandomRooms.Size;
                int z = i / 6 * RandomRooms.Size;
                Room left = shapes.Create(builder.Level, x, z);
                Room right = shapes.Create(builder.Level, x + Last - 1, z);
                left.AddObject(builder.Level, new PortalInstance(new RectangleInt2(Last, 1, Last, Last - 1), PortalDirection.WallPositiveX, right));

                foreach ((Room room, bool isFlipped) in new[] { (left, i % 2 == 1), (right, i % 4 >= 2) })
                {
                    if (!isFlipped)
                        continue;

                    room.BuildGeometry();

                    foreach (Sector sector in builder.AddFlipRoom(room, 1).Room.Sectors)
                    {
                        if (sector.Type != SectorType.BorderWall)
                            shapes.Shape(sector);
                    }
                }
            }
        });
    }

    private static void AssertCompilesAlike(TRVersion.Game version, Action<LevelBuilder> shape)
    {
        Level level = CompileLevels.Build(shape, version);
        RemoveHiddenTextures(level);

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;

        Level loaded = Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
        TakeSettings(loaded, level);

        CompiledOutput before = CompiledOutput.Of(level);
        CompiledOutput after = CompiledOutput.Of(loaded);

        Assert.AreEqual(string.Empty, string.Join("\n", LineDiff.Compare(before.Portable, after.Portable)));
        Assert.AreEqual(before.WindowsOnly, after.WindowsOnly);
    }

    // The file holds only the textures of faces that are drawn. The compilers also read the one on the floor of a wall, for the sound of the steps.
    private static void RemoveHiddenTextures(Level level)
    {
        foreach (Room room in level.ExistingRooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    foreach (SectorFace face in room.Sectors[x, z].GetFaceTextures().Select(static texture => texture.Key).Where(face => !room.IsFaceDefined(x, z, face)).ToList())
                        room.Sectors[x, z].SetFaceTexture(face, TextureArea.None);
                }
            }
        }
    }

    // The texture and the wad of the level are in memory, so the loaded level finds no files for them and takes them from the saved one.
    private static void TakeSettings(Level loaded, Level saved)
    {
        LevelTexture texture = saved.Settings.Textures[0];

        foreach (Sector sector in loaded.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()))
        {
            foreach ((SectorFace face, TextureArea area) in sector.GetFaceTextures().ToList())
                sector.SetFaceTexture(face, area with { Texture = texture });
        }

        loaded.ApplyNewLevelSettings(saved.Settings);

        foreach (Room room in loaded.ExistingRooms)
            room.BuildGeometry();
    }
}
