using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Surfaces;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.Texturing;

/// <summary>
/// The Grid paint tool on walls, which stretches a texture over the whole wall of a block, whatever its pieces are.
/// </summary>
[TestClass]
[DoNotParallelize]
public class GridPaintTests
{
    private const int Size = 12;
    private const int Click = Level.FullClickHeight;

    // The texture is wider than high, so no coordinate of the width can be taken for one of the height.
    private static readonly Rectangle2 s_area = new(64.0f, 0.0f, 192.0f, 96.0f);

    private static readonly FaceTexturingOptions s_options = new(UvFixer: true, WarnAboutAttributes: false);

    [TestMethod]
    public void TheTextureIsStretchedOverTheWholeWall()
        => StaUiThread.Run(() =>
        {
            var text = new StringBuilder();

            for (int pieces = 1; pieces <= 4; pieces++)
            {
                for (int variant = 0; variant < 8; variant++)
                    Append(text, $"{pieces} pieces, {Name(variant)}", Direction.PositiveZ, variant, (hall, x, z, _) => Pieces(hall, x, z, pieces));
            }

            foreach (Direction direction in new[] { Direction.NegativeZ, Direction.PositiveX, Direction.NegativeX, Direction.Diagonal })
            {
                foreach (int variant in new[] { 0, 1 })
                    Append(text, $"{direction}, {Name(variant)}", direction, variant, (hall, x, z, _) => Pieces(hall, x, z, 3));
            }

            static void Unequal(RoomBuilder hall, int x, int z, int index)
                => Pieces(hall, x, z, 3 - index, slope: index);

            Append(text, "Unequal and slanted", Direction.PositiveZ, 0, Unequal);
            Append(text, "Unequal and slanted, own heights", Direction.PositiveZ, 0, Unequal, unifyHeight: false);
            Append(text, "Unequal and slanted, whole width", Direction.PositiveZ, 5, Unequal, subdivideWalls: true);

            // The floor and the ceiling parts of steps inside the room: the walls of the block share their heights, or each has its own.
            foreach (SectorFace picked in new[] { SectorFace.Wall_PositiveZ_QA, SectorFace.Wall_PositiveZ_WS })
            {
                Append(text, $"Steps, {picked}", Direction.PositiveZ, 0, Steps, picked: picked);
                Append(text, $"Steps, {picked}, own heights", Direction.PositiveZ, 0, Steps, unifyHeight: false, picked: picked);
            }

            Append(text, "Diagonal steps", Direction.Diagonal, 0, DiagonalSteps, picked: SectorFace.Wall_Diagonal_QA);

            Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Texturing", "Goldens"), "StretchedWalls", text.ToString());
        });

    // Paints a block of two by two sectors on a wall and writes the texture of each piece.
    private static void Append(StringBuilder text, string name, Direction direction, int variant, Action<RoomBuilder, int, int, int> shape, bool subdivideWalls = false, bool unifyHeight = true, SectorFace? picked = null)
    {
        using var rig = SurfaceRig.Create();
        VectorInt2[] sectors = picked is null ? [SectorOf(direction, 4), SectorOf(direction, 5)] : [new VectorInt2(4, 4), new VectorInt2(5, direction == Direction.Diagonal ? 5 : 4)];
        Room room = Build(rig.Editor, picked is null ? direction : null, hall =>
        {
            for (int i = 0; i < sectors.Length; i++)
                shape(hall, sectors[i].X, sectors[i].Y, i);
        });

        var block = new SectorSelection { Start = sectors[0], End = sectors[0] + VectorInt2.One };

        new FaceTexturing(rig.Editor).TexturizeGroup(room, block, SectorSelection.None, Texture(variant), picked ?? SectorFaceExtensions.GetMiddleFace(direction), subdivideWalls, unifyHeight, options: s_options);
        text.AppendLine(name);

        foreach (VectorInt2 sector in sectors)
        {
            foreach (SectorFace face in PiecesOf(room, sector, direction))
            {
                TextureArea texture = room.Sectors[sector.X, sector.Y].GetFaceTexture(face);

                if (texture.Texture is null)
                    continue;

                string corners = string.Join(" ", new[] { texture.TexCoord0, texture.TexCoord1, texture.TexCoord2, texture.TexCoord3 }.Select(static corner => string.Create(CultureInfo.InvariantCulture, $"{corner.X:R},{corner.Y:R}")));

                text.AppendLine(CultureInfo.InvariantCulture, $"  {sector.X},{sector.Y} {face}: {corners}");
            }
        }
    }

