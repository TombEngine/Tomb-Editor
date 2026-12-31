using System.Collections.Generic;
using System.Numerics;
using TombEditor.Pathfinding;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>The triangles of marks in the space of the level. The corners are three for each triangle, the ones of the edges apart from the ones of the insides.</summary>
internal sealed class MarkTriangles
{
    /// <summary>How far a mark is above what it lies on, in world units.</summary>
    public const float Lift = 4.0f;

    /// <summary>Gets the corners of the edges.</summary>
    public List<Vector3> Edges { get; } = [];

    /// <summary>Gets the corners of the insides, which are drawn over the edges.</summary>
    public List<Vector3> Insides { get; } = [];

    /// <summary>Adds a mark in a plane.</summary>
    /// <param name="shape">The mark.</param>
    /// <param name="start">Where the mark starts.</param>
    /// <param name="along">The direction along the mark, with a length of 1.</param>
    /// <param name="across">The direction across the mark, with a length of 1.</param>
    public void AddFlat(MarkShape shape, Vector3 start, Vector3 along, Vector3 across)
    {
        AddFlat(Edges, shape.Edge, start, along, across);
        AddFlat(Insides, shape.Inside, start, along, across);
    }

    /// <summary>Adds a mark that lies on the floor like a cloth: it is cut where the triangles of the floor meet, and each piece has the slope of its triangle.</summary>
    /// <param name="shape">The mark as it is seen from above.</param>
    /// <param name="start">Where the mark starts, in X and Z of the level.</param>
    /// <param name="along">The direction along the mark in X and Z, with a length of 1.</param>
    /// <param name="floor">The triangles of the floor below the mark.</param>
    public void AddOnFloor(MarkShape shape, Vector2 start, Vector2 along, IEnumerable<FloorPiece> floor)
    {
        foreach (FloorPiece piece in floor)
        {
            AddOnFloor(Edges, shape.Edge, start, along, piece);
            AddOnFloor(Insides, shape.Inside, start, along, piece);
        }
    }

    private static void AddFlat(List<Vector3> triangles, IReadOnlyList<IReadOnlyList<Vector2>> parts, Vector3 start, Vector3 along, Vector3 across)
    {
        foreach (IReadOnlyList<Vector2> corners in parts)
        {
            for (int i = 2; i < corners.Count; i++)
            {
                triangles.Add(Place(corners[0]));
                triangles.Add(Place(corners[i - 1]));
                triangles.Add(Place(corners[i]));
            }
        }

        Vector3 Place(Vector2 corner)
            => start + (along * corner.X) + (across * corner.Y);
    }

    private static void AddOnFloor(List<Vector3> triangles, IReadOnlyList<IReadOnlyList<Vector2>> parts, Vector2 start, Vector2 along, FloorPiece piece)
    {
        var across = new Vector2(-along.Y, along.X);
        var origin = start - new Vector2(piece.Offset.X, piece.Offset.Z);

        foreach (IReadOnlyList<Vector2> corners in parts)
        {
            FloorPolygon rest = piece.Triangle;

            // The corners go round with the inside on the left, so the outside is on the right of each side.
            for (int i = 0; i < corners.Count && !rest.IsEmpty; i++)
            {
                Vector2 corner = Place(corners[i]);
                Vector2 side = Place(corners[(i + 1) % corners.Count]) - corner;
                var outward = Vector2.Normalize(new Vector2(side.Y, -side.X));

                rest = rest.Cut(outward.X, outward.Y, Vector2.Dot(outward, corner)).Below;
            }

            rest.AddTo(triangles, piece.Offset + (Vector3.UnitY * Lift));
        }

        Vector2 Place(Vector2 corner)
            => origin + (along * corner.X) + (across * corner.Y);
    }
}
