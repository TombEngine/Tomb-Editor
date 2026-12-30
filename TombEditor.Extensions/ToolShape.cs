using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// The shape of a tool, which the 3D view draws under the mouse as it does for the tools of the editor. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Tools)]
public abstract record ToolShape
{
    private protected ToolShape()
    { }
}

/// <summary>
/// A rectangle of sectors in the selected room. It begins at the sector under the mouse. During a stroke the patches lie beside each other, counted from the pressed one on, and the tool gets a point for
/// each patch that the mouse comes to (<see cref="ToolPoint.Area"/>).
/// </summary>
/// <remarks>
/// The patches are counted from the number that the pressed sector had when the stroke began. When the tool resizes the room on its west or south side during the stroke (<see cref="ResizeRoom"/>), the
/// sectors get other numbers, so a later patch can overlap an earlier one.
/// </remarks>
/// <param name="Width">The number of sectors along X.</param>
/// <param name="Length">The number of sectors along Z.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record SectorPatch(int Width, int Length) : ToolShape;

/// <summary>
/// A round or square brush that lies on the floor as it is drawn, with its middle under the mouse and on no grid. The tool gets a point for each move over a floor: <see cref="ToolPoint.Position"/> is the middle.
/// </summary>
/// <remarks>
/// The point names only the sector under the middle. A tool that paints all floors under the brush finds the other sectors by the radius. Some can be walls, which have no floor to paint, and some
/// can lie outside the room, where an edit is refused.
/// </remarks>
/// <param name="Radius">The radius in units, for a square brush half of its side. A sector is 1024 units wide.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record FloorBrush(float Radius) : ToolShape
{
    /// <summary>Gets whether the brush is square. Its sides go along X and Z.</summary>
    public bool IsSquare { get; init; }
}
