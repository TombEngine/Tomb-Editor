#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>Something the texture consistency check found on a face.</summary>
/// <param name="Kind">What the finding is about.</param>
/// <param name="Face">The face.</param>
/// <param name="Neighbors">For a texture that breaks at an edge, the faces across the edges where it breaks; none for a stretched or scaled face.</param>
/// <param name="Measure">
/// <see cref="TextureFindingKind.Stretched"/>: the texture pixels that one sector (1024 world units) of the face shows along its densest direction.
/// <see cref="TextureFindingKind.Scale"/>: the texture pixels that one sector of the face shows, on average over its directions.
/// <see cref="TextureFindingKind.Turned"/> and <see cref="TextureFindingKind.Misaligned"/>: the mean color jump across the edge now, from 0 to 255.
/// </param>
/// <param name="Reference">
/// <see cref="TextureFindingKind.Stretched"/>: the pixels per sector along the sparsest direction. <see cref="TextureFindingKind.Scale"/>: the middle value of the pixels per sector of the
/// faces with the same texture that were checked. <see cref="TextureFindingKind.Turned"/> and <see cref="TextureFindingKind.Misaligned"/>: the typical color step next to the edge,
/// inside the two faces.
/// </param>
/// <param name="MeasureAfterFix">For a texture that breaks at an edge, the color jump across the edge with the fix; otherwise <see langword="null"/>.</param>
/// <param name="Fix">The suggested change of the face, or <see langword="null"/> for a stretched or scaled face, which is re-textured instead.</param>
/// <param name="IsBySlope">Whether a stretched floor or ceiling is stretched only by its slope: seen from above it shows its texture evenly, so no other rectangle of a repeating tile looks better.</param>
public sealed record TextureFinding(
    TextureFindingKind Kind,
    TexturedFace Face,
    IReadOnlyList<TexturedFace> Neighbors,
    double Measure,
    double Reference,
    double? MeasureAfterFix,
    TextureFaceFix? Fix,
    bool IsBySlope = false);
