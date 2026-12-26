using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands.Texturing;
using TombEditor.Features.ContextMenus;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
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
/// The Grid paint tool on walls. A texture is stretched over the whole wall of a block, whatever its pieces are; with the option of the tool, each piece takes one row of the texture instead, and a
/// piece has the same row in every sector.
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
    public void WithoutTheOption_TheTextureIsStretchedOverTheWholeWall()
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

    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveZ_Middle, 0, 1, 0, DisplayName = "The upper piece")]
    [DataRow(SectorFace.Wall_PositiveZ_QA, 1, 0, 1, DisplayName = "The middle piece")]
    [DataRow(SectorFace.Wall_PositiveZ_Floor2, 0, 1, 0, DisplayName = "The lower piece")]
    public void TwoRowsOnThreePieces_StartAtTheClickedPieceAndRepeat(SectorFace clicked, int middle, int floor, int split)
        => StaUiThread.Run(() =>
        {
            for (int variant = 0; variant < 8; variant++)
            {
                using var rig = SurfaceRig.Create();
                VectorInt2[] sectors = [SectorOf(Direction.PositiveZ, 4), SectorOf(Direction.PositiveZ, 5)];
                Room room = Build(rig.Workspace, null, hall => Array.ForEach(sectors, sector => Pieces(hall, sector.X, sector.Y, 3)));
                TextureArea texture = Texture(variant);

                Paint(rig.Workspace, room, new SectorSelection { Start = sectors[0], End = sectors[0] + VectorInt2.One }, texture, WallPieceRows.From(room, sectors[0], clicked, 2), clicked);

                for (int i = 0; i < sectors.Length; i++)
                {
                    // The higher X is on the left of this wall.
                    AssertPart(room, sectors[i], SectorFace.Wall_PositiveZ_Middle, texture, 1 - i, 2, middle, 2, Name(variant));
                    AssertPart(room, sectors[i], SectorFace.Wall_PositiveZ_QA, texture, 1 - i, 2, floor, 2, Name(variant));
                    AssertPart(room, sectors[i], SectorFace.Wall_PositiveZ_Floor2, texture, 1 - i, 2, split, 2, Name(variant));
                }
            }
        });

    [TestMethod]
    public void ThreeRowsOnTwoPieces_LeaveARowOut_AndFourRowsFillFourPieces()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2 two = SectorOf(Direction.PositiveZ, 4), four = SectorOf(Direction.PositiveZ, 6);
            Room room = Build(rig.Workspace, null, hall =>
            {
                Pieces(hall, two.X, two.Y, 2);
                Pieces(hall, four.X, four.Y, 4);
            });

            CollectionAssert.AreEqual(new[] { 0, 1 }, RowsOf(room, two, WallPieceRows.From(room, two, SectorFace.Wall_PositiveZ_Middle, 3)));
            CollectionAssert.AreEqual(new[] { 2, 0 }, RowsOf(room, two, WallPieceRows.From(room, two, SectorFace.Wall_PositiveZ_QA, 3)));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, RowsOf(room, four, WallPieceRows.From(room, four, SectorFace.Wall_PositiveZ_WS, 4)));
            CollectionAssert.AreEqual(new[] { 2, 3, 0, 1 }, RowsOf(room, four, WallPieceRows.From(room, four, SectorFace.Wall_PositiveZ_QA, 4)));
        });

    [TestMethod]
    [DataRow(0, DisplayName = "Clicked on the sector with one piece")]
    [DataRow(1, DisplayName = "Clicked on the sector with two pieces")]
    [DataRow(2, DisplayName = "Clicked on the sector with three pieces")]
    public void NeighborsWithOtherNumbersOfPieces_HaveTheSameRowsOnTheSamePieces(int clicked)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2[] sectors = [.. Enumerable.Range(4, 3).Select(static index => SectorOf(Direction.PositiveZ, index))];
            Room room = Build(rig.Workspace, null, hall =>
            {
                for (int i = 0; i < sectors.Length; i++)
                    Pieces(hall, sectors[i].X, sectors[i].Y, i + 1);
            });

            var rows = WallPieceRows.From(room, sectors[clicked], SectorFace.Wall_PositiveZ_Middle, 2);

            // The block that was clicked, and the next one that the pointer is dragged to.
            Paint(rig.Workspace, room, new SectorSelection { Start = sectors[0], End = sectors[0] + VectorInt2.One }, Texture(0), rows, SectorFace.Wall_PositiveZ_Middle);
            Paint(rig.Workspace, room, new SectorSelection { Start = sectors[2], End = sectors[2] + VectorInt2.One }, Texture(0), rows, SectorFace.Wall_PositiveZ_Middle);

            for (int i = 0; i < sectors.Length; i++)
            {
                SectorFace[] pieces = PiecesOf(room, sectors[i], Direction.PositiveZ);
                Assert.AreEqual(i + 1, pieces.Length);

                for (int row = 0; row < pieces.Length; row++)
                    AssertPart(room, sectors[i], pieces[row], Texture(0), 1 - i % 2, 2, row % 2, 2, $"Sector {i}");
            }
        });

    [TestMethod]
    public void APieceThatTheClickedSectorLacksBetweenItsOwn_MovesNoOtherPiece()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2 lacking = SectorOf(Direction.PositiveZ, 4), whole = SectorOf(Direction.PositiveZ, 5);
            Room room = Build(rig.Workspace, null, hall =>
            {
                // The split is as high as the floor part, which leaves no height for the piece between them.
                hall.FloorCorners(lacking.X, lacking.Y, 5 * Click, 5 * Click, 5 * Click, 5 * Click);
                hall.FloorSplit(lacking.X, lacking.Y, new SectorSplit { XnZp = 5 * Click, XpZp = 5 * Click, XpZn = 5 * Click, XnZn = 5 * Click });
                Pieces(hall, whole.X, whole.Y, 3);
            });

            CollectionAssert.AreEqual(new[] { SectorFace.Wall_PositiveZ_Middle, SectorFace.Wall_PositiveZ_Floor2 }, PiecesOf(room, lacking, Direction.PositiveZ));

            var fromAbove = WallPieceRows.From(room, lacking, SectorFace.Wall_PositiveZ_Middle, 2);
            CollectionAssert.AreEqual(new[] { 0, 1 }, RowsOf(room, lacking, fromAbove));
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, RowsOf(room, whole, fromAbove));

            var fromBelow = WallPieceRows.From(room, lacking, SectorFace.Wall_PositiveZ_Floor2, 2);
            CollectionAssert.AreEqual(new[] { 1, 0 }, RowsOf(room, lacking, fromBelow));
            CollectionAssert.AreEqual(new[] { 1, 0, 0 }, RowsOf(room, whole, fromBelow));
        });

    [TestMethod]
    [DataRow(Direction.PositiveZ)]
    [DataRow(Direction.NegativeZ)]
    [DataRow(Direction.PositiveX)]
    [DataRow(Direction.NegativeX)]
    public void TheRowsOfEverySide_GoFromTheTopDown(Direction direction)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2 sector = SectorOf(direction, 4);
            Room room = Build(rig.Workspace, null, hall =>
            {
                hall.FloorCorners(sector.X, sector.Y, 6 * Click, 6 * Click, 6 * Click, 6 * Click).CeilingCorners(sector.X, sector.Y, 9 * Click, 9 * Click, 9 * Click, 9 * Click);

                foreach (int height in new[] { 4 * Click, 2 * Click })
                    hall.FloorSplit(sector.X, sector.Y, new SectorSplit { XnZp = height, XpZp = height, XpZn = height, XnZn = height });

                foreach (int height in new[] { 11 * Click, 13 * Click })
                    hall.CeilingSplit(sector.X, sector.Y, new SectorSplit { XnZp = height, XpZp = height, XpZn = height, XnZn = height });
            });

            SectorFace[] pieces = PiecesOf(room, sector, direction);
            Assert.AreEqual(7, pieces.Length);

            for (int clicked = 0; clicked < pieces.Length; clicked++)
                CollectionAssert.AreEqual(Enumerable.Range(0, 7).Select(piece => (piece - clicked + 7) % 7).ToArray(), RowsOf(room, sector, WallPieceRows.From(room, sector, pieces[clicked], 7), direction));
        });

    [TestMethod]
    public void PiecesOfOtherHeights_TakeWholeRows_AndASlantedEdgeStaysInsideItsRow()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2 flat = SectorOf(Direction.PositiveZ, 4), slanted = SectorOf(Direction.PositiveZ, 5);
            Room room = Build(rig.Workspace, null, hall =>
            {
                Pieces(hall, flat.X, flat.Y, 3);
                Pieces(hall, slanted.X, slanted.Y, 2, slope: 2);
            });

            Paint(rig.Workspace, room, new SectorSelection { Start = flat, End = slanted }, Texture(0), WallPieceRows.From(room, flat, SectorFace.Wall_PositiveZ_Middle, 2), SectorFace.Wall_PositiveZ_Middle);

            AssertPart(room, flat, SectorFace.Wall_PositiveZ_QA, Texture(0), 1, 2, 1, 2, "Three clicks high");
            AssertPart(room, flat, SectorFace.Wall_PositiveZ_Floor2, Texture(0), 1, 2, 0, 2, "Five clicks high");

            // The higher X is on the left; the floor part is 10 clicks high there and 8 on the right, and the middle 6 and 8.
            TextureArea floor = room.Sectors[slanted.X, slanted.Y].GetFaceTexture(SectorFace.Wall_PositiveZ_QA);
            TextureArea middle = room.Sectors[slanted.X, slanted.Y].GetFaceTexture(SectorFace.Wall_PositiveZ_Middle);

            CollectionAssert.AreEqual(new[] { 96.0f, 48.0f, 57.6f, 96.0f }, Heights(floor), string.Join(" ", Heights(floor)));
            CollectionAssert.AreEqual(new[] { 36.0f, 0.0f, 0.0f, 48.0f }, Heights(middle), string.Join(" ", Heights(middle)));
        });

    [TestMethod]
    public void TheWholeWidthOnEachSector_KeepsTheRows_AndTheHeightsOfTheBlockChangeNothing()
        => StaUiThread.Run(() =>
        {
            foreach (bool unifyHeight in new[] { true, false })
            {
                using var rig = SurfaceRig.Create();
                VectorInt2[] sectors = [SectorOf(Direction.PositiveZ, 4), SectorOf(Direction.PositiveZ, 5)];
                Room room = Build(rig.Workspace, null, hall => Array.ForEach(sectors, sector => Pieces(hall, sector.X, sector.Y, 3)));

                rig.Workspace.Get<FaceTexturing>().TexturizeGroup(room, new SectorSelection { Start = sectors[0], End = sectors[1] }, SectorSelection.None, Texture(0), SectorFace.Wall_PositiveZ_Middle,
                    subdivideWalls: true, unifyHeight, options: s_options, rows: WallPieceRows.From(room, sectors[0], SectorFace.Wall_PositiveZ_Middle, 2));

                foreach (VectorInt2 sector in sectors)
                {
                    AssertPart(room, sector, SectorFace.Wall_PositiveZ_Middle, Texture(0), 0, 1, 0, 2);
                    AssertPart(room, sector, SectorFace.Wall_PositiveZ_QA, Texture(0), 0, 1, 1, 2);
                    AssertPart(room, sector, SectorFace.Wall_PositiveZ_Floor2, Texture(0), 0, 1, 0, 2);
                }
            }
        });

    [TestMethod]
    public void ADiagonalStep_TakesTheRowsOfItsOwnPieces()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            VectorInt2 step = new(4, 4);
            Room room = Build(rig.Workspace, null, hall => DiagonalSteps(hall, step.X, step.Y, 0));

            CollectionAssert.AreEqual(new[] { SectorFace.Wall_Diagonal_QA, SectorFace.Wall_Diagonal_Floor2 }, PiecesOf(room, step, Direction.Diagonal));

            Paint(rig.Workspace, room, new SectorSelection { Start = step, End = step + VectorInt2.One }, Texture(0), WallPieceRows.From(room, step, SectorFace.Wall_Diagonal_QA, 2), SectorFace.Wall_Diagonal_QA);

            AssertPart(room, step, SectorFace.Wall_Diagonal_QA, Texture(0), 0, 1, 0, 2);
            AssertPart(room, step, SectorFace.Wall_Diagonal_Floor2, Texture(0), 0, 1, 1, 2);
        });

    [TestMethod]
    public void TheMenuOfTheTool_TurnsTheOptionOnAndOff_AndKeepsTheToolAndItsSize()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            rig.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Group, GridSize = PaintGridSize.Grid3x3 });

            foreach (bool expected in new[] { true, false })
            {
                MenuItem option = Option(rig.Workspace);

                Assert.AreEqual(!expected, option.IsChecked);
                option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

                Assert.AreEqual(expected, rig.Workspace.Settings.Get(UiStateSettings.GridPaintCountsWallPieces));
                Assert.AreEqual(expected, Option(rig.Workspace).IsChecked);
                Assert.AreEqual(EditorToolType.Group, rig.Workspace.Modes.Tool.Tool);
                Assert.AreEqual(PaintGridSize.Grid3x3, rig.Workspace.Modes.Tool.GridSize);
            }

            static MenuItem Option(Workspace workspace)
            {
                object[] items = [.. workspace.MakePanel<GridPaintWpfContextMenu>().Create().Items.Cast<object>()];
                Assert.IsInstanceOfType(items[^2], typeof(Separator));

                return (MenuItem)items[^1];
            }
        });

    private static void Paint(Workspace workspace, Room room, SectorSelection block, TextureArea texture, WallPieceRows rows, SectorFace clicked)
        => workspace.Get<FaceTexturing>().TexturizeGroup(room, block, SectorSelection.None, texture, clicked, subdivideWalls: false, unifyHeight: true, options: s_options, rows: rows);

    // Checks that a face shows one column and one row of a texture, whichever way the texture is turned.
    private static void AssertPart(Room room, VectorInt2 sector, SectorFace face, TextureArea texture, int column, int columns, int row, int rows, string? name = null)
    {
        TextureArea actual = room.Sectors[sector.X, sector.Y].GetFaceTexture(face);
        string context = $"{name} {sector} {face}";

        AssertCorner(actual.TexCoord1, column, row);
        AssertCorner(actual.TexCoord2, column + 1, row);
        AssertCorner(actual.TexCoord3, column + 1, row + 1);
        AssertCorner(actual.TexCoord0, column, row + 1);

        void AssertCorner(Vector2 corner, int right, int down)
        {
            Vector2 expected = texture.TexCoord1 + (texture.TexCoord2 - texture.TexCoord1) * right / columns + (texture.TexCoord0 - texture.TexCoord1) * down / rows;

            Assert.IsTrue(Vector2.Distance(expected, corner) < 0.001f, $"{context}: {corner} instead of {expected}");
        }
    }

    // The rows of the pieces of a wall, from top to bottom.
    private static int[] RowsOf(Room room, VectorInt2 sector, WallPieceRows rows, Direction direction = Direction.PositiveZ)
        => [.. PiecesOf(room, sector, direction).Select(rows.RowOf)];

    private static float[] Heights(TextureArea texture)
        => [texture.TexCoord0.Y, texture.TexCoord1.Y, texture.TexCoord2.Y, texture.TexCoord3.Y];

    // Paints a block of two by two sectors on a wall and writes the texture of each piece.
    private static void Append(StringBuilder text, string name, Direction direction, int variant, Action<RoomBuilder, int, int, int> shape, bool subdivideWalls = false, bool unifyHeight = true, SectorFace? picked = null)
    {
        using var rig = SurfaceRig.Create();
        VectorInt2[] sectors = picked is null ? [SectorOf(direction, 4), SectorOf(direction, 5)] : [new VectorInt2(4, 4), new VectorInt2(5, direction == Direction.Diagonal ? 5 : 4)];
        Room room = Build(rig.Workspace, picked is null ? direction : null, hall =>
        {
            for (int i = 0; i < sectors.Length; i++)
                shape(hall, sectors[i].X, sectors[i].Y, i);
        });

        var block = new SectorSelection { Start = sectors[0], End = sectors[0] + VectorInt2.One };

        rig.Workspace.Get<FaceTexturing>().TexturizeGroup(room, block, SectorSelection.None, Texture(variant), picked ?? SectorFaceExtensions.GetMiddleFace(direction), subdivideWalls, unifyHeight, options: s_options);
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

    private static Room Build(Workspace workspace, Direction? direction, Action<RoomBuilder> shape)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", Size, Size, ceiling: 16 * Click);

        if (direction == Direction.Diagonal)
        {
            for (int i = 4; i < 8; i++)
                hall.DiagonalWall(i, i, DiagonalSplit.XnZp);
        }

        shape(hall);
        workspace.Open(builder.Build());
        workspace.Selection.SelectRooms([hall.Room]);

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
