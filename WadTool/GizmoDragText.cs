#nullable enable

using TombLib.Graphics;

namespace WadTool;

/// <summary>The words behind a value in a 3D view that tell how far the drag of a gizmo has changed it.</summary>
internal static class GizmoDragText
{
    /// <summary>Tells how far an arrow has moved the target.</summary>
    /// <param name="gizmo">The gizmo of the value.</param>
    /// <returns>The words with a space before them; empty while no arrow is dragged.</returns>
    public static string Moved(BaseGizmo? gizmo)
        => gizmo?.Drag is { IsMove: true } drag ? $" (moved by {drag.Amount:0.##} along {(gizmo.GetPublicState().ArrowAxes.IsWorld ? string.Empty : "its own ")}{Axis(drag)})" : string.Empty;

    /// <summary>Tells how far a ring has turned the target.</summary>
    /// <param name="gizmo">The gizmo of the value.</param>
    /// <returns>The words with a space before them; empty while no ring is dragged.</returns>
    public static string Turned(BaseGizmo? gizmo)
        => gizmo?.Drag is { IsTurn: true } drag ? $" (turned by {drag.Amount:0.##} degrees around {Axis(drag)})" : string.Empty;

    /// <summary>Tells by which factor a handle has scaled the target.</summary>
    /// <param name="gizmo">The gizmo of the value.</param>
    /// <param name="oneAxis">Whether only the axis of the handle changes.</param>
    /// <returns>The words with a space before them; empty while no scale handle is dragged.</returns>
    public static string Scaled(BaseGizmo? gizmo, bool oneAxis = false)
        => gizmo?.Drag is { IsScale: true } drag ? $" (scaled by {drag.Amount:0.###}{(oneAxis ? " along " + Axis(drag) : string.Empty)})" : string.Empty;

    private static char Axis(GizmoDrag drag)
        => "XYZ"[drag.Axis];
}
