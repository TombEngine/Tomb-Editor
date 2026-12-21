using TombLib.Input;

namespace TombEditor.Selection;

/// <summary>
/// Which mouse gestures of the 3D view select sectors. A click with no modifier, or with Ctrl, starts a new selection; Ctrl+Shift adds sectors to the selection or takes them out.
/// Alt and Shift alone act on the selected sectors (flip the split, rotate), so they read the modifiers exactly and leave Ctrl+Shift to the selection.
/// </summary>
public static class SectorSelectionGestures
{
    /// <summary>The modifiers of a click that adds a sector to the selection or takes it out.</summary>
    public const EditorKey MultiSelectModifiers = EditorKey.Control | EditorKey.Shift;

    /// <summary>
    /// Gets whether a click with a tool in a mode selects sectors.
    /// </summary>
    /// <param name="mode">The editor mode.</param>
    /// <param name="tool">The tool.</param>
    /// <returns><see langword="true"/> when the tool selects sectors in that mode.</returns>
    public static bool ToolSelectsSectors(EditorMode mode, EditorToolType tool)
    {
        bool selectingTool = tool == EditorToolType.Selection || tool == EditorToolType.Group || (tool >= EditorToolType.Drag && tool != EditorToolType.Eraser);
        return selectingTool && (mode != EditorMode.ObjectPlacement || tool == EditorToolType.Selection);
    }

    /// <summary>
    /// Gets whether a click starts a drag that adds sectors to the selection or takes them out (<see cref="SectorRegionDrag.BeginAddOrRemove"/>).
    /// </summary>
    /// <param name="mode">The editor mode.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="modifiers">The modifier keys that are held, and no other key.</param>
    /// <param name="insideSelection">Whether the clicked sector is selected.</param>
    /// <returns><see langword="true"/> when the click changes the selection that way.</returns>
    /// <remarks>
    /// Two tools keep Ctrl+Shift inside the selection for themselves, so there they only add sectors outside the selection: the group texturing tool of face editing (Ctrl
    /// divides the walls, Shift does not unify the texture) and the portal digger (Ctrl keeps the current room, Shift digs one height step).
    /// </remarks>
    public static bool StartsMultiSelect(EditorMode mode, EditorToolType tool, EditorKey modifiers, bool insideSelection)
    {
        if (modifiers != MultiSelectModifiers || !ToolSelectsSectors(mode, tool))
            return false;

        if (!insideSelection)
            return true;

        bool texturing = mode is EditorMode.FaceEdit or EditorMode.Lighting;
        bool groupTexturing = texturing && tool == EditorToolType.Group;
        bool digging = mode == EditorMode.Geometry && tool == EditorToolType.PortalDigger;
        return !groupTexturing && !digging;
    }
}
