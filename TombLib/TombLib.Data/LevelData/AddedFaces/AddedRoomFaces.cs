#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// The faces that extensions added to the sectors of a room, as they are drawn with the shape and the light that the room has now. They never collide.
/// </summary>
/// <remarks>A group whose face of the sector is not there at the moment, or does not have all of its places, is not in the list; it stays with its sector. A rebuild of the room makes a new list.</remarks>
public sealed class AddedRoomFaces
{
    private readonly RoomFaces _plain;
    private readonly List<AddedRoomFace> _faces;
    private readonly List<AddedRoomCorner> _corners;
    private readonly HashSet<FaceId> _covered;

    private Vector3[] _colors;
    private AddedFacePicker? _picker;

    /// <param name="ambientLight">The ambient light of the room, which the faces have until the lights are baked, as the plain faces do.</param>
    internal AddedRoomFaces(RoomFaces plain, List<AddedRoomFace> faces, List<AddedRoomCorner> corners, HashSet<FaceId> covered, IReadOnlyList<PlacedFaceGroup> placed, Vector3 ambientLight)
    {
        _plain = plain;
        _faces = faces;
        _corners = corners;
        _covered = covered;
        Placed = placed;
        _colors = new Vector3[corners.Count];

        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);

        foreach (AddedRoomCorner corner in corners)
        {
            minimum = Vector3.Min(minimum, corner.Position);
            maximum = Vector3.Max(maximum, corner.Position);
        }

        Bounds = corners.Count > 0 ? new BoundingBox(minimum, maximum) : null;

