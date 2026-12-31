#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// The face of a sector below added faces, with the shape that the room has now. It knows where a place on the face is in the room, and which vertices of the face are around it.
/// </summary>
/// <remarks>
/// Heights are whole numbers and a sector has 1024 parts, so nothing is lost before a place is rounded to whole units. That is why two faces with a common edge have the same point at the same place of it.
/// </remarks>
internal sealed class PlainFace
{
    private readonly RoomFaces _faces;
    private readonly List<Triangle> _triangles = [];
    private readonly Vector3 _origin;
    private readonly WallLine? _wall;

    private PlainFace(RoomFaces faces, int x, int z, IReadOnlyList<RoomFace> found, bool isWall)
    {
        _faces = faces;
        _origin = new Vector3(x, 0.0f, z) * Level.SectorSizeUnit;
        Faces = found;

        if (isWall)
            _wall = new WallLine(faces, found[0]);

        foreach (RoomFace face in found)
        {
            for (int vertex = face.FirstVertex; vertex < face.FirstVertex + face.VertexCount; vertex += 3)
                _triangles.Add(new Triangle(face, vertex, ToFlat(vertex), ToFlat(vertex + 1), ToFlat(vertex + 2)));
        }
    }

    /// <summary>Gets the faces of the room that make up the face: one, or the two triangles of a floor or a ceiling.</summary>
    public IReadOnlyList<RoomFace> Faces { get; }

    /// <summary>Gets the vertices of the faces, in triangles.</summary>
    public IEnumerable<int> Vertices
    {
        get
        {
            foreach (Triangle triangle in _triangles)
            {
                for (int i = 0; i < 3; i++)
                    yield return triangle.FirstVertex + i;
            }
        }
    }

    /// <summary>Gets the positions of <see cref="Vertices"/> in the room.</summary>
    /// <returns>The positions.</returns>
    public Vector3[] GetPositions()
    {
        var positions = new Vector3[_triangles.Count * 3];

        for (int i = 0; i < positions.Length; i++)
            positions[i] = _faces.Positions[_triangles[i / 3].FirstVertex + (i % 3)];

        return positions;
    }

