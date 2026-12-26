#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>How two faces meet at a shared edge.</summary>
internal enum SharedEdgeKind
{
    /// <summary>The faces continue one surface: floors next to floors, ceilings next to ceilings, or wall faces side by side or one above the other on one side of the sectors.</summary>
    Flat,

    /// <summary>Two walls meet at a corner.</summary>
    Corner
}

/// <summary>The stretch of an edge that two faces share.</summary>
/// <param name="First">The edge of the first face.</param>
/// <param name="Second">The edge of the second face.</param>
/// <param name="Start">One end of the shared stretch, in world units.</param>
/// <param name="End">The other end.</param>
/// <param name="Kind">How the faces meet.</param>
internal sealed record SharedEdge(FaceEdge First, FaceEdge Second, Vector3 Start, Vector3 End, SharedEdgeKind Kind);
