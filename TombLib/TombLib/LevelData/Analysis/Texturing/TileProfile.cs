#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>A tile of a texture with how it joins copies of itself.</summary>
/// <param name="Index">The index of the tile, row by row from the top left as <see cref="TombLib.LevelData.Texturing.TextureTileGrid"/> numbers them.</param>
/// <param name="Pixels">The rectangle of the tile in the texture, in pixels.</param>
/// <param name="Blank">Whether the tile shows nothing: one color, or no opaque pixel. A blank tile joins every tile of its color, so it is left out of the joins.</param>
/// <param name="RepeatsAcross">Whether copies of the tile laid side by side, as they are, join seamlessly.</param>
/// <param name="RepeatsDown">Whether copies of the tile laid one below the other, as they are, join seamlessly.</param>
/// <param name="SelfJoins">
/// The orientations in which a copy laid to the right of the tile or below it joins seamlessly, best first. The mirror images that always join (a copy mirrored from left to right on
/// the right, or flipped upside down below) are left out.
/// </param>
public sealed record TileProfile(int Index, RectangleInt2 Pixels, bool Blank, bool RepeatsAcross, bool RepeatsDown, IReadOnlyList<TileJoin> SelfJoins);