    /// <summary>Finds the face that added faces belong to.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="target">The face.</param>
    /// <returns>The face, or <see langword="null"/> when the sector does not have it at the moment.</returns>
    public static PlainFace? Find(Room room, int x, int z, AddedFaceTarget target)
    {
        var found = new List<RoomFace>(2);

        if (target.IsWall)
        {
            AddIfThere(target.Face);
        }
        else
        {
            Sector sector = room.Sectors[x, z];
            bool isFloor = target.Face == SectorFace.Floor;
            SectorStructs.SectorSurface surface = isFloor ? sector.Floor : sector.Ceiling;
            bool hasHalves = surface.DiagonalSplit != DiagonalSplit.None;

            // The whole of a surface is gone while it has a diagonal step, and the halves are gone without one.
            if (hasHalves != target.Half.HasValue)
                return null;

            foreach (SectorFace face in isFloor ? [SectorFace.Floor, SectorFace.Floor_Triangle2] : (ReadOnlySpan<SectorFace>)[SectorFace.Ceiling, SectorFace.Ceiling_Triangle2])
            {
                if (!hasHalves || surface.HalfOf(face) == target.Half)
                    AddIfThere(face);
            }
        }

        return found.Count == 0 ? null : new PlainFace(room.Plain, x, z, found, target.IsWall);

        void AddIfThere(SectorFace face)
        {
            if (room.Plain.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                found.Add(drawn);
        }
    }

    /// <summary>Makes the face of a sector from one that a room draws, such as one that was hit.</summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="face">The face, for a floor of two triangles one of them.</param>
    /// <returns>The face, or <see langword="null"/> when it belongs to no sector.</returns>
    public static PlainFace? Of(RoomFaces faces, in RoomFace face)
        => face.Id.TryGetSector(out SectorFaceIdentity sector) ? new PlainFace(faces, sector.Position.X, sector.Position.Y, [face], sector.Face.IsWall()) : null;

    /// <summary>Finds the place on the face of a point, the opposite of <see cref="GetPosition"/>.</summary>
    /// <param name="position">The point in the room, on the face.</param>
    /// <returns>The place along and up, from 0 to <see cref="AddedFaceCorner.PlaceSize"/>.</returns>
    public Vector2 FindPlace(Vector3 position)
    {
        double along = position.X - _origin.X;
        double up = position.Z - _origin.Z;

        if (_wall is not null)
        {
            along = Math.Clamp(_wall.ShareOf(position) * AddedFaceCorner.PlaceSize, 0.0, AddedFaceCorner.PlaceSize);
            (double lower, double upper) = GetHeights(along);

            // The tip of a wall of three corners has no height.
            up = upper > lower ? (position.Y - lower) / (upper - lower) * AddedFaceCorner.PlaceSize : 0.0;
        }

        return Vector2.Clamp(new Vector2((float)along, (float)up), Vector2.Zero, new Vector2(AddedFaceCorner.PlaceSize));
    }

    /// <summary>Tells whether the face has a place. A half of a floor does not have all of them, and neither does a floor beside a triangular portal.</summary>
    /// <param name="corner">The corner at the place.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    public bool Contains(in AddedFaceCorner corner)
    {
        if (_wall is not null)
            return true;

        foreach (Triangle triangle in _triangles)
        {
            Vector3 weights = triangle.GetWeights(new Flat(corner.Along, corner.Up));

            if (weights.X >= 0.0f && weights.Y >= 0.0f && weights.Z >= 0.0f)
                return true;
        }

        return false;
    }

    /// <summary>Gets where a place of the face is.</summary>
    /// <param name="corner">The corner at the place.</param>
    /// <returns>The position in the room in whole units, without the offset of the corner.</returns>
    public Vector3 GetPosition(in AddedFaceCorner corner)
    {
        if (_wall is not null)
        {
            (double x, double z) = _wall.GetPosition(corner.Along / (double)AddedFaceCorner.PlaceSize);

            return new Vector3(Round(x), Round(ToFlat(corner).Up), Round(z));
        }

        PlainPoint point = Locate(corner);
        double height = 0.0;

        for (int i = 0; i < 3; i++)
            height += (double)point.Weights[i] * _faces.Positions[point.FirstVertex + i].Y;

        return _origin + new Vector3(corner.Along, Round(height), corner.Up);
    }

    /// <summary>Finds the triangle around a place.</summary>
    /// <param name="corner">The corner at the place.</param>
    /// <returns>The triangle and the shares of its vertices.</returns>
    public PlainPoint Locate(in AddedFaceCorner corner)
    {
        Flat place = ToFlat(corner);
        Triangle best = _triangles[0];
        Vector3 bestWeights = best.GetWeights(place);

        for (int i = 1; i < _triangles.Count; i++)
        {
            Vector3 weights = _triangles[i].GetWeights(place);

            if (Lowest(weights) > Lowest(bestWeights))
                (best, bestWeights) = (_triangles[i], weights);
        }

        return new PlainPoint(best.Face, best.FirstVertex, bestWeights, IsOnBorder(best, bestWeights));
    }

    /// <summary>Gets a place as seen from one of the faces, on which it does not have to be.</summary>
    /// <param name="corner">The corner at the place.</param>
    /// <param name="face">One of <see cref="Faces"/>.</param>
    /// <returns>A triangle of the face and the shares of its vertices, which can be negative or more than one.</returns>
    public PlainPoint Locate(in AddedFaceCorner corner, in RoomFace face)
    {
        foreach (Triangle triangle in _triangles)
        {
            if (triangle.Face == face)
                return new PlainPoint(face, triangle.FirstVertex, triangle.GetWeights(ToFlat(corner)), IsOnBorder: false);
        }

        throw new ArgumentException($"The face {face.Id} is not one of these.", nameof(face));
    }

    private static float Lowest(Vector3 weights)
        => float.Min(weights.X, float.Min(weights.Y, weights.Z));

    private static double Interpolate(double first, double second, double share)
        => first * (1.0 - share) + second * share;

    private static float Round(double value)
        => (float)Math.Floor(value + 0.5);

    // An edge that two triangles share is inside the face.
    private bool IsOnBorder(in Triangle triangle, Vector3 weights)
    {
        for (int i = 0; i < 3; i++)
        {
            if (weights[i] > 0.0f)
                continue;

            Flat first = triangle.Corner((i + 1) % 3);
            Flat second = triangle.Corner((i + 2) % 3);
            bool isShared = false;

            foreach (Triangle other in _triangles)
                isShared |= other.FirstVertex != triangle.FirstVertex && other.Has(first) && other.Has(second);

            if (!isShared)
                return true;
        }

        return false;
    }

    // The face laid flat: along and up on a floor or a ceiling, along and the height on a wall.
    private Flat ToFlat(int vertex)
    {
        Vector3 position = _faces.Positions[vertex];

        return _wall is not null
            ? new Flat(_wall.ShareOf(position) * AddedFaceCorner.PlaceSize, position.Y)
            : new Flat(position.X - _origin.X, position.Z - _origin.Z);
    }

    private Flat ToFlat(in AddedFaceCorner corner)
    {
        if (_wall is null)
            return new Flat(corner.Along, corner.Up);

        (double lower, double upper) = GetHeights(corner.Along);

        return new Flat(corner.Along, Interpolate(lower, upper, corner.Up / (double)AddedFaceCorner.PlaceSize));
    }

    // Where the lower and the upper edge of a wall are above a point of the ground.
    private (double Lower, double Upper) GetHeights(double along)
    {
        double lower = double.PositiveInfinity;
        double upper = double.NegativeInfinity;

        foreach (Triangle triangle in _triangles)
        {
            for (int i = 0; i < 3; i++)
            {
                Flat first = triangle.Corner(i);
                Flat second = triangle.Corner((i + 1) % 3);

                // The ends of a vertical edge are also those of the other two edges.
                if (first.Along == second.Along || along < Math.Min(first.Along, second.Along) || along > Math.Max(first.Along, second.Along))
                    continue;

                double height = Interpolate(first.Up, second.Up, (along - first.Along) / (second.Along - first.Along));
                lower = Math.Min(lower, height);
                upper = Math.Max(upper, height);
            }
        }

        return (lower, upper);
    }

    private readonly record struct Flat(double Along, double Up);

    private readonly record struct Triangle(RoomFace Face, int FirstVertex, Flat First, Flat Second, Flat Third)
    {
        public Flat Corner(int number)
            => number == 0 ? First : number == 1 ? Second : Third;

        public bool Has(Flat corner)
            => First == corner || Second == corner || Third == corner;

        // The shares of the three corners at a place; one is negative outside of the triangle.
        public Vector3 GetWeights(Flat place)
        {
            double area = Cross(First, Second, Third);

            return new Vector3(Share(Cross(Second, Third, place) / area), Share(Cross(Third, First, place) / area), Share(Cross(First, Second, place) / area));

            // On an edge the share is exactly nothing, also where the edge has no whole numbers.
            static float Share(double value)
                => Math.Abs(value) < 1e-9 ? 0.0f : (float)value;
        }

        private static double Cross(Flat first, Flat second, Flat third)
            => (second.Along - first.Along) * (third.Up - first.Up) - (second.Up - first.Up) * (third.Along - first.Along);
    }

    /// <summary>The line on the ground that a wall stands on, from its left to its right end as the room sees it.</summary>
    private sealed class WallLine
    {
        private readonly Vector3 _left;
        private readonly Vector3 _right;
        private readonly Vector3 _direction;
        private readonly double _start;
        private readonly double _length;

        public WallLine(RoomFaces faces, in RoomFace face)
        {
            Vector3 first = faces.Positions[face.FirstVertex];
            Vector3 normal = Vector3.Cross(faces.Positions[face.FirstVertex + 1] - first, faces.Positions[face.FirstVertex + 2] - first);
            _direction = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, -normal));

            _left = first;
            _right = first;

            for (int number = 0; number < faces.CornerCount(face); number++)
            {
                Vector3 position = faces.Positions[faces.Corner(face, number)];

                if (Along(position) < Along(_left))
                    _left = position;

                if (Along(position) > Along(_right))
                    _right = position;
            }

            _start = Along(_left);
            _length = Along(_right) - _start;
        }