    private static Room Build(Editor editor, Direction? direction, Action<RoomBuilder> shape)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", Size, Size, ceiling: 16 * Click);

        if (direction == Direction.Diagonal)
        {
            for (int i = 4; i < 8; i++)
                hall.DiagonalWall(i, i, DiagonalSplit.XnZp);
        }

        shape(hall);
        editor.Level = builder.Build();
        editor.SelectedRoom = hall.Room;

        return hall.Room;
    }

    // Gives a wall some of its pieces, from the middle down: the floor part, its extra split and the ceiling part. Their heights are 4, 3, 5 and 4 clicks; a slope raises one end of the floor part.
    private static void Pieces(RoomBuilder hall, int x, int z, int count, int slope = 0)
    {
        Sector sector = hall.Room.Sectors[x, z];
        DiagonalSplit floorSplit = sector.Floor.DiagonalSplit, ceilingSplit = sector.Ceiling.DiagonalSplit;
        int floor = 8 * Click, raised = floor + slope * Click;

        if (count >= 2)
            hall.FloorCorners(x, z, floor, raised, raised, floor, floorSplit);

        if (count >= 3)
            hall.FloorSplit(x, z, new SectorSplit { XnZp = 5 * Click, XpZp = 5 * Click, XpZn = 5 * Click, XnZn = 5 * Click });

        if (count >= 4)
            hall.CeilingCorners(x, z, 12 * Click, 12 * Click, 12 * Click, 12 * Click, ceilingSplit);
    }

    // Steps of the floor and the ceiling inside the room, with an extra split each; the second one is lower and has a higher ceiling.
    private static void Steps(RoomBuilder hall, int x, int z, int index)
    {
        int floor = (8 - 2 * index) * Click, ceiling = (10 + index) * Click;

        hall.FloorCorners(x, z, floor, floor, floor, floor);
        hall.FloorSplit(x, z, new SectorSplit { XnZp = 3 * Click, XpZp = 3 * Click, XpZn = 3 * Click, XnZn = 3 * Click });
        hall.CeilingCorners(x, z, ceiling, ceiling, ceiling, ceiling);
        hall.CeilingSplit(x, z, new SectorSplit { XnZp = 14 * Click, XpZp = 14 * Click, XpZn = 14 * Click, XnZn = 14 * Click });
    }

    // Diagonal steps with one raised half, with an extra split.
    private static void DiagonalSteps(RoomBuilder hall, int x, int z, int index)
    {
        int floor = (8 - 2 * index) * Click;

        hall.FloorCorners(x, z, floor, floor, 0, floor, DiagonalSplit.XnZp);
        hall.FloorSplit(x, z, new SectorSplit { XnZp = 3 * Click, XpZp = 3 * Click, XpZn = 3 * Click, XnZn = 3 * Click });
    }

    // The pieces of a wall from top to bottom.
    private static SectorFace[] PiecesOf(Room room, VectorInt2 sector, Direction direction)
        => [.. new[] { SectorFaceType.Floor, SectorFaceType.Ceiling }
            .SelectMany(section => FaceTexturing.GetFaces(room, sector, direction, section)!)
            .DistinctBy(static piece => piece.Key)
            .OrderByDescending(static piece => piece.Value[0] + piece.Value[1])
            .Select(static piece => piece.Key)];

    // A sector of the wall that shows a side.
    private static VectorInt2 SectorOf(Direction direction, int index) => direction switch
    {
        Direction.PositiveZ => new VectorInt2(index, 0),
        Direction.NegativeZ => new VectorInt2(index, Size - 1),
        Direction.PositiveX => new VectorInt2(0, index),
        Direction.NegativeX => new VectorInt2(Size - 1, index),
        _ => new VectorInt2(index, index)
    };

    // The texture in one of its four turns, and the same mirrored from the fourth variant on.
    private static TextureArea Texture(int variant)
    {
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord0 = s_area.BottomLeft, TexCoord1 = s_area.TopLeft, TexCoord2 = s_area.TopRight, TexCoord3 = s_area.BottomRight };

        for (int turn = 0; turn < variant % 4; turn++)
            texture = SelectedTextureEdits.Rotate(texture);

        return variant < 4 ? texture : SelectedTextureEdits.Mirror(texture);
    }

    private static string Name(int variant)
        => $"turned {variant % 4} times{(variant < 4 ? string.Empty : " and mirrored")}";
}
