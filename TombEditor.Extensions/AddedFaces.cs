using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using TombLib.Extensions;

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
/// A face of a sector can have several sets of added faces of an extension, each with a name of its own (<see cref="Set"/>), and a change replaces one set as a whole. An extension cannot change those of another one. An edit can change
/// each set once. When the sector does not have the face after the edit, or not all of the places of the corners, the change is left out and the face is in <see cref="LevelEditOutcome.MissingFaces"/>.
/// </para>
/// </remarks>
/// <param name="Room">The room.</param>
/// <param name="X">The place of the sector along X, from 0.</param>
/// <param name="Z">The place of the sector along Z, from 0.</param>
/// <param name="Face">
/// The face that they belong to. A floor or a ceiling with a diagonal step has two halves (<see cref="LevelFace.FloorHalf"/>, <see cref="LevelFace.CeilingHalf"/>), and its whole is refused. Every other one, also a folded one,
/// is a whole (<see cref="LevelFace.Floor"/>, <see cref="LevelFace.Ceiling"/>). A half that is only folded can be named too, as <see cref="ToolPoint.Face"/> does, and means the whole floor or ceiling, with all of its places.
/// </param>
/// <param name="Faces">The added faces, or <see langword="null"/> to remove the set that <see cref="ILevelAddedFaces"/> reads under these names.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record ChangeAddedFaces(RoomId Room, int X, int Z, LevelFace Face, AddedFaces? Faces) : LevelChange
{
    /// <summary>
    /// Gets the name of the set, up to 64 characters, so that the extension can have several sets on one face, such as the ground and the stones on it, and finds each of them again. Upper and lower case are different names.
    /// The names are in the level files of the users, so do not change them in a later version of the extension.
    /// </summary>
    public string Set { get; init; } = string.Empty;
}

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
    /// When several sets cover a face, all of them are drawn; a later version can draw only one of them.
    /// </summary>
    public bool CoversFace { get; init; }

    /// <summary>Gets whether the lights of the room fall on the faces. Otherwise each corner has only its own color.</summary>
    public bool IsLitByRoom { get; init; } = true;

    /// <summary>Gets whether the light goes round over the edges between the faces, as on a rounded surface. Otherwise each face is lit as a flat one.</summary>
    public bool IsSmooth { get; init; } = true;

    /// <summary>
    /// Gets what the extension wants to find again with the set, 64 KB at most, such as the height of a dune or the seed of its stones, or <see langword="null"/> for nothing. The editor keeps it in the level file and copies it
    /// with the sector, and does not look into it.
    /// </summary>
    public ExtensionData? Data { get; init; }

    /// <summary>
    /// Gets how the sector was turned and mirrored since the set was made, for the directions in <see cref="Data"/>, which stay as they were. The editor counts on from the value that a change gives. So a set that is read, changed with
    /// <c>with</c> and written keeps it with its data, and one that is made anew has none.
    /// </summary>
    public SetTurn Turn { get; init; }
}

/// <summary>
/// How a sector was turned and mirrored since something was made for it: first mirrored along X or not, then turned by quarters.
/// </summary>
/// <param name="QuarterTurns">The quarter turns against the clock as seen from above, from east to north. What the editor gives is from 0 to 3.</param>
/// <param name="IsMirrored">Whether it was mirrored along X, so that west and east changed places, before the quarter turns.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public readonly record struct SetTurn(int QuarterTurns, bool IsMirrored)
{
    /// <summary>Turns a direction, or an offset from the middle of the sector, as the sector was turned.</summary>
    /// <param name="direction">The direction when the thing was made.</param>
    /// <returns>The direction now.</returns>
    public Vector3 Apply(Vector3 direction)
    {
        if (IsMirrored)
            direction.X = -direction.X;

        return (QuarterTurns & 3) switch
        {
            1 => new Vector3(-direction.Z, direction.Y, direction.X),
            2 => new Vector3(-direction.X, direction.Y, -direction.Z),
            3 => new Vector3(direction.Z, direction.Y, -direction.X),
            _ => direction
        };
    }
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
