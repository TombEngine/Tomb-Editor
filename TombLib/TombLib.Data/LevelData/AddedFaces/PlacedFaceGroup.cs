#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// Where the faces of one group are in the lists of <see cref="AddedRoomFaces"/>, and what they were placed on. While the sector has the same group on the same face, the next build of the room takes them over instead of
/// placing them again.
/// </summary>
/// <param name="Sector">The sector.</param>
/// <param name="Group">The group.</param>
/// <param name="Plain">The faces of the sector below it.</param>
/// <param name="PlainPositions">The positions of the vertices of <paramref name="Plain"/>, on which every place of the group depends.</param>
/// <param name="Faces">Its faces in <see cref="AddedRoomFaces.Faces"/>.</param>
/// <param name="Corners">Its corners in <see cref="AddedRoomFaces.Corners"/>.</param>
/// <param name="FaceNormals">The normal of each face without its neighbors, with twice the area of the face as its length.</param>
/// <param name="SmoothNormals">What the group adds to the common normal at each of its positions, or nothing when it is flat.</param>
internal sealed record PlacedFaceGroup(VectorInt2 Sector, AddedFaceGroup Group, IReadOnlyList<RoomFace> Plain, Vector3[] PlainPositions, Range Faces, Range Corners, Vector3[] FaceNormals, IReadOnlyDictionary<Vector3, Vector3> SmoothNormals)
{
    /// <summary>Tells whether the faces of a group would get the same places again.</summary>
    /// <param name="group">The group that the sector has now.</param>
    /// <param name="plain">The face of the sector that the room has now.</param>
    /// <returns><see langword="true"/> when they would. The numbers of the vertices of the face can be others.</returns>
    public bool IsOf(AddedFaceGroup group, PlainFace plain)
    {
        if (!ReferenceEquals(group, Group) || plain.Faces.Count != Plain.Count)
            return false;

        for (int i = 0; i < Plain.Count; i++)
        {
            if (plain.Faces[i].Id != Plain[i].Id || plain.Faces[i].Shape != Plain[i].Shape || plain.Faces[i].VertexCount != Plain[i].VertexCount)
                return false;
        }

        return plain.GetPositions().AsSpan().SequenceEqual(PlainPositions);
    }

    /// <summary>Copies the faces and the corners behind those of a new list.</summary>
    /// <param name="kept">The list that has them.</param>
    /// <param name="plain">The face of the sector that the room has now.</param>
    /// <param name="faces">The new list of faces.</param>
    /// <param name="corners">The new list of corners.</param>
    /// <returns>Where they are now.</returns>
    public PlacedFaceGroup CopyTo(AddedRoomFaces kept, PlainFace plain, List<AddedRoomFace> faces, List<AddedRoomCorner> corners)
    {
        int firstFace = faces.Count;
        int firstCorner = corners.Count;

        faces.AddRange(kept.FaceSpan[Faces]);
        corners.AddRange(kept.CornerSpan[Corners]);

        int moved = firstCorner - Corners.Start.Value;

        foreach (ref AddedRoomFace face in CollectionsMarshal.AsSpan(faces)[firstFace..])
            face = face with { FirstCorner = face.FirstCorner + moved };

        if (!HasSameVertices(plain))
        {
            foreach (ref AddedRoomCorner corner in CollectionsMarshal.AsSpan(corners)[firstCorner..])
                corner = corner with { Place = Renumber(corner.Place, plain), TexturePlace = Renumber(corner.TexturePlace, plain) };
        }

        return this with { Plain = plain.Faces, Faces = firstFace..faces.Count, Corners = firstCorner..corners.Count };
    }

    // A room that got or lost a face elsewhere has other numbers for the vertices behind it.
    private bool HasSameVertices(PlainFace plain)
    {
        for (int i = 0; i < Plain.Count; i++)
        {
            if (plain.Faces[i] != Plain[i])
                return false;
        }

        return true;
    }

    private PlainPoint Renumber(in PlainPoint point, PlainFace plain)
    {
        int number = point.Face == Plain[0] ? 0 : 1;
        RoomFace face = plain.Faces[number];

        return point with { Face = face, FirstVertex = point.FirstVertex + face.FirstVertex - point.Face.FirstVertex };
    }
}
