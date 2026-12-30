using System.Collections.Generic;
using System.Numerics;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The faces of a room as the 3D view draws them. A copy, which does not follow later changes.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Revision">The revision that was read, to compare with <see cref="IOpenLevel.Revision"/>.</param>
/// <param name="Faces">
/// The faces. Where a room is open to another one through a portal, there is none. The faces that extensions added to sectors are among them (<see cref="DrawnFace.Added"/>), and a face of a sector that they cover is not.
/// </param>
public sealed record DrawnRoom(RoomId Room, long Revision, IReadOnlyList<DrawnFace> Faces);

/// <summary>
/// A face of a room as it is drawn: a triangle, or a quad of two triangles.
/// </summary>
/// <param name="X">The sector that it belongs to, along X.</param>
/// <param name="Z">The sector that it belongs to, along Z.</param>
/// <param name="Face">Which face of the sector it is. A floor or a ceiling of two triangles is two faces, unless both triangles lie in one plane.</param>
/// <param name="Corners">The corners of the triangles, three for each. Seen from the front of the face, the three go around clockwise.</param>
public sealed record DrawnFace(int X, int Z, LevelFace Face, IReadOnlyList<DrawnCorner> Corners)
{
    /// <summary>
    /// Gets the texture, one without a file (<see cref="PickedTexture.File"/>) for an invisible face, or <see langword="null"/> for a face without a texture. The compiled level has no face in both cases.
    /// The place of each corner in the texture is in <see cref="DrawnCorner.Texture"/>.
    /// </summary>
    public PickedTexture? Texture { get; init; }

    /// <summary>Gets the portal that the face covers, such as a surface of water, or <see langword="null"/> for none.</summary>
    public ObjectId? Portal { get; init; }

    /// <summary>
    /// Gets which added face it is, or <see langword="null"/> for a face of the sector itself. An added face has the place and the name of the face of the sector that it belongs to, also where it reaches out of the sector, and nothing
    /// in the game collides with it.
    /// </summary>
    public AddedFaceHit? Added { get; init; }
}

/// <summary>
/// A corner of a triangle that is drawn.
/// </summary>
/// <param name="Position">The place in the level.</param>
/// <param name="Texture">The place in the file of the texture, in pixels from the top left.</param>
/// <param name="Light">Red, green and blue of the light there, where 1 is the usual brightness, as the 3D view shows them with the lighting on, whether it is on or not.</param>
public readonly record struct DrawnCorner(Vector3 Position, Vector2 Texture, Vector3 Light);