        // Exactly 0 and 1 at the two ends.
        public double ShareOf(Vector3 position)
            => (Along(position) - _start) / _length;

        public (double X, double Z) GetPosition(double share)
            => (Interpolate(_left.X, _right.X, share), Interpolate(_left.Z, _right.Z, share));

        private double Along(Vector3 position)
            => (double)position.X * _direction.X + (double)position.Z * _direction.Z;
    }
}

/// <summary>A place inside a triangle of the faces of a room.</summary>
/// <param name="Face">The face that the triangle is a part of.</param>
/// <param name="FirstVertex">The first vertex of the triangle.</param>
/// <param name="Weights">The shares of the three vertices, whose sum is one.</param>
/// <param name="IsOnBorder">Whether the place is on the outer edge of the face of the sector.</param>
internal readonly record struct PlainPoint(RoomFace Face, int FirstVertex, Vector3 Weights, bool IsOnBorder)
{
    /// <summary>Gets the vertex with the largest share.</summary>
    public int NearestVertex
        => FirstVertex + (Weights.X >= Weights.Y && Weights.X >= Weights.Z ? 0 : Weights.Y >= Weights.Z ? 1 : 2);

    /// <summary>Gets a value of the vertices at the place. A place at a vertex has exactly the value of that vertex.</summary>
    /// <param name="values">The values of all vertices of the room.</param>
    /// <returns>The value.</returns>
    public Vector3 Mix(IReadOnlyList<Vector3> values)
        => values[FirstVertex] * Weights.X + values[FirstVertex + 1] * Weights.Y + values[FirstVertex + 2] * Weights.Z;

    /// <inheritdoc cref="Mix(IReadOnlyList{Vector3})"/>
    public Vector2 Mix(IReadOnlyList<Vector2> values)
        => values[FirstVertex] * Weights.X + values[FirstVertex + 1] * Weights.Y + values[FirstVertex + 2] * Weights.Z;
}
