#nullable enable

using System.Numerics;

namespace TombLib.Wad.Openings;

/// <summary>
/// A part of a door or a trapdoor that moves when it opens. It either turns about a hinge or moves straight in one direction. All values are in the space of the object, in the pose that the
/// model has while it is closed.
/// </summary>
/// <param name="Closed">The box round the leaf.</param>
/// <param name="Hinge">The hinge, or <see langword="null"/> for a leaf that does not turn.</param>
/// <param name="Direction">The direction that the leaf moves in, with a length of 1, or <see langword="null"/> for a leaf that turns.</param>
public sealed record OpeningLeaf(BoundingBox Closed, HingeEdge? Hinge, Vector3? Direction);

/// <summary>The edge of a leaf that lies along its hinge.</summary>
/// <param name="Start">One end of the edge, in the middle of the thickness of the leaf.</param>
/// <param name="End">The other end.</param>
/// <param name="Inward">The direction from the edge into the leaf, with a length of 1.</param>
/// <param name="HalfThickness">Half of the thickness of the leaf at the edge.</param>
public readonly record struct HingeEdge(Vector3 Start, Vector3 End, Vector3 Inward, float HalfThickness)
{
    /// <summary>Gets the direction that a broad side of the leaf looks to, with a length of 1. The other side looks the opposite way.</summary>
    public Vector3 Outward => Vector3.Normalize(Vector3.Cross(End - Start, Inward));
}
