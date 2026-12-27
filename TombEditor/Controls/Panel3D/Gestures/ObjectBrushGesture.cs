#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// A stroke of the object brush. Another tool goes on with the same stroke, which stays one undo step. A stroke belongs to its level: when another one opens in the middle, the gesture goes on there with
/// a stroke of that level.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="modes">The mode and the tool.</param>
/// <param name="edits">What holds the stroke of the open level.</param>
/// <param name="direction">The direction that the pointer moves in.</param>
/// <param name="moveCursor">Shows the brush on the floor under the pointer. It gives that point in the world, or nothing beside the floor.</param>
/// <param name="redraw">Asks for a frame.</param>
/// <param name="pressed">The point of the floor that was pressed, in the world.</param>
internal sealed class ObjectBrushGesture(
    ICurrent<ISelectionService> selection,
    IModeService modes,
    ViewportEdits edits,
    BrushDirection direction,
    Func<Point, Vector3?> moveCursor,
    Action redraw,
    Vector3 pressed) : IViewportGesture
{
    private Vector3 _last = pressed;

    /// <inheritdoc/>
    public void Begin()
    {
        edits.BrushStroke.Begin(selection.Value.Room!, pressed, direction);
        _last = edits.BrushStroke.Last;
    }

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (modes.Mode != EditorMode.ObjectPlacement || modes.Tool.Tool == EditorToolType.Selection)
            return false;

        if (moveCursor(location) is { } position)
        {
            ObjectBrushStroke stroke = GetStroke();

            if (stroke.MoveTo(selection.Value.Room!, position))
                redraw();

            _last = stroke.Last;
        }

        return true;
    }

    /// <inheritdoc/>
    public void End()
        => GetStroke().End();

    /// <inheritdoc/>
    public void Cancel()
        => End();

    /// <inheritdoc/>
    public bool ChangeTool()
        => true;

    private ObjectBrushStroke GetStroke()
    {
        ObjectBrushStroke stroke = edits.BrushStroke;

        // Another level opened in the middle of the stroke.
        if (!stroke.IsRunning)
            stroke.GoOnFrom(_last, direction);

        return stroke;
    }
}
