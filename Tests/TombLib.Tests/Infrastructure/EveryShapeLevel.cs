using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// A small level whose first room has every kind of face that a room can have: diagonal steps whose halves cross, are apart or are flat, a diagonal wall,
/// a wall, neighbors whose heights cross, folded floors and ceilings, extra splits, a ghost block, and portals to a flooded pit and to a room with a flip room.
/// </summary>
internal static class EveryShapeLevel
{
    private const int Click = Level.FullClickHeight;

    // The order in which the textures of a sector are set: no order that a sort by the number of the face gives.
    private const int OrderStep = 37;

    /// <summary>The faces of a sector in the order in which <see cref="SetTexturesInMixedOrder"/> sets their textures.</summary>
    public static IReadOnlyList<SectorFace> MixedOrder { get; } =
        [.. Enumerable.Range(0, (int)SectorFace.Count).Select(static index => (SectorFace)(index * OrderStep % (int)SectorFace.Count))];

    /// <summary>Adds the rooms to a level. Their faces have no textures.</summary>
    /// <param name="builder">The builder of the level.</param>
    public static void Shape(LevelBuilder builder)
    {
        RoomBuilder shapes = builder.AddRoom("Shapes", 8, 6);
        RoomBuilder side = builder.AddRoom("Side", 4, 4, new VectorInt3(6, 2 * Click, 1), ceiling: 8 * Click);
        RoomBuilder pit = builder.AddRoom("Pit", 3, 3, new VectorInt3(5, -4 * Click, 0), ceiling: 4 * Click);

        // The halves of a floor step and of a ceiling step that cross, and those of one that do not.
        shapes.FloorCorners(1, 1, 3 * Click, 3 * Click, Click, 3 * Click, DiagonalSplit.XnZp)
            .StepHalf(1, 1, floor: true, Click, 4 * Click)
            .CeilingCorners(1, 1, 9 * Click, 9 * Click, 11 * Click, 9 * Click, DiagonalSplit.XnZp)
            .StepHalf(1, 1, floor: false, 11 * Click, 8 * Click)
            .FloorCorners(3, 1, 0, 2 * Click, 2 * Click, 3 * Click, DiagonalSplit.XpZn)
            .StepHalf(3, 1, floor: true, 0, Click)
            .CeilingCorners(3, 1, 12 * Click, 10 * Click, 10 * Click, 10 * Click, DiagonalSplit.XpZn);

        shapes.DiagonalWall(5, 1, DiagonalSplit.XpZp)
            .Walls(new RectangleInt2(4, 3, 4, 3));

        // Two sectors whose floors and ceilings cross at the edge between them, so that walls of both stand there back to back.
        shapes.FloorCorners(1, 3, 0, 3 * Click, 0, 0)
            .FloorCorners(2, 3, 0, 0, 0, 3 * Click, splitToggled: true)
            .CeilingCorners(1, 3, 12 * Click, 9 * Click, 12 * Click, 12 * Click)
            .CeilingCorners(2, 3, 12 * Click, 12 * Click, 12 * Click, 9 * Click, splitToggled: true);

        shapes.Floor(new RectangleInt2(5, 4, 5, 4), 3 * Click)
            .FloorSplit(5, 4, new SectorSplit(2 * Click))
            .FloorSplit(5, 4, new SectorSplit(Click))
            .Ceiling(new RectangleInt2(5, 4, 5, 4), 9 * Click)
            .CeilingSplit(5, 4, new SectorSplit(11 * Click));

        shapes.GhostBlock(3, 4, new SectorSurface { XnZp = Click, XpZp = Click }, default);

        side.Floor(new RectangleInt2(1, 1, 1, 1), 2 * Click);
        builder.AddFlipRoom(side.Room, group: 1).Floor(new RectangleInt2(1, 1, 2, 2), Click);
        pit.Room.Properties.Type = RoomType.Water;

        shapes.Portal(new RectangleInt2(7, 2, 7, 3), PortalDirection.WallPositiveX, side.Room);
        shapes.Portal(new RectangleInt2(6, 1, 6, 1), PortalDirection.Floor, pit.Room);

        // A point light takes no cosine, whose last bit can differ between platforms.
        shapes.Add(new LightInstance(LightType.Point)
        {
            Position = new Vector3(3584.0f, 1536.0f, 2560.0f),
            Color = new Vector3(1.0f, 0.75f, 0.5f),
            Intensity = 0.75f,
            InnerRange = 1.0f,
            OuterRange = 6.0f
        });
    }

    /// <summary>
    /// Sets a texture on every face of the rooms of a level, also on those that no sector has now, in <see cref="MixedOrder"/>. The faces differ in their
    /// part of the picture and in their options, and some of them are invisible.
    /// </summary>
    /// <param name="level">The level, whose faces have no textures.</param>
    /// <param name="texture">The picture, of 256 by 256 pixels.</param>
    public static void SetTexturesInMixedOrder(Level level, Texture texture)
    {
        foreach (Room room in level.ExistingRooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    foreach (SectorFace face in MixedOrder)
                        room.Sectors[x, z].SetFaceTexture(face, TextureOf(texture, x, z, face));
                }
            }
        }
    }

    /// <summary>Gets the texture of a face: an even part of the picture that is not the same after any turn, so its corners cannot change places unseen.</summary>
    /// <param name="texture">The picture, of 256 by 256 pixels.</param>
    /// <param name="x">The X position of the sector.</param>
    /// <param name="z">The Z position of the sector.</param>
    /// <param name="face">The face.</param>
    public static TextureArea TextureOf(Texture texture, int x, int z, SectorFace face)
    {
        int pick = x * 7 + z * 3 + (int)face;

        if (pick % 11 == 0)
            return TextureArea.Invisible;

        var corner = new Vector2(pick % 4 * 64.0f, pick / 4 % 4 * 64.0f);

        return new TextureArea
        {
            Texture = texture,
            TexCoord0 = corner,
            TexCoord1 = corner + new Vector2(48.0f, 0.0f),
            TexCoord2 = corner + new Vector2(64.0f, 32.0f),
            TexCoord3 = corner + new Vector2(0.0f, 16.0f),
            ParentArea = new Rectangle2(corner, corner + new Vector2(64.0f, 64.0f)),
            BlendMode = pick % 7 == 0 ? BlendMode.Additive : BlendMode.Normal,
            DoubleSided = pick % 5 == 0
        };
    }
}
