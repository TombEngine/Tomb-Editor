#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>A change of the texturing of one face that the consistency check suggests. The check never applies it.</summary>
/// <param name="Uvs">The texture coordinates that the face would have, in the order of its corners.</param>
/// <param name="Change">
/// For a turned texture, the change from the texture coordinates the face has: mirror it first when <see cref="TileOrientation.Mirror"/> is set (as Mirror texture of the editor does),
/// then turn it by <see cref="TileOrientation.QuarterTurns"/> (as Rotate texture does). <see langword="null"/> for a shift.
/// </param>
/// <param name="Placement">The same coordinates as a whole rectangle of the texture in an orientation, when the face is a quad that would show one; otherwise <see langword="null"/>.</param>
public sealed record TextureFaceFix(IReadOnlyList<Vector2> Uvs, TileOrientation? Change, TexturePlacement? Placement);
