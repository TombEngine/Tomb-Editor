#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// What a room draws at a place of one of its faces, also of an added one.
/// </summary>
/// <param name="Place">The place on the face of the sector, from 0 to 1024 along and up, as the corners of added faces count it (<see cref="AddedFaceCorner"/>).</param>
/// <param name="Normal">The direction of the triangle there, away from the side that is drawn, with the length 1.</param>
/// <param name="Texture">The texture of the face, or <see cref="TextureArea.None"/>.</param>
/// <param name="TextureCoordinate">The place in the picture of the texture, in pixels.</param>
public readonly record struct FaceSpot(Vector2 Place, Vector3 Normal, TextureArea Texture, Vector2 TextureCoordinate)
{
    /// <summary>Describes a place of a face of a sector.</summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="position">The place in the room, on the face.</param>
    /// <returns>What is there.</returns>
    public static FaceSpot Of(RoomFaces faces, in RoomFace face, Vector3 position)
    {
        int nearest = face.FirstVertex;
        Vector3 weights = GetWeights(faces, nearest, position);

        for (int vertex = nearest + 3; vertex < face.FirstVertex + face.VertexCount; vertex += 3)
        {
            Vector3 others = GetWeights(faces, vertex, position);

            if (Lowest(others) > Lowest(weights))
                (nearest, weights) = (vertex, others);
        }

        return new FaceSpot(
            PlainFace.Of(faces, face)?.FindPlace(position) ?? Vector2.Zero,
            GetNormal(faces.Positions[nearest], faces.Positions[nearest + 1], faces.Positions[nearest + 2]),
            faces.TextureOf(face),
            Mix(weights, faces.TextureCoordinates[nearest], faces.TextureCoordinates[nearest + 1], faces.TextureCoordinates[nearest + 2]));

        static Vector3 GetWeights(RoomFaces faces, int vertex, Vector3 position)
            => FaceSpot.GetWeights(faces.Positions[vertex], faces.Positions[vertex + 1], faces.Positions[vertex + 2], position);
    }

    /// <summary>Describes a place of an added face.</summary>
    /// <param name="faces">The added faces of the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="position">The place in the room, on the face.</param>
    /// <returns>What is there. <see cref="Place"/> is where the added face has this point on the face of the sector, without the offsets of its corners.</returns>
    public static FaceSpot Of(AddedRoomFaces faces, in AddedRoomFace face, Vector3 position)
    {
        ReadOnlySpan<AddedRoomCorner> corners = faces.CornerSpan.Slice(face.FirstCorner, face.CornerCount);
        int third = 2;
        Vector3 weights = GetWeights(corners[0].Position, corners[1].Position, corners[2].Position, position);

        if (corners.Length == 4)
        {
            Vector3 others = GetWeights(corners[0].Position, corners[2].Position, corners[3].Position, position);

            if (Lowest(others) > Lowest(weights))
                (third, weights) = (3, others);
        }

        RoomFaces plain = faces.Plain;
        TextureArea texture = faces.TextureOf(face);

        // The same point of the added face before its corners were moved away from the face of the sector.
        Vector3 origin = (GetOrigin(corners[0]) * weights.X) + (GetOrigin(corners[third - 1]) * weights.Y) + (GetOrigin(corners[third]) * weights.Z);

        return new FaceSpot(
            plain.TryGet(face.Plain, out RoomFace below) && PlainFace.Of(plain, below) is { } sector ? sector.FindPlace(origin) : Vector2.Zero,
            GetNormal(corners[0].Position, corners[third - 1].Position, corners[third].Position),
            texture,
            Mix(weights, texture.GetTexCoord(0), texture.GetTexCoord(third - 1), texture.GetTexCoord(third)));

        Vector3 GetOrigin(in AddedRoomCorner corner)
            => corner.Place.Mix(plain.Positions);
    }

    private static Vector3 GetNormal(Vector3 first, Vector3 second, Vector3 third)
        => Vector3.Normalize(Vector3.Cross(second - first, third - first));

    private static float Lowest(Vector3 weights)
        => float.Min(weights.X, float.Min(weights.Y, weights.Z));

    private static Vector2 Mix(Vector3 weights, Vector2 first, Vector2 second, Vector2 third)
        => (first * weights.X) + (second * weights.Y) + (third * weights.Z);

    // The shares of the three corners at a place in their plane; one is negative outside of the triangle.
    private static Vector3 GetWeights(Vector3 first, Vector3 second, Vector3 third, Vector3 position)
    {
        Vector3 area = Vector3.Cross(second - first, third - first);
        float square = area.LengthSquared();

        // A triangle without an area is never the one that is there.
        if (square == 0.0f)
            return new Vector3(float.NegativeInfinity);

        float ofSecond = Vector3.Dot(Vector3.Cross(position - first, third - first), area) / square;
        float ofThird = Vector3.Dot(Vector3.Cross(second - first, position - first), area) / square;

        return new Vector3(1.0f - ofSecond - ofThird, ofSecond, ofThird);
    }
}
