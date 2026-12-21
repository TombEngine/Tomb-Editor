using TombEditor.Modes;

namespace TombEditor.Tests.Modes;

/// <summary>
/// The tool that each of the keys <c>SwitchTool1</c> to <c>SwitchTool14</c> selects: the order of the tool palette of the geometry mode and of the modes that texture faces, the texture fixer
/// at the seventh place of those, and no tool on the 2D map or past the places of a mode.
/// </summary>
[TestClass]
public sealed class ToolOrderTests
{
    private static readonly EditorToolType[] s_geometry =
    [
        EditorToolType.Selection, EditorToolType.Brush, EditorToolType.Shovel, EditorToolType.Pencil, EditorToolType.Flatten, EditorToolType.Smooth, EditorToolType.Drag,
        EditorToolType.Ramp, EditorToolType.QuarterPipe, EditorToolType.HalfPipe, EditorToolType.Bowl, EditorToolType.Pyramid, EditorToolType.Terrain, EditorToolType.PortalDigger
    ];

    private static readonly EditorToolType[] s_faces =
    [
        EditorToolType.Selection, EditorToolType.Brush, EditorToolType.Pencil, EditorToolType.Fill, EditorToolType.GridPaint, EditorToolType.Group
    ];

    [TestMethod]
    public void TheFourteenKeysOfTheGeometryModeSelectItsPalette_InOrder_KeepingTheGridSizeAndTheFixer()
    {
        var current = new EditorTool { Tool = EditorToolType.Fill, TextureUVFixer = false, GridSize = PaintGridSize.Grid4x4 };

        for (int position = 0; position < s_geometry.Length; position++)
        {
            EditorTool? tool = ToolOrder.ToolAt(EditorMode.Geometry, current, position);

            Assert.IsNotNull(tool, "Place " + position);
            Assert.AreEqual(s_geometry[position], tool.Tool, "Place " + position);
            Assert.IsFalse(tool.TextureUVFixer, "Place " + position);
            Assert.AreEqual(PaintGridSize.Grid4x4, tool.GridSize, "Place " + position);
            Assert.AreNotSame(current, tool, "A new tool, so the selected one is not changed under the mode service.");
        }

        Assert.AreEqual(EditorToolType.Fill, current.Tool, "The selected tool is left as it was.");
    }

    [DataTestMethod]
    [DataRow(EditorMode.FaceEdit)]
    [DataRow(EditorMode.Lighting)]
    [DataRow(EditorMode.ObjectPlacement)]
    public void TheModesThatTextureFacesHaveSixTools_TheSeventhKeyTurnsTheFixerOfTheSelectedTool_AndTheOthersNothing(EditorMode mode)
    {
        var current = new EditorTool { Tool = EditorToolType.Brush, TextureUVFixer = true, GridSize = PaintGridSize.Grid3x3 };

        for (int position = 0; position < s_faces.Length; position++)
            Assert.AreEqual(s_faces[position], ToolOrder.ToolAt(mode, current, position)?.Tool, "Place " + position);

        EditorTool? fixer = ToolOrder.ToolAt(mode, current, 6);

        Assert.IsNotNull(fixer);
        Assert.AreEqual(EditorToolType.Brush, fixer.Tool, "The seventh key keeps the tool.");
        Assert.IsFalse(fixer.TextureUVFixer, "The seventh key turns the fixer off when it was on.");
        Assert.AreEqual(PaintGridSize.Grid3x3, fixer.GridSize);
        Assert.IsTrue(ToolOrder.ToolAt(mode, fixer, 6)?.TextureUVFixer, "And on again.");

        for (int position = 7; position < s_geometry.Length; position++)
            Assert.IsNull(ToolOrder.ToolAt(mode, current, position), "Place " + position + " is a tool of the geometry mode only.");
    }

    [TestMethod]
    public void NoKeySelectsAToolOnThe2DMap()
    {
        var current = new EditorTool();

        for (int position = 0; position < s_geometry.Length; position++)
            Assert.IsNull(ToolOrder.ToolAt(EditorMode.Map2D, current, position), "Place " + position);
    }

    [TestMethod]
    public void APlacePastTheToolsOfTheGeometryModeSelectsNothing_AndANegativePlaceIsRefused()
    {
        Assert.IsNull(ToolOrder.ToolAt(EditorMode.Geometry, new EditorTool(), 17));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => ToolOrder.ToolAt(EditorMode.Geometry, new EditorTool(), -1));
    }
}
