#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>The faces of a room (its floors, ceilings and walls) that the compilers write.</summary>
internal static class RoomGeometryFaces
{
    /// <summary>
    /// Gets the faces of a room that a compiler writes, sector by sector (Z outer, X inner) in the order of the faces of each sector. A hidden room has
    /// none. A face that the room does not have, one that added faces cover, one with the invisible texture, with a texture whose image is missing, or with texture coordinates out of bounds is
    /// left out; the last two are reported as warnings.
    /// </summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="maxTexCoordSpan">The largest span of texture coordinates the engine can draw on one face, in pixels.</param>
    /// <param name="reporter">Receives the warnings of the faces left out, or <see langword="null"/> to leave them out silently.</param>
    public static IEnumerable<WrittenRoomFace> Written(Room room, float maxTexCoordSpan, IProgressReporter? reporter)
    {
        if (room.Properties.Hidden)
            yield break;

        for (int z = 0; z < room.NumZSectors; ++z)
        {
            for (int x = 0; x < room.NumXSectors; ++x)
            {
                foreach (SectorFace face in room.Sectors[x, z].GetFaceTextures().Keys)
                {
                    var id = new FaceId(x, z, face);

                    if (room.Drawn.TryGet(id, out RoomFace drawn) && room.Added?.Covers(id) != true && Find(room, drawn, maxTexCoordSpan, reporter) is { } written)
                        yield return written;
                }
            }
        }
    }

    /// <summary>Gets a face of a sector as a compiler writes it, also when added faces cover it.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="face">The face.</param>
    /// <param name="maxTexCoordSpan">The largest span of texture coordinates the engine can draw on one face, in pixels.</param>
    /// <param name="reporter">Receives the warning of a face left out, or <see langword="null"/> to leave it out silently.</param>
    /// <returns>The face, or <see langword="null"/> when its texture leaves it out.</returns>
    public static WrittenRoomFace? Find(Room room, in RoomFace face, float maxTexCoordSpan, IProgressReporter? reporter)
    {
        if (!face.Id.TryGetSector(out SectorFaceIdentity identity))
            return null;

        TextureArea texture = room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face);

        if (texture.TextureIsInvisible)
            return null;

        if (FindFault(texture, face.Shape == FaceShape.Triangle, maxTexCoordSpan, identity.Position, room) is { } fault)
        {
            reporter?.ReportWarn(fault);
            return null;
        }

        return new WrittenRoomFace(face, texture);
    }

    /// <summary>
    /// Gets the groups of faces that extensions added to a room, as a compiler writes them, sector by sector (X outer, Z inner). Faces with a texture that <see cref="Written"/> leaves out are left out as well.
    /// A group has one warning of each kind. The compiler leaves out a group that has a corner at a place that the level file has no number for, and writes the faces of the sector that it covers instead.
    /// </summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="maxTexCoordSpan">The largest span of texture coordinates the engine can draw on one face, in pixels.</param>
    /// <param name="rules">The rules of the compiler.</param>
    /// <param name="reporter">Receives the warnings of the faces and the groups left out, or <see langword="null"/> to leave them out silently.</param>
    /// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
    /// <returns>The groups that the room draws now.</returns>
    public static IReadOnlyList<WrittenAddedGroup> WrittenGroups<TVertex>(Room room, float maxTexCoordSpan, RoomGeometryRules<TVertex> rules, IProgressReporter? reporter) where TVertex : notnull
    {
        if (room.Properties.Hidden || room.Added is not { } added)
            return [];

        List<WrittenAddedGroup> groups = [];
        int next = 0;

        // The faces of the room are in the same order.
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (AddedFaceGroup group in room.Sectors[x, z].Looks.AddedFaces)
                {
                    if (AddedRoomFaceBuilder.FindPlain(room, x, z, group) is not { } plain)
                        continue;

                    int first = next;

                    while (next < added.Faces.Count && added.Faces[next] is var face && face.Group == group && face.Sector == new VectorInt2(x, z))
                        next++;

                    groups.Add(CreateGroup(room, added, group, new Range(first, next), group.CoversFace && next > first ? plain.Faces : [], maxTexCoordSpan, rules, reporter));
                }
            }
        }

        return groups;
    }

    /// <summary>Gets the faces of the groups from <see cref="WrittenGroups"/> whose corners all have a place in the level file.</summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="maxTexCoordSpan">The largest span of texture coordinates the engine can draw on one face, in pixels.</param>
    /// <param name="rules">The rules of the compiler.</param>
    /// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
    /// <returns>The faces.</returns>
    public static IEnumerable<WrittenAddedFace> WrittenAdded<TVertex>(Room room, float maxTexCoordSpan, RoomGeometryRules<TVertex> rules) where TVertex : notnull
        => WrittenGroups(room, maxTexCoordSpan, rules, reporter: null).Where(static group => group.HasPlaces).SelectMany(static group => group.Faces);

    private static WrittenAddedGroup CreateGroup<TVertex>(Room room, AddedRoomFaces added, AddedFaceGroup group, Range range, IReadOnlyList<RoomFace> covered, float maxTexCoordSpan, RoomGeometryRules<TVertex> rules, IProgressReporter? reporter)
        where TVertex : notnull
    {
        List<WrittenAddedFace> faces = [];
        HashSet<string> reported = [];

        for (int number = range.Start.Value; number < range.End.Value; number++)
        {
            AddedRoomFace face = added.Faces[number];

            if (!HasPlaces(room, added, face, rules))
            {
                reporter?.ReportWarn("The faces that '" + (group.ExtensionName.Length > 0 ? group.ExtensionName : group.ExtensionId) + "' added to sector (" + face.Sector.X + "," + face.Sector.Y + ") in room " + room.Name
                    + " reach too far for the level file. They were left out.");

                return new WrittenAddedGroup([], covered, HasPlaces: false);
            }

            TextureArea texture = added.TextureOf(face);

            if (texture.TextureIsInvisible)
                continue;

            if (FindFault(texture, face.CornerCount == 3, maxTexCoordSpan, face.Sector, room) is not { } fault)
                faces.Add(new WrittenAddedFace(added, face, texture));
            else if (reported.Add(fault))
                reporter?.ReportWarn(fault);
        }

        return new WrittenAddedGroup(faces, covered, HasPlaces: true);
    }

    private static string? FindFault(TextureArea texture, bool isTriangle, float maxTexCoordSpan, VectorInt2 sector, Room room)
    {
        if (texture.TextureIsUnavailable)
            return "Missing texture at sector (" + sector.X + "," + sector.Y + ") in room " + room.Name + ". Check texture file location.";

        if (isTriangle ? texture.AreTriangleCoordsOutOfBounds(maxTexCoordSpan) : texture.AreQuadCoordsOutOfBounds(maxTexCoordSpan))
            return "Texture is out of bounds at sector (" + sector.X + "," + sector.Y + ") in room " + room.Name + ". Wrong or resized texture file?";

        return null;
    }

    private static bool HasPlaces<TVertex>(Room room, AddedRoomFaces added, in AddedRoomFace face, RoomGeometryRules<TVertex> rules) where TVertex : notnull
    {
        for (int i = 0; i < face.CornerCount; i++)
        {
            if (!rules.HasPlace(room, added.Corners[face.FirstCorner + i].Position))
                return false;
        }

        return true;
    }
}
