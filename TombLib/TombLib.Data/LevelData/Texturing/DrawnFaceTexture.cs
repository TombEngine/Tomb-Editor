#nullable enable

using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>A textured face of a sector, as its room draws it.</summary>
/// <param name="Face">The face.</param>
/// <param name="Shape">Whether the room draws the face as a quad or as a triangle.</param>
/// <param name="HalfCorner">
/// For a triangle of a floor or a ceiling, the corner of the sector at its right angle, away from the diagonal; <see langword="null"/> for a whole floor or ceiling and for a wall.
/// </param>
/// <param name="WallTriangle">For a wall that is a triangle, its outline; <see langword="null"/> for every other face.</param>
/// <param name="Texture">The texture, as the sector keeps it. In the level of a paste it is the <see cref="UnknownTexture"/> when the level does not have it.</param>
public readonly record struct DrawnFaceTexture(SectorFace Face, FaceShape Shape, SectorEdge? HalfCorner, WallTriangle? WallTriangle, TextureArea Texture);
