#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>What the texture consistency check found.</summary>
/// <param name="Findings">The findings, in the order of the faces.</param>
/// <param name="Faces">The faces that were checked.</param>
/// <param name="Edges">The edges where two checked faces meet and the texture could run on (floors with floors, ceilings with ceilings, walls with walls).</param>
/// <param name="SeamlessEdges">The edges where the textures join seamlessly.</param>
/// <param name="Uncompared">The edges with too few opaque pixels to compare.</param>
/// <param name="InherentSeams">The broken edges where both faces show the same rectangle of a texture the same way, and the texture does not repeat seamlessly in that direction.</param>
/// <param name="OtherSeams">The broken edges between pictures that do not join in any way that was tried: often a seam by design, such as a trim next to a wall.</param>
public sealed record TextureCheckReport(
    IReadOnlyList<TextureFinding> Findings,
    int Faces,
    int Edges,
    int SeamlessEdges,
    int Uncompared,
    int InherentSeams,
    int OtherSeams);
