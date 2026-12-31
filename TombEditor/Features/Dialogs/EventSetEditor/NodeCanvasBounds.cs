#nullable enable

using System;
using System.Numerics;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>
/// Keeps every node on the node canvas, so that it can always be seen and grabbed: a node whose stored position lies at
/// or past the right or bottom edge (saved that way by older versions, or with a larger canvas) would otherwise be drawn
/// outside the scrollable area.
/// </summary>
public static class NodeCanvasBounds
{
    /// <summary>
    /// Clamps the grid position of a node's top-left corner (Y grows upwards) so that the whole node lies on a square canvas.
    /// A node larger than the canvas keeps its top-left corner in the canvas's top-left corner.
    /// </summary>
    /// <param name="position">The stored position, in grid cells.</param>
    /// <param name="width">The node's width, in grid cells.</param>
    /// <param name="height">The node's height, in grid cells.</param>
    /// <param name="gridSize">The number of grid cells along each canvas axis.</param>
    public static Vector2 Clamp(Vector2 position, double width, double height, int gridSize)
    {
        double maxX = Math.Max(0.0, gridSize - width);
        double minY = Math.Min(gridSize, height);
        double x = float.IsFinite(position.X) ? position.X : 0.0;
        double y = float.IsFinite(position.Y) ? position.Y : gridSize;

        return new((float)Math.Clamp(x, 0.0, maxX), (float)Math.Clamp(y, minY, gridSize));
    }
}
