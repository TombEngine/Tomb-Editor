#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>Faces that a change of the shape leaves to be textured.</summary>
/// <param name="Count">The number of faces.</param>
/// <param name="Rooms">The faces by room, at most <see cref="FaceTextureWatch.MaxListed"/> in all.</param>
public sealed record FacesToTexture(
    [property: Description("The number of faces, those that are not listed included.")] int Count,
    [property: Description("The faces by room, at most 32 in all.")] IReadOnlyList<RoomFaces> Rooms);

/// <summary>Faces of one room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Faces">The faces.</param>
public sealed record RoomFaces(
    [property: Description("The slot of the room, which can be a room beside the one of the command.")] int Room,
    [property: Description("The faces, as textures.apply-faces takes them.")] IReadOnlyList<FaceAddress> Faces);

/// <summary>
/// Finds what a change of the shape did to the textures: the faces that it added have none, and a wall that it divided shows the whole tile on the piece that keeps its name, and a
/// floor of two triangles that became flat stretches the half tile of its first triangle over the square. The user sees it in the 3D view, an agent only in the answer.
/// </summary>
internal sealed class FaceTextureWatch
{
    /// <summary>The most faces that an answer lists of one kind.</summary>
    public const int MaxListed = 32;

    /// <summary>What an answer says of the faces without a texture.</summary>
    public const string UntexturedDescription = "The faces that the run left without a texture, which are holes in the game: those that it added, a new piece of a divided wall among them. Where the level has a default texture they show that. Left out when there are none, and for a room that had no textured face before.";

    /// <summary>What an answer says of the faces that show their texture squeezed or stretched now.</summary>
    public const string ResizedDescription = "The wall faces that kept their texture but are smaller or larger now, so the same piece of the texture is squeezed or stretched: a division does not cut the texture of the wall. Texture them again, or give them the part of the tile that they should show. Also the floors and ceilings that were two triangles and became one flat square: the square keeps the three corners of its first triangle, which smears the tile. Put the tile on floor and floor_Triangle2 (or ceiling and ceiling_Triangle2) again. Left out when there are none.";

    private readonly Level _level;
    private List<(Room Room, Dictionary<SectorFaceIdentity, Face> Faces)> _before;

    /// <summary>Initializes a new instance of the <see cref="FaceTextureWatch"/> class with the present faces of rooms and of the rooms beside them.</summary>
    /// <param name="level">The level.</param>
    /// <param name="rooms">The rooms whose shape is about to change, with their geometry built.</param>
    public FaceTextureWatch(Level level, params Room[] rooms)
    {
        _level = level;

        _before = [.. rooms
            .SelectMany(static room => room.AndAdjoiningRooms)
            .SelectMany(static other => new[] { other, other.AlternateOpposite })
            .OfType<Room>()
            .Distinct()
            .Select(other => (other, ReadFaces(other)))];
    }

    /// <summary>Takes into account that a room grew at its lower sides, so that its sectors have other coordinates now.</summary>
    /// <param name="room">The room.</param>
    /// <param name="offset">How far the sectors moved.</param>
    public void Shift(Room room, VectorInt2 offset)
    {
        if (offset == VectorInt2.Zero)
            return;

        _before = [.. _before.Select(entry => entry.Room == room
            ? (room, entry.Faces.ToDictionary(face => new SectorFaceIdentity(face.Key.Position.X + offset.X, face.Key.Position.Y + offset.Y, face.Key.Face), static face => face.Value))
            : entry)];
    }

    /// <summary>Finds the faces without a texture that the change added, or left without one.</summary>
    /// <returns>The faces, or <see langword="null"/> when there are none.</returns>
    public FacesToTexture? FindUntextured()
    {
        // A room that was not textured yet is textured later anyway.
        return List(_before.Where(static entry => entry.Faces.Values.Any(static face => !face.IsBare)),
            static (before, now) => now.IsBare && before is not { IsBare: true });
    }

    /// <summary>Finds the walls that kept their texture and got another size, and the squares that kept the texture of a triangle.</summary>
    /// <returns>The faces, or <see langword="null"/> when there are none.</returns>
    public FacesToTexture? FindResized()
    {
        return List(_before, static (before, now) => !now.IsBare && !now.Texture.TextureIsInvisible && before is { } old && old.Texture == now.Texture && (IsOtherWall(old, now) || IsSquareOfTriangle(old, now)));

        static bool IsOtherWall(Face before, Face now)
            => now.WallSize > 0.0f && Math.Abs(before.WallSize - now.WallSize) > 1.0f;

        static bool IsSquareOfTriangle(Face before, Face now)
            => before.IsTriangle && !now.IsTriangle && now.Texture.TextureIsTriangle;
    }

    private FacesToTexture? List(IEnumerable<(Room Room, Dictionary<SectorFaceIdentity, Face> Faces)> rooms, Func<Face?, Face, bool> isMeant)
    {
        List<(int Slot, SectorFaceIdentity Face)> found =
        [
            .. rooms
                .SelectMany(entry => ReadFaces(entry.Room)
                    .Where(now => isMeant(entry.Faces.TryGetValue(now.Key, out Face before) ? before : null, now.Value))
                    .Select(now => (RoomLookup.GetSlot(_level, entry.Room), now.Key)))
                .OrderBy(static face => face.Item1)
                .ThenBy(static face => face.Key)
        ];

        if (found.Count == 0)
            return null;

        return new FacesToTexture(found.Count,
        [
            .. found.Take(MaxListed)
                .GroupBy(static face => face.Slot, static face => new FaceAddress(face.Face.Position.X, face.Face.Position.Y, face.Face.Face))
                .Select(static faces => new RoomFaces(faces.Key, [.. faces]))
        ]);
    }

    private Dictionary<SectorFaceIdentity, Face> ReadFaces(Room room)
    {
        TextureArea defaultTexture = _level.Settings.DefaultTexture;
        var faces = new Dictionary<SectorFaceIdentity, Face>(room.RoomGeometry.VertexRangeLookup.Count);

        foreach ((SectorFaceIdentity identity, VertexRange range) in room.RoomGeometry.VertexRangeLookup)
        {
            TextureArea texture = room.GetSector(identity.Position).GetFaceTexture(identity.Face);
            bool isBare = texture.Texture is null ? UntexturedCheck.ShowsNothing(room, identity) : texture == defaultTexture;

            faces.Add(identity, new Face(texture, isBare, identity.Face.IsNonWall() ? 0.0f : SizeOf(room.RoomGeometry, range), range.Count == 3));
        }

        return faces;
    }

    private static float SizeOf(RoomGeometry geometry, VertexRange range)
    {
        float size = 0.0f;

        for (int vertex = range.Start; vertex < range.Start + range.Count; vertex += 3)
        {
            Vector3 corner = geometry.VertexPositions[vertex];

            size += Vector3.Cross(geometry.VertexPositions[vertex + 1] - corner, geometry.VertexPositions[vertex + 2] - corner).Length() / 2.0f;
        }

        return size;
    }

    private readonly record struct Face(TextureArea Texture, bool IsBare, float WallSize, bool IsTriangle);
}
