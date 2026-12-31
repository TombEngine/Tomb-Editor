using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// A room that is turned or mirrored takes the textures of its floors and ceilings with it: each corner of a triangle shows the same point of the texture as before, whether the surface folds, has
/// a diagonal step, or is flat beside a triangular portal.
/// </summary>
[TestClass]
public class TransformedRoomTextureTests
{
    private const int LowerHeight = 2048;

    private static readonly VectorInt2 s_sector = new(2, 4);
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void ASquareWithATriangularPortal_KeepsItsTexture(bool isFloor, bool isDiagonalTurned)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            AssertKeepsTextures(isFloor, expectedTriangles: 1, split.ToString(), (lower, upper) =>
            {
                // The diagonal wall in the other room leaves half of the sector open.
                (isFloor ? lower : upper).DiagonalWall(s_sector.X, s_sector.Y, split);
                lower.Portal(new RectangleInt2(s_sector, s_sector), PortalDirection.Ceiling, upper.Room);

                int height = isFloor ? 0 : LowerHeight;
                Corners(isFloor ? upper : lower, isFloor, height, height, height, height, DiagonalSplit.None, isDiagonalTurned);
            });
        }
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void ASurfaceThatFoldsOrHasADiagonalStep_KeepsItsTextures(bool isFloor, bool isDiagonalTurned)
    {
        int height = isFloor ? 256 : LowerHeight - 256;

        foreach (DiagonalSplit split in s_splits.Prepend(DiagonalSplit.None))
        {
            AssertKeepsTextures(isFloor, expectedTriangles: 2, split.ToString(), (lower, upper)
                => Corners(isFloor ? upper : lower, isFloor, height, height, split == DiagonalSplit.None ? height + 128 : height, height, split, isDiagonalTurned));
        }
    }

    private static void Corners(RoomBuilder room, bool isFloor, int xnZp, int xpZp, int xpZn, int xnZn, DiagonalSplit split, bool isDiagonalTurned)
    {
        if (isFloor)
            room.FloorCorners(s_sector.X, s_sector.Y, xnZp, xpZp, xpZn, xnZn, split, isDiagonalTurned);
        else
            room.CeilingCorners(s_sector.X, s_sector.Y, xnZp, xpZp, xpZn, xnZn, split, isDiagonalTurned);
    }

    // Builds two rooms, one above the other, for each way to turn and mirror them, and compares the textures of the upper floor or the lower ceiling.
    private static void AssertKeepsTextures(bool isFloor, int expectedTriangles, string name, Action<RoomBuilder, RoomBuilder> shape)
    {
        for (int turns = 0; turns < 4; turns++)
        {
            foreach (bool isMirrored in new[] { false, true })
            {
                var transformation = new RectTransformation { MirrorX = isMirrored, QuadrantRotation = turns };
                var builder = new LevelBuilder(TRVersion.Game.TombEngine);
                RoomBuilder lower = builder.AddRoom("Lower", 7, 7, ceiling: LowerHeight);
                RoomBuilder upper = builder.AddRoom("Upper", 7, 7, new VectorInt3(0, LowerHeight, 0));

                shape(lower, upper);

                Level level = builder.Build();
                Room room = (isFloor ? upper : lower).Room;
                SetTextures(room, isFloor);

                List<HashSet<(SectorEdge, Vector2)>> expected = [.. ReadTriangles(room, s_sector, isFloor)
                    .Select(triangle => triangle.Select(corner => (Move(corner.Key, transformation), corner.Value)).ToHashSet())];

                VectorInt2 position = transformation.Transform(s_sector, room.SectorSize);
                IReadOnlyList<Room> transformed = level.TransformRooms([lower.Room, upper.Room], transformation, new VectorInt2(3, 3));

                foreach (Room newRoom in transformed)
                    newRoom.BuildGeometry();

                List<HashSet<(SectorEdge, Vector2)>> actual = [.. ReadTriangles(transformed[isFloor ? 1 : 0], position, isFloor)
                    .Select(triangle => triangle.Select(corner => (corner.Key, corner.Value)).ToHashSet())];

                Assert.AreEqual(expectedTriangles, expected.Count, name);
                Assert.AreEqual(expectedTriangles, actual.Count, name);

                foreach (HashSet<(SectorEdge, Vector2)> triangle in expected)
                    Assert.IsTrue(actual.Any(triangle.SetEquals), $"{name}, {turns} turns, mirrored {isMirrored}: {string.Join(" ", triangle)} is not in {string.Join(" | ", actual.Select(other => string.Join(" ", other)))}");
            }
        }
    }

    // Gives the two faces different parts of a texture, so that they cannot be taken for each other.
    private static void SetTextures(Room room, bool isFloor)
    {
        TextureArea first = FaceTextures.Tile;
        first.TexCoord3 = first.TexCoord2;

        TextureArea second = first;
        second.TexCoord0 += new Vector2(128, 0);
        second.TexCoord1 += new Vector2(128, 0);
        second.TexCoord2 += new Vector2(128, 0);
        second.TexCoord3 = second.TexCoord2;

        Sector sector = room.Sectors[s_sector.X, s_sector.Y];
        sector.SetFaceTexture(isFloor ? SectorFace.Floor : SectorFace.Ceiling, first);
        sector.SetFaceTexture(isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2, second);
        room.BuildGeometry();
    }

    private static IEnumerable<Dictionary<SectorEdge, Vector2>> ReadTriangles(Room room, VectorInt2 position, bool isFloor)
        => new[] { isFloor ? SectorFace.Floor : SectorFace.Ceiling, isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2 }
            .Select(face => FaceTextureCorners.Of(room, position, face))
            .Where(static corners => corners.Count > 0);

    // Moves a corner as the sectors move: the corners are the sectors of a square of two by two.
    private static SectorEdge Move(SectorEdge corner, RectTransformation transformation)
    {
        var place = new VectorInt2(corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1 : 0, corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1 : 0);
        VectorInt2 moved = transformation.Transform(place, new VectorInt2(2, 2));

        return (moved.X, moved.Y) switch
        {
            (0, 1) => SectorEdge.XnZp,
            (1, 1) => SectorEdge.XpZp,
            (1, 0) => SectorEdge.XpZn,
            _ => SectorEdge.XnZn
        };
    }
}