        foreach (AddedRoomFace face in faces)
        {
            for (int i = face.FirstCorner; i < face.FirstCorner + face.CornerCount; i++)
                _colors[i] = face.Group.IsLitByRoom ? corners[i].OwnColor * ambientLight : corners[i].OwnColor;
        }
    }

    /// <summary>Gets the triangles and quads. A quad that is bent is two triangles.</summary>
    public IReadOnlyList<AddedRoomFace> Faces => _faces;

    /// <summary>Gets the corners of the faces, clockwise as seen from the side that is drawn.</summary>
    public IReadOnlyList<AddedRoomCorner> Corners => _corners;

    /// <summary>Gets the color of every corner. New light is a new list.</summary>
    public IReadOnlyList<Vector3> Colors => _colors;

    /// <summary>Gets <see cref="Faces"/> as a span, for code that reads many of them.</summary>
    internal ReadOnlySpan<AddedRoomFace> FaceSpan => CollectionsMarshal.AsSpan(_faces);

    /// <summary>Gets <see cref="Corners"/> as a span, for code that reads many of them.</summary>
    internal ReadOnlySpan<AddedRoomCorner> CornerSpan => CollectionsMarshal.AsSpan(_corners);

    /// <summary>Gets the faces of the sectors.</summary>
    internal RoomFaces Plain => _plain;

    /// <summary>Gets the groups that do not rest, in the order of their faces, for the next build of the room.</summary>
    internal IReadOnlyList<PlacedFaceGroup> Placed { get; }

    /// <summary>Gets the box around the faces in the room, or <see langword="null"/> when there is none. Corners can lie outside of the room.</summary>
    public BoundingBox? Bounds { get; }

    /// <summary>Tells whether a room can draw a group: the sector has the face of the group now, with all the places of its corners.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="group">The group, which the sector does not have to hold.</param>
    /// <returns><see langword="false"/> when the group rests, or would rest.</returns>
    public static bool IsShown(Room room, int x, int z, AddedFaceGroup group)
        => AddedRoomFaceBuilder.FindPlain(room, x, z, group) is not null;

    /// <summary>Tells whether added faces are drawn instead of a face of a sector.</summary>
    /// <param name="face">The face of the sector.</param>
    /// <returns><see langword="true"/> when the face is not drawn.</returns>
    public bool Covers(FaceId face)
        => _covered.Contains(face);

    /// <summary>Gets the layer that the 3D view draws a face in.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The layer.</returns>
    public DrawnLayer LayerOf(in AddedRoomFace face)
        => DrawnLayers.Of(TextureOf(face, out Rectangle2 area), area);

    /// <summary>
    /// Finds the nearest added face that a ray hits, and of several at one place the one that is drawn over the others. A face is hit from the back too when its texture has two sides.
    /// </summary>
    /// <param name="ray">The ray in the room, with a direction of the length 1.</param>
    /// <param name="maxDistance">The distance that the face has to be nearer than.</param>
    /// <param name="withLoose">Whether the faces that cover none of a sector are hit too, such as plants.</param>
    /// <returns>The face and its distance, or <see langword="null"/> when the ray hits none.</returns>
    public (AddedRoomFace Face, float Distance)? Pick(Ray ray, float maxDistance, bool withLoose)
        => (_picker ??= new AddedFacePicker(this)).Pick(ray, maxDistance, withLoose);

    /// <summary>Gets the texture of a face: its own one, or the part that the face of the sector shows at this place now.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The texture with a coordinate for each corner; the last one of a triangle is the same as the third.</returns>
    public TextureArea TextureOf(in AddedRoomFace face)
        => TextureOf(face, out _);

    /// <inheritdoc cref="TextureOf(in AddedRoomFace)"/>
    /// <param name="face">The face.</param>
    /// <param name="area">
    /// The part of the picture that the face of the sector shows, when the texture is a part of that one. Faces that divide a face of a sector have the same one. For a face with a texture of its own it
    /// is the part around its corners.
    /// </param>
    public TextureArea TextureOf(in AddedRoomFace face, out Rectangle2 area)
    {
        area = Rectangle2.Zero;

        TextureArea own = face.Group.GetTexture(face.Number);
        TextureArea texture = own;
        PlainTexture? plain = null;

        if (own == TextureArea.None)
        {
            if (!_plain.TryGet(face.Plain, out RoomFace plainFace))
                return TextureArea.None;

            texture = _plain.TextureOf(plainFace);

            if (texture.Texture is null)
                return TextureArea.None;

            plain = PlainTexture.Of(_plain, plainFace);
        }

        area = plain?.Area ?? texture.GetRect(face.Group.Faces[face.Number].CornerCount == 3);

        // The packers keep the whole texture of a face together, so the parts of it share one place in the level and have no seams.
        if (texture.ParentArea == Rectangle2.Zero)
            texture.ParentArea = area;

        texture.TexCoord0 = GetCoordinate(face.FirstCorner);
        texture.TexCoord1 = GetCoordinate(face.FirstCorner + 1);
        texture.TexCoord2 = GetCoordinate(face.FirstCorner + 2);
        texture.TexCoord3 = face.CornerCount == 4 ? GetCoordinate(face.FirstCorner + 3) : texture.TexCoord2;

        return texture;

        Vector2 GetCoordinate(int number)
        {
            AddedRoomCorner corner = _corners[number];
            return plain?.GetCoordinate(corner.TexturePlace) ?? own.GetTexCoord(corner.Number);
        }
    }

    /// <summary>Goes through the triangles of all faces, for a view that draws them behind those of the faces of the sectors.</summary>
    /// <returns>The triangles, one or two for each face.</returns>
    public IEnumerable<AddedRoomTriangle> GetTriangles()
    {
        int firstVertex = _plain.Positions.Count;

        foreach (AddedRoomFace face in _faces)
        {
            for (int number = 2; number < face.CornerCount; number++)
            {
                yield return new AddedRoomTriangle(face, firstVertex, face.FirstCorner, face.FirstCorner + number - 1, face.FirstCorner + number);
                firstVertex += 3;
            }
        }
    }

    /// <summary>Gets the place of a corner in the picture that the editor draws on a face without a texture (<see cref="RoomFaces.EditorCoordinates"/>), so that the grid lies as on the face of the sector.</summary>
    /// <param name="corner">The number of the corner in <see cref="Corners"/>.</param>
    /// <returns>The place.</returns>
    public Vector2 EditorCoordinateOf(int corner)
        => _corners[corner].TexturePlace.Mix(_plain.EditorCoordinates);

    internal void SetColors(Vector3[] colors)
        => _colors = colors;

    // A corner that is not on the plain face whose texture is shown stays inside of the area of that texture.
    private readonly record struct PlainTexture(RoomFaces Plain, Rectangle2 Area)
    {
        public static PlainTexture Of(RoomFaces plain, in RoomFace face)
        {
            Vector2 start = plain.TextureCoordinates[face.FirstVertex];
            Vector2 end = start;

            for (int vertex = face.FirstVertex + 1; vertex < face.FirstVertex + face.VertexCount; vertex++)
            {
                start = Vector2.Min(start, plain.TextureCoordinates[vertex]);
                end = Vector2.Max(end, plain.TextureCoordinates[vertex]);
            }

            return new PlainTexture(plain, new Rectangle2(start, end));
        }

        public Vector2 GetCoordinate(PlainPoint place)
            => Vector2.Clamp(place.Mix(Plain.TextureCoordinates), Area.Start, Area.End);
    }
}

