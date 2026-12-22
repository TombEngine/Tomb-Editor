#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>What the texture consistency check found.</summary>
/// <param name="Findings">The findings, in the order of the faces.</param>
/// <param name="Faces">The faces that were checked.</param>
/// <param name="Edges">How the shared edges of the faces join, or <see langword="null"/> when the check looked for neither turned nor misaligned textures and so compared no edges.</param>
public sealed record TextureCheckReport(IReadOnlyList<TextureFinding> Findings, int Faces, TextureEdgeCounts? Edges);
