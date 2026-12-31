#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>Makes the added faces of a room that are drawn (<see cref="AddedRoomFaces"/>) from the groups of its sectors and the plain faces.</summary>
internal sealed class AddedRoomFaceBuilder
{
    // A quad may be bent by less than the rounding to whole units gives.
    private const double MaxBend = 2.0;

    private readonly Room _room;
    private readonly AddedRoomFaces? _kept;
    private readonly ILookup<VectorInt2, PlacedFaceGroup> _keptGroups;
    private readonly List<AddedRoomFace> _faces;
    private readonly List<AddedRoomCorner> _corners;
    private readonly HashSet<FaceId> _covered = [];
    private readonly List<PlacedFaceGroup> _placed = [];

    private AddedRoomFaceBuilder(Room room, AddedRoomFaces? kept)
    {
        _room = room;
        _kept = kept;
        _keptGroups = (kept?.Placed ?? []).ToLookup(static placed => placed.Sector);
        _faces = new List<AddedRoomFace>(kept?.Faces.Count ?? 0);
        _corners = new List<AddedRoomCorner>(kept?.Corners.Count ?? 0);
    }

    /// <summary>Makes the added faces of a room.</summary>
    /// <param name="room">The room, with its plain faces built.</param>
    /// <param name="kept">The faces of the build before, or <see langword="null"/>. Those of the groups that have the same places again are taken over, which only saves time.</param>
    /// <returns>The faces with the ambient light only, or <see langword="null"/> when no sector has a group.</returns>
    public static AddedRoomFaces? Build(Room room, AddedRoomFaces? kept)
    {
        AddedRoomFaceBuilder? builder = null;

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (AddedFaceGroup group in room.Sectors[x, z].Looks.AddedFaces)
                {
                    builder ??= new AddedRoomFaceBuilder(room, kept);
                    builder.Add(new VectorInt2(x, z), group);
                }
            }
        }

        return builder?.Complete();
    }

    /// <summary>Finds the face of the sector that a group belongs to.</summary>
    /// <param name="room">The room, with its plain faces built.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="group">The group.</param>
    /// <returns>The face, or <see langword="null"/> when the group rests.</returns>
    public static PlainFace? FindPlain(Room room, int x, int z, AddedFaceGroup group)
        => PlainFace.Find(room, x, z, group.Target) is { } plain && HasAllPlaces(plain, group) ? plain : null;

    private void Add(VectorInt2 sector, AddedFaceGroup group)
    {
        if (PlainFace.Find(_room, sector.X, sector.Y, group.Target) is not { } plain)
            return;

        PlacedFaceGroup placed;

        if (_kept is not null && _keptGroups[sector].FirstOrDefault(candidate => candidate.IsOf(group, plain)) is { } known)
            placed = known.CopyTo(_kept, plain, _faces, _corners);
        else if (HasAllPlaces(plain, group))
            placed = Place(sector, group, plain);
        else
            return;

        _placed.Add(placed);

        // Without a face that has an area, there would be a hole.
        if (group.CoversFace && placed.FaceNormals.Length > 0)
        {
            foreach (RoomFace face in plain.Faces)
                _covered.Add(face.Id);
        }
    }

    private PlacedFaceGroup Place(VectorInt2 sector, AddedFaceGroup group, PlainFace plain)
    {
        int firstFace = _faces.Count;
        int firstCorner = _corners.Count;
        var faceNormals = new List<Vector3>(group.Faces.Length);
        var smoothNormals = new Dictionary<Vector3, Vector3>();
        var positions = new Vector3[group.Corners.Length];

        for (int i = 0; i < positions.Length; i++)
            positions[i] = plain.GetPosition(group.Corners[i]) + group.Corners[i].Offset;

        for (int number = 0; number < group.Faces.Length; number++)
        {
            AddedFacePolygon polygon = group.Faces[number];
            Vector3 first = positions[polygon[0]], second = positions[polygon[1]], third = positions[polygon[2]];

            if (polygon.CornerCount == 4 && IsFlatAndConvex(first, second, third, positions[polygon[3]]))
            {
                AddPolygon(number, [0, 1, 2, 3], Cross(first, second, third) + Cross(first, third, positions[polygon[3]]));
                continue;
            }

            AddPolygon(number, [0, 1, 2], Cross(first, second, third));

            if (polygon.CornerCount == 4)
                AddPolygon(number, [0, 2, 3], Cross(first, third, positions[polygon[3]]));
        }

        return new PlacedFaceGroup(sector, group, plain.Faces, plain.GetPositions(), firstFace.._faces.Count, firstCorner.._corners.Count, [.. faceNormals], smoothNormals);

        // The length of the normal is twice the area of the face, so large faces count for more where smooth ones meet.
        void AddPolygon(int number, byte[] polygonCorners, Vector3 normal)
        {
            if (normal == Vector3.Zero)
                return;

            AddedFacePolygon polygon = group.Faces[number];
            RoomFace textured = FindTexturedFace(plain, group, polygon, polygonCorners);
            faceNormals.Add(normal);
            _faces.Add(new AddedRoomFace(sector, group, number, textured.Id, _corners.Count, polygonCorners.Length));

            foreach (byte corner in polygonCorners)
            {
                AddedFaceCorner place = group.Corners[polygon[corner]];
                Vector3 position = positions[polygon[corner]];
                PlainPoint point = plain.Locate(place);

                _corners.Add(new AddedRoomCorner(position, Vector3.Normalize(normal))
                {
                    Number = corner,
                    OwnColor = place.Color,
                    IsOnBorder = place.IsOnFace && point.IsOnBorder,
                    Place = point,
                    TexturePlace = point.Face == textured ? point : plain.Locate(place, textured)
                });

                if (group.IsSmooth)
                    CollectionsMarshal.GetValueRefOrAddDefault(smoothNormals, position, out _) += normal;
            }
        }
    }

    private AddedRoomFaces Complete()
    {
        var normals = new Dictionary<Vector3, Vector3>();

        // A group that was kept gives the same sums as a new one, to the last bit.
        foreach (PlacedFaceGroup placed in _placed)
        {
            foreach ((Vector3 position, Vector3 normal) in placed.SmoothNormals)
                CollectionsMarshal.GetValueRefOrAddDefault(normals, position, out _) += normal;
        }

        Span<AddedRoomCorner> corners = CollectionsMarshal.AsSpan(_corners);

        foreach (PlacedFaceGroup placed in _placed)
        {
            if (!placed.Group.IsSmooth)
                continue;

            for (int number = 0; number < placed.FaceNormals.Length; number++)
            {
                AddedRoomFace face = _faces[placed.Faces.Start.Value + number];

                for (int i = face.FirstCorner; i < face.FirstCorner + face.CornerCount; i++)
                {
                    Vector3 normal = normals[corners[i].Position];

                    // Faces back to back have no common normal.
                    corners[i] = corners[i] with { Normal = Vector3.Normalize(normal.LengthSquared() > 1.0f ? normal : placed.FaceNormals[number]) };
                }
            }
        }

        return new AddedRoomFaces(_room.Plain, _faces, _corners, _covered, _placed, _room.Properties.AmbientLight);
    }

    // Half a floor beside a triangular portal, or a half whose diagonal was moved, does not have all of them.
    private static bool HasAllPlaces(PlainFace plain, AddedFaceGroup group)
    {
        foreach (AddedFacePolygon polygon in group.Faces)
        {
            for (int number = 0; number < polygon.CornerCount; number++)
            {
                if (!plain.Contains(group.Corners[polygon[number]]))
                    return false;
            }
        }

        return true;
    }

    // The two triangles of a floor can have textures of their own. A face shows the one that its middle is on.
    private static RoomFace FindTexturedFace(PlainFace plain, AddedFaceGroup group, AddedFacePolygon polygon, byte[] corners)
    {
        if (plain.Faces.Count == 1)
            return plain.Faces[0];

        int along = 0;
        int up = 0;

        foreach (byte corner in corners)
        {
            along += group.Corners[polygon[corner]].Along;
            up += group.Corners[polygon[corner]].Up;
        }

        return plain.Locate(new AddedFaceCorner((ushort)(along / corners.Length), (ushort)(up / corners.Length))).Face;
    }

    private static bool IsFlatAndConvex(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth)
    {
        Vector3 normal = Cross(first, second, third) + Cross(first, third, fourth);

        if (normal == Vector3.Zero)
            return false;

        normal = Vector3.Normalize(normal);

        if (float.Abs(Vector3.Dot(normal, second - first)) > MaxBend || float.Abs(Vector3.Dot(normal, third - first)) > MaxBend || float.Abs(Vector3.Dot(normal, fourth - first)) > MaxBend)
            return false;

        return Vector3.Dot(Cross(first, second, third), normal) > 0.0f && Vector3.Dot(Cross(second, third, fourth), normal) > 0.0f &&
            Vector3.Dot(Cross(third, fourth, first), normal) > 0.0f && Vector3.Dot(Cross(fourth, first, second), normal) > 0.0f;
    }

    private static Vector3 Cross(Vector3 first, Vector3 second, Vector3 third)
        => Vector3.Cross(second - first, third - first);
}