/// <summary>A triangle or a quad of the added faces of a room.</summary>
/// <param name="Sector">The sector that it belongs to.</param>
/// <param name="Group">The group that it belongs to.</param>
/// <param name="Number">Its number in the group.</param>
/// <param name="Plain">The face of the sector whose texture it shows when it has none of its own.</param>
/// <param name="FirstCorner">Its first corner in <see cref="AddedRoomFaces.Corners"/>.</param>
/// <param name="CornerCount">The number of its corners, three or four.</param>
public readonly record struct AddedRoomFace(VectorInt2 Sector, AddedFaceGroup Group, int Number, FaceId Plain, int FirstCorner, int CornerCount);

/// <summary>A triangle of the added faces of a room.</summary>
/// <param name="Face">The face that it is a part of.</param>
/// <param name="FirstVertex">The number of its first vertex when the vertices of all triangles are counted behind those of the faces of the sectors (<see cref="RoomFaces.Positions"/>).</param>
/// <param name="Corner1">Its first corner in <see cref="AddedRoomFaces.Corners"/>.</param>
/// <param name="Corner2">Its second corner.</param>
/// <param name="Corner3">Its third corner.</param>
public readonly record struct AddedRoomTriangle(AddedRoomFace Face, int FirstVertex, int Corner1, int Corner2, int Corner3)
{
    /// <summary>Gets whether it is the first triangle of the face.</summary>
    public bool IsFirstOfFace
        => Corner3 == Face.FirstCorner + 2;
}

/// <summary>A corner of an added face of a room.</summary>
/// <param name="Position">The position in the room.</param>
/// <param name="Normal">The normal, which corners of smooth groups at one position share.</param>
public readonly record struct AddedRoomCorner(Vector3 Position, Vector3 Normal)
{
    /// <summary>Gets the number of the corner in the face as the group has it.</summary>
    internal byte Number { get; init; }

    /// <summary>Gets the color of the group for the corner.</summary>
    internal Vector3 OwnColor { get; init; }

    /// <summary>Gets whether the corner is on the outer edge of the face of the sector, where it meets the neighbors.</summary>
    internal bool IsOnBorder { get; init; }

    /// <summary>Gets whether the corner is the same as one of the face of the sector, with the same light.</summary>
    internal bool IsPlain
        => IsOnBorder && OwnColor == Vector3.One && (Place.Weights.X == 1.0f || Place.Weights.Y == 1.0f || Place.Weights.Z == 1.0f);

    /// <summary>Gets the place on the face of the sector.</summary>
    internal PlainPoint Place { get; init; }

    /// <summary>Gets the place in the texture of the face of the sector.</summary>
    internal PlainPoint TexturePlace { get; init; }
}
