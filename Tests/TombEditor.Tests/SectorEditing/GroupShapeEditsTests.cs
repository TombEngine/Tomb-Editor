using System.Globalization;
using System.IO;
using System.Text;
using TestSupport;
using TombEditor.SectorEditing;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The shapes that the ramp, pipe, bowl, pyramid and terrain tools give the floor of a region: every tool with every arrow, in whole and quarter steps, smooth and stepped, on a rectangle and
/// on a region with a gap.
/// </summary>
/// <remarks>The golden is <c>SectorEditing/Goldens/GroupShapes.txt</c>: for each case the floor heights of the corners of the grid around the region, the row with the largest Z first.</remarks>
[TestClass]
public sealed class GroupShapeEditsTests
{
    // One step of the tools, and a drag of eight of them.
    private const int Step = Level.FullClickHeight;
    private const int Drag = 8;

    private static readonly RectangleInt2 s_area = new(3, 3, 6, 5);

    // The same bounds without the sector in the middle of the lower row.
    private static readonly SectorRegion s_regionWithAGap = new SectorRegion(s_area).Without(new VectorInt2(4, 3));

    private static readonly EditorToolType[] s_tools =
        [EditorToolType.Ramp, EditorToolType.QuarterPipe, EditorToolType.HalfPipe, EditorToolType.Bowl, EditorToolType.Pyramid];

    [TestMethod]
    public void EveryToolGivesTheRegionItsShape()
    {
        var text = new StringBuilder();

        foreach (EditorToolType tool in s_tools)
        {
            foreach (ArrowType arrow in Enum.GetValues<ArrowType>())
                Write(text, $"{tool} {arrow}", room => ApplyShape(room, s_area, arrow, tool, precise: false, stepped: false));

            Write(text, $"{tool} EdgeN precise", room => ApplyShape(room, s_area, ArrowType.EdgeN, tool, precise: true, stepped: false));
            Write(text, $"{tool} EdgeE stepped", room => ApplyShape(room, s_area, ArrowType.EdgeE, tool, precise: false, stepped: true));
            Write(text, $"{tool} CornerSW region with a gap", room => ApplyShape(room, s_regionWithAGap, ArrowType.CornerSW, tool, precise: false, stepped: false));
            Write(text, $"{tool} CornerSW region with a gap stepped", room => ApplyShape(room, s_regionWithAGap, ArrowType.CornerSW, tool, precise: false, stepped: true));
        }

        foreach (ArrowType arrow in Enum.GetValues<ArrowType>())
            Write(text, $"Terrain {arrow}", room => ApplyHeightMap(room, s_area, arrow, precise: false, raw: false));

        Write(text, "Terrain EntireFace raw", room => ApplyHeightMap(room, s_area, ArrowType.EntireFace, precise: false, raw: true));
        Write(text, "Terrain EntireFace raw precise", room => ApplyHeightMap(room, s_area, ArrowType.EntireFace, precise: true, raw: true));
        Write(text, "Terrain EntireFace raw region with a gap", room => ApplyHeightMap(room, s_regionWithAGap, ArrowType.EntireFace, precise: false, raw: true));

        Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Core.Tests", "SectorEditing", "Goldens"), "GroupShapes", text.ToString());
    }

    [TestMethod]
    public void ASteppedShapeKeepsTheFloorUnderTheCeiling()
    {
        using Editor editor = CreateEditor();
        Room room = editor.Level.Rooms[0];

        foreach (SectorCell cell in new SectorRegion(s_area).Cells)
            room.Sectors[cell.Position.X, cell.Position.Y].Ceiling.SetHeight(2 * Step);

        EditorActions.ShapeGroup(room, s_area, ArrowType.EdgeN, EditorToolType.Ramp, SectorVerticalPart.QA, Drag, false, true);

        foreach (SectorCell cell in new SectorRegion(s_area).Cells)
        {
            Sector sector = room.Sectors[cell.Position.X, cell.Position.Y];

            Assert.IsTrue(sector.Floor.Max <= sector.Ceiling.Min, $"{cell.Position}: the floor at {sector.Floor.Max} is above the ceiling at {sector.Ceiling.Min}.");
        }
    }

    [TestMethod]
    public void TheTerrainToolReadsAWiderHeightMapInWholeStrides()
    {
        using Editor editor = CreateEditor();
        Room room = editor.Level.Rooms[0];
        var heights = new float[12, 10];

        // The region is 4 by 3 sectors, with 5 by 4 corners, so the stride of the corners is 12 / 5 and 10 / 4.
        heights[2, 2] = 1.0f;
        heights[1, 1] = 9.0f;

        EditorActions.ApplyHeightmap(room, s_area, ArrowType.EntireFace, SectorVerticalPart.QA, heights, 1.0f, false, true);

        Assert.AreEqual(Step, room.Sectors[4, 4].Floor.XnZn);
        Assert.AreEqual(Step, room.Sectors[3, 3].Floor.XpZp);
        Assert.AreEqual(0, room.Sectors[3, 3].Floor.XnZn);
        Assert.AreEqual(0, room.Sectors[5, 5].Floor.XnZn);
    }

    private static void ApplyShape(Room room, SectorRegion region, ArrowType arrow, EditorToolType tool, bool precise, bool stepped)
        => EditorActions.ShapeGroup(room, region, arrow, tool, SectorVerticalPart.QA, Drag, precise, stepped);

    private static void ApplyHeightMap(Room room, SectorRegion region, ArrowType arrow, bool precise, bool raw)
    {
        var heights = new float[s_area.Width + 2, s_area.Height + 2];

        for (int x = 0; x < heights.GetLength(0); x++)
        {
            for (int z = 0; z < heights.GetLength(1); z++)
                heights[x, z] = (1 + x + (2 * z)) * 0.1f;
        }

        EditorActions.ApplyHeightmap(room, region, arrow, SectorVerticalPart.QA, heights, Drag, precise, raw);
    }

    private static void Write(StringBuilder text, string title, Action<Room> apply)
    {
        using Editor editor = CreateEditor();
        Room room = editor.Level.Rooms[0];

        apply(room);
        text.Append("== ").AppendLine(title);

        for (int z = s_area.Y1 + 1; z >= s_area.Y0 - 1; z--)
        {
            for (int x = s_area.X0 - 1; x <= s_area.X1 + 1; x++)
                text.Append(Describe(room.Sectors[x, z].Floor));

            text.AppendLine();
        }
    }

    // The four corners of a sector: the pair of its low X side and the pair of its high X side, each from low Z to high Z.
    private static string Describe(SectorSurface floor)
        => string.Create(CultureInfo.InvariantCulture, $"  {floor.XnZn,5}{floor.XnZp,5} /{floor.XpZn,5}{floor.XpZp,5}");

    private static Editor CreateEditor()
    {
        Editor editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);

        Assert.AreEqual(Step, editor.IncrementReference);
        return editor;
    }
}
