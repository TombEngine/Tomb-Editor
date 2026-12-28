#nullable enable

using System;
using System.Drawing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>Drags the selected object out of the view, to where other windows take it. The drag starts when the pointer moves over anything but a sector.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="pointedSector">Finds the sector under the pointer.</param>
/// <param name="dragOut">Drags an object until the user drops it.</param>
internal sealed class ObjectDragGesture(ICurrent<ISelectionService> selection, Func<Point, PointedSector?> pointedSector, Action<ObjectInstance> dragOut) : IViewportGesture
{
    /// <inheritdoc/>
    public void Begin() { }

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (pointedSector(location) is not null || selection.Value.Object is not { } selected)
            return false;

        dragOut(selected);
        return true;
    }

    /// <inheritdoc/>
    public void End() { }

    /// <inheritdoc/>
    public void Cancel() { }

    /// <inheritdoc/>
    public bool ChangeTool()
        => true;
}
