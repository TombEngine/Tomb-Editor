#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>How the shared edges of the checked faces join.</summary>
/// <param name="Count">The edges where two checked faces meet and the texture could run on (floors with floors, ceilings with ceilings, walls with walls).</param>
/// <param name="Seamless">The edges where the textures join seamlessly.</param>
/// <param name="Uncompared">The edges with too few opaque pixels to compare.</param>
/// <param name="InherentSeams">The broken edges where both faces show the same rectangle of a texture the same way, and the texture does not repeat seamlessly in that direction.</param>
/// <param name="OtherSeams">
/// The broken edges that no change of one face fixes: often a seam by design between unrelated pictures, such as a trim next to a wall, or the edge between two runs of faces
/// that show one texture out of step, which only a change of a whole run fixes.
/// </param>
public sealed record TextureEdgeCounts(int Count, int Seamless, int Uncompared, int InherentSeams, int OtherSeams);
