using System;

namespace TombEditor.Modes;

/// <summary>
/// The tools in the order of the tool palette of each mode, which the keys <c>SwitchTool1</c> to <c>SwitchTool14</c> select by their place.
/// </summary>
/// <remarks>
/// <para>
/// The geometry mode has seventeen places: selection, brush, shovel, pencil, flatten, smooth, drag, then the tools after the drag tool in the order of <see cref="EditorToolType"/>: the shapes
/// ramp, quarter pipe, half pipe, bowl, pyramid and terrain, the portal digger (the fourteenth place, the last that a key selects), the line, the eraser and the object selection. The modes that
/// texture faces have seven: selection, brush, pencil, fill, grid paint, group, and at the seventh place the texture fixer, which is no tool: that key turns the fixer of the selected tool on or
/// off. The 2D map has no tool palette, so no place selects anything there.
/// </para>
/// <para>
/// The tool that a place selects keeps the grid size and the texture fixer of the selected tool.
/// </para>
/// </remarks>
public static class ToolOrder
{
    private const int GeometryPlaces = 17;
    private const int FaceModePlaces = 7;

    // The places from the eighth on of the geometry mode select the tools after Drag in the order of EditorToolType, which must not change.
    private const int FirstPlaceAfterDrag = 7;
    private const int AfterDragOffset = (int)EditorToolType.Ramp - FirstPlaceAfterDrag;

    /// <summary>
    /// Gets the tool that a place of the tool palette of a mode selects.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="current">The selected tool, whose grid size and texture fixer the new tool keeps.</param>
    /// <param name="position">The place in the palette, from 0 for the first.</param>
    /// <returns>A new tool, or <see langword="null"/> when the place selects nothing in the mode: on the 2D map, past the seventh place of a mode that textures faces, and past the seventeenth place
    /// of the geometry mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is negative.</exception>
    public static EditorTool? ToolAt(EditorMode mode, EditorTool current, int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        bool geometry = mode == EditorMode.Geometry;

        if (mode == EditorMode.Map2D || position >= GeometryPlaces || (!geometry && position >= FaceModePlaces))
            return null;

        var tool = new EditorTool { Tool = current.Tool, TextureUVFixer = current.TextureUVFixer, GridSize = current.GridSize };

        switch (position)
        {
            case 0:
                tool.Tool = EditorToolType.Selection;
                break;

            case 1:
                tool.Tool = EditorToolType.Brush;
                break;

            case 2:
                tool.Tool = geometry ? EditorToolType.Shovel : EditorToolType.Pencil;
                break;

            case 3:
                tool.Tool = geometry ? EditorToolType.Pencil : EditorToolType.Fill;
                break;

            case 4:
                tool.Tool = geometry ? EditorToolType.Flatten : EditorToolType.GridPaint;
                break;

            case 5:
                tool.Tool = geometry ? EditorToolType.Smooth : EditorToolType.Group;
                break;

            case 6 when geometry:
                tool.Tool = EditorToolType.Drag;
                break;

            case 6:
                tool.TextureUVFixer = !tool.TextureUVFixer;
                tool.ExtensionTool = current.ExtensionTool;
                break;

            default:
                tool.Tool = (EditorToolType)(position + AfterDragOffset);
                break;
        }

        return tool;
    }
}
