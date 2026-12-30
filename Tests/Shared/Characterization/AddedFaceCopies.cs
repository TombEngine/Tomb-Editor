using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TestSupport;

/// <summary>Makes added faces that are the same as the faces of the sectors that they belong to, so whatever shows, lights or compiles them has to come to the same result.</summary>
public static class AddedFaceCopies
{
    /// <summary>Adds a copy to every face of a room. A face whose corners are no whole numbers has no exact one and is left out.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="coversFaces">Whether the copies are drawn instead of the faces.</param>
    /// <returns>The number of faces that got a copy.</returns>
    public static int AddTo(Room room, bool coversFaces)
    {
        int count = 0;

        foreach (var faces in room.Plain.Faces.GroupBy(face => TargetOf(room, face)))
        {
            if (Create(room, faces.Key.Sector, faces.Key.Target, coversFaces) is not { } group)
                continue;

            room.GetSector(faces.Key.Sector).Looks.AddFaces(group);
            count += faces.Count();
        }

        return count;
    }

    private static (VectorInt2 Sector, AddedFaceTarget Target) TargetOf(Room room, RoomFace face)
    {
        SectorFaceIdentity identity = face.SectorFace();
        Sector sector = room.GetSector(identity.Position);
        bool isFloor = identity.Face is SectorFace.Floor or SectorFace.Floor_Triangle2;

        if (!isFloor && identity.Face is not (SectorFace.Ceiling or SectorFace.Ceiling_Triangle2))
            return (identity.Position, new AddedFaceTarget(identity.Face));

        SectorSurface surface = isFloor ? sector.Floor : sector.Ceiling;
        SurfaceHalf? half = surface.DiagonalSplit == DiagonalSplit.None ? null : surface.HalfOf(identity.Face);

        return (identity.Position, new AddedFaceTarget(isFloor ? SectorFace.Floor : SectorFace.Ceiling, half));
    }

    private static AddedFaceGroup? Create(Room room, VectorInt2 sector, AddedFaceTarget target, bool coversFace)
    {
        PlainFace plain = PlainFace.Find(room, sector.X, sector.Y, target)!;
        var places = new Dictionary<Vector3, AddedFaceCorner>();

        foreach (AddedFaceCorner corner in from along in new ushort[] { 0, AddedFaceCorner.PlaceSize } from up in new ushort[] { 0, AddedFaceCorner.PlaceSize } select new AddedFaceCorner(along, up))
        {
            if (plain.Contains(corner))
                places.TryAdd(plain.GetPosition(corner), corner);
        }

        var corners = new List<AddedFaceCorner>();
        var faces = new List<AddedFacePolygon>();

        foreach (RoomFace face in plain.Faces)
        {
            int first = corners.Count;

            for (int number = 0; number < room.Plain.CornerCount(face); number++)
            {
                if (!places.TryGetValue(room.Plain.Positions[room.Plain.Corner(face, number)], out AddedFaceCorner place))
                    return null;

                corners.Add(place);
            }

            faces.Add(corners.Count - first == 3 ? new((ushort)first, (ushort)(first + 1), (ushort)(first + 2)) : new((ushort)first, (ushort)(first + 1), (ushort)(first + 2), (ushort)(first + 3)));
        }

        return new AddedFaceGroup("test.copies", target, [.. corners], [.. faces]) { CoversFace = coversFace };
    }
}
