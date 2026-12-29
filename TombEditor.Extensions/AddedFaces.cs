using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Gives a face of a sector the added faces of the extension, or takes them away. They are drawn, lit and compiled, and nothing in the game ever collides with them: Lara and the enemies walk on the face of the
/// sector, as before.
/// </summary>
/// <remarks>
/// <para>
/// The added faces belong to the sector. The editor keeps them in the level file and moves, turns and copies them with the sector, also while the extension is not there. When the sector gets another shape they follow it, and
/// while it does not have the face they rest and come back with it. They are for what looks better than a sector can: rounded ground, rubble, ledges and other decoration that the
/// player does not have to touch.
/// </para>
/// <para>
/// A face of a sector has one set of added faces of each extension, so a change replaces the set as a whole. An extension cannot change those of another one. When the sector does not have the face after the edit, or not all of the
/// places of the corners, the change is left out and the face is in <see cref="LevelEditOutcome.MissingFaces"/>.
/// </para>
/// </remarks>
/// <param name="Room">The room.</param>
/// <param name="X">The place of the sector along X, from 0.</param>
/// <param name="Z">The place of the sector along Z, from 0.</param>
/// <param name="Face">
/// The face that they belong to. A floor or a ceiling with a diagonal step has two halves (<see cref="LevelFace.FloorHalf"/>, <see cref="LevelFace.CeilingHalf"/>), and every other one, also a folded one, is a whole
/// (<see cref="LevelFace.Floor"/>, <see cref="LevelFace.Ceiling"/>). The other name is refused.
/// </param>
/// <param name="Faces">The added faces, or <see langword="null"/> to remove those that <see cref="ILevelAddedFaces"/> reads under this name.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record ChangeAddedFaces(RoomId Room, int X, int Z, LevelFace Face, AddedFaces? Faces) : LevelChange;

/// <summary>
/// Faces without collision that an extension adds to a face of a sector: triangles and quads between corners. A set can have 4096 corners and 4096 faces.
/// </summary>
/// <param name="Corners">The corners.</param>
/// <param name="Faces">The triangles and quads.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record AddedFaces(IReadOnlyList<AddedCorner> Corners, IReadOnlyList<AddedFace> Faces)
{
    /// <summary>
    /// Gets whether they are drawn instead of the face of the sector, such as ground that is divided more finely. Otherwise both are drawn, such as stones on the ground. Corners at the outer edge of the face
    /// that have no offset keep the light of the edge, so nothing shows where the neighbors begin. It needs at least one face, and while none of them has an area the face of the sector is drawn.
    /// </summary>
    public bool CoversFace { get; init; }

    /// <summary>Gets whether the lights of the room fall on the faces. Otherwise each corner has only its own color.</summary>
    public bool IsLitByRoom { get; init; } = true;

    /// <summary>Gets whether the light goes round over the edges between the faces, as on a rounded surface. Otherwise each face is lit as a flat one.</summary>
    public bool IsSmooth { get; init; } = true;
}

/// <summary>
/// A corner of added faces: a place on the face of the sector, and how far the corner is from it. So it moves with the face when the sector gets another shape.
/// </summary>
/// <param name="Along">The place from 0 to 1024: along X on a floor or a ceiling, and from left to right on a wall as the room sees it.</param>
/// <param name="Up">The place from 0 to 1024: along Z on a floor or a ceiling, and from the lower to the upper edge on a wall. On a half, the place has to be on that half.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public readonly record struct AddedCorner(int Along, int Up)
{
    /// <summary>Makes a corner at the place 0, 0 whose light is not changed.</summary>
    public AddedCorner() : this(0, 0)
    {
    }

    /// <summary>Gets how far the corner is from its place along X, in units, up to 32767 in both directions.</summary>
    public int OffsetX { get; init; }

    /// <summary>Gets how far the corner is above its place, in units, up to 32767 in both directions.</summary>
    public int OffsetY { get; init; }

    /// <summary>Gets how far the corner is from its place along Z, in units, up to 32767 in both directions.</summary>
    public int OffsetZ { get; init; }

    /// <summary>Gets red, green and blue that the light of the corner is multiplied by, where 1 is no change. In levels for TR1 and TR2 only the brightness counts.</summary>
    public Vector3 Color { get; init; } = Vector3.One;
}

/// <summary>
/// A triangle or a quad of added faces. Its corners go clockwise as seen from the side that is drawn. A quad that is bent is drawn as two triangles, cut from the first to the third corner.
/// </summary>
/// <param name="Corner1">The first corner, by its index in <see cref="AddedFaces.Corners"/>.</param>
/// <param name="Corner2">The second corner.</param>
/// <param name="Corner3">The third corner.</param>
/// <param name="Corner4">The fourth corner of a quad, or <see langword="null"/> for a triangle.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public readonly record struct AddedFace(int Corner1, int Corner2, int Corner3, int? Corner4 = null)
{
    /// <summary>
    /// Gets the texture of the face, whose corners belong to those of the face in their order, or <see langword="null"/> for the part that the face of the sector shows at this place. That part follows when the user
    /// textures the sector.
    /// </summary>
    public PickedTexture? Texture { get; init; }
}
