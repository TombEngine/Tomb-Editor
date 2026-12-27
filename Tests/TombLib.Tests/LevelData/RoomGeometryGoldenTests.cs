using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The geometry that <see cref="RoomGeometry"/> builds for rooms made in code, compared with goldens: the vertex positions, normals, editor UVs and
/// textures of every face in the vertex range lookup, the face shapes, the vertex colors after a relight, and the vertex and face counts of
/// <see cref="RoomGeometryStatisticsExtensions.GetGeometryStatistics"/>. The editor draws, picks and lights this geometry and the level compilers read it,
/// so a change to any number in it has to be a deliberate one.
/// </summary>
/// <remarks>
/// The geometry is plain float arithmetic and square roots, which give the same bits on every platform. The relight of the fixture's spot light also
/// takes cosines and sines through the C runtime, whose last bit may differ between Windows and Linux; the goldens were written on Linux.
/// </remarks>
[TestClass]
public class RoomGeometryGoldenTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Goldens", "RoomGeometry");

    [TestMethod]
    public void TheGeometryOfTheFixtureLevelIsWhatTheGoldenSays()
    {
        Level level = FixtureLevel.CreateLevel().Level;

        Relight(level);

        Golden.Verify(s_goldenFolder, "FixtureLevel", RoomGeometryDump.Create(level));
    }

    // The geometry does not depend on the game version, the statistics do: a legacy game counts a double-sided face twice, and TombEngine allows
    // larger texture coordinates.
    [TestMethod]
    public void TheStatisticsOfEveryGameVersionAreWhatTheGoldenSays()
    {
        Level fixture = FixtureLevel.CreateLevel().Level;
        Level shapes = BuildShapes();
        var text = new StringBuilder();

        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            text.Append("== ").Append(version).AppendLine(" ==");
            AppendStatistics(text, fixture, version);
            AppendStatistics(text, shapes, version);
        }

        Golden.Verify(s_goldenFolder, "Statistics", text.ToString());
    }

    [TestMethod]
    [DataRow("DiagonalSplits")]
    [DataRow("Slopes")]
    [DataRow("Steps")]
    [DataRow("Walls")]
    public void TheGeometryOfTheShapesOfThePathfindingLevelsIsWhatTheGoldenSays(string levelName)
    {
        Level level = PathfindingLevels.Build(levelName, TRVersion.Game.TR4);

        Relight(level);

        Golden.Verify(s_goldenFolder, levelName, RoomGeometryDump.Create(level));
    }

    [TestMethod]
    public void TheGeometryOfCeilingShapesAndTexturedPortalsIsWhatTheGoldenSays()
    {
        Level level = BuildShapes();

        Relight(level);

        Golden.Verify(s_goldenFolder, "Shapes", RoomGeometryDump.Create(level));
    }

    // Every shape in one room, with the textures set in another order than the faces are built and looked up in.
    [TestMethod]
    public void TheGeometryOfARoomWithEveryShapeIsWhatTheGoldenSays()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        EveryShapeLevel.Shape(builder);
        EveryShapeLevel.SetTexturesInMixedOrder(builder.Level, new TexturePictures.Picture(ImageC.CreateNew(256, 256)));
        Level level = builder.Build();

        Relight(level);

        Golden.Verify(s_goldenFolder, "EveryShape", RoomGeometryDump.Create(level));
    }

    // The legacy build is the one that the import of a PRJ file runs. It reads one extra floor and one extra ceiling split of every sector, which a
    // PRJ file always has, so the rooms get them first, at the height of the floor and of the ceiling, as the import gives a sector without a step.
    [TestMethod]
    public void TheLegacyGeometryOfCeilingShapesAndTexturedPortalsIsWhatTheGoldenSays()
    {
        Level level = BuildShapes();

        foreach (Room room in level.ExistingRooms)
        {
            AddPrjSplits(room);
            room.BuildGeometry(useLegacyCode: true);
            room.RebuildLighting(highQualityLighting: false);
        }

        Golden.Verify(s_goldenFolder, "Shapes.Legacy", RoomGeometryDump.Create(level));
    }

    [TestMethod]
    public void TheGeometryIsTheSameWhenItIsBuiltAgain()
    {
        Level level = BuildShapes();

        foreach (Room room in level.ExistingRooms)
            room.RebuildLighting(highQualityLighting: false);

        string first = RoomGeometryDump.Create(level);

        foreach (Room room in level.ExistingRooms)
            room.Rebuild(relight: true);

        Assert.AreEqual(first, RoomGeometryDump.Create(level), "A second build and relight of unchanged rooms gives the same geometry and colors.");
    }

    private static void Relight(Level level)
    {
        foreach (Room room in level.ExistingRooms)
            room.RebuildLighting(highQualityLighting: false);
    }

    private static void AppendStatistics(StringBuilder text, Level level, TRVersion.Game version)
    {
        TRVersion.Game original = level.Settings.GameVersion;

        level.Settings.GameVersion = version;

        foreach (Room room in level.ExistingRooms)
        {
            room.GetGeometryStatistics(out int vertices, out int faces);
            text.Append(room.Name).Append(": vertices=").Append(vertices).Append(" faces=").Append(faces).AppendLine();
        }

        level.Settings.GameVersion = original;
    }

    private static void AddPrjSplits(Room room)
    {
        foreach (Sector sector in room.Sectors)
        {
            bool addFloorSplit = sector.ExtraFloorSplits.Count == 0;
            bool addCeilingSplit = sector.ExtraCeilingSplits.Count == 0;

            for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
            {
                if (addFloorSplit)
                    sector.SetHeight(SectorVerticalPart.Floor2, edge, sector.Floor.GetHeight(edge));

                if (addCeilingSplit)
                    sector.SetHeight(SectorVerticalPart.Ceiling2, edge, sector.Ceiling.GetHeight(edge));
            }
        }
    }

    // Two rooms with the shapes that the other levels lack: diagonal ceiling splits toward every corner, toggled and not, ceiling slopes and steps toward
    // the four directions, floor steps with extra floor and ceiling splits, a diagonal wall beside raised floor, and a wall portal with textured faces
    // to a room whose floor and ceiling are higher, so the portal has floor, middle and ceiling parts. Every face is textured, so the statistics count
    // all of them, and a point light gives the colors.
    private static Level BuildShapes()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder shapes = builder.AddRoom("Shapes", 12, 10, ceiling: 16 * Click);
        RoomBuilder side = builder.AddRoom("Side", 6, 6, new VectorInt3(10, 2 * Click, 2), ceiling: 14 * Click);
        DiagonalSplit[] corners = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

        for (int i = 0; i < corners.Length; i++)
        {
            int low = 12 * Click;
            int high = 16 * Click;

            LowerCorner(shapes, 1 + i, 1, corners[i], low, high, toggled: false);
            LowerCorner(shapes, 1 + i, 2, corners[i], low, high, toggled: true);
        }

        shapes.CeilingSlope(new RectangleInt2(6, 1, 8, 1), Direction.PositiveX, Click, 12 * Click)
            .CeilingSlope(new RectangleInt2(6, 2, 8, 2), Direction.NegativeX, Click, 12 * Click)
            .CeilingSlope(new RectangleInt2(9, 1, 9, 3), Direction.PositiveZ, Click, 12 * Click)
            .CeilingSteps(new RectangleInt2(6, 3, 8, 3), Direction.NegativeX, Click, 13 * Click)
            .FloorSteps(new RectangleInt2(1, 4, 4, 4), Direction.PositiveX, Click)
            .FloorSplit(2, 4, new SectorSplit(-Click, -Click, -Click, -Click))
            .CeilingSplit(3, 4, new SectorSplit(15 * Click))
            .FloorCorners(5, 6, 2 * Click, 2 * Click, 2 * Click, 2 * Click)
            .DiagonalWall(6, 6, DiagonalSplit.XnZn)
            .FloorSlope(new RectangleInt2(1, 6, 4, 6), Direction.NegativeZ, 2 * Click);

        side.Floor(new RectangleInt2(1, 1, 4, 4), Click);
        shapes.Portal(new RectangleInt2(11, 3, 11, 6), PortalDirection.WallPositiveX, side.Room, PortalOpacity.TraversableFaces);
        shapes.Add(new LightInstance(LightType.Point) { Position = new Vector3(4608.0f, 2048.0f, 4608.0f), Intensity = 0.7f, InnerRange = 2.0f, OuterRange = 9.0f });

        Level level = builder.Build();
        var picture = new TexturePictures.Picture(ImageC.CreateNew(256, 256));

        foreach (Room room in level.ExistingRooms)
            TextureEveryFace(room, picture);

        return builder.Build();
    }

    private static void LowerCorner(RoomBuilder room, int x, int z, DiagonalSplit corner, int low, int high, bool toggled)
    {
        room.CeilingCorners(x, z,
            corner == DiagonalSplit.XnZp ? low : high,
            corner == DiagonalSplit.XpZp ? low : high,
            corner == DiagonalSplit.XpZn ? low : high,
            corner == DiagonalSplit.XnZn ? low : high,
            corner, toggled);
    }

    private static void TextureEveryFace(Room room, Texture texture)
    {
        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(0.0f, 0.0f),
            TexCoord1 = new Vector2(64.0f, 0.0f),
            TexCoord2 = new Vector2(64.0f, 64.0f),
            TexCoord3 = new Vector2(0.0f, 64.0f),
            ParentArea = new Rectangle2(0.0f, 0.0f, 64.0f, 64.0f)
        };

        foreach (SectorFaceIdentity identity in room.RoomGeometry.VertexRangeLookup.Keys)
            room.Sectors[identity.Position.X, identity.Position.Y].SetFaceTexture(identity.Face, area);
    }
}
