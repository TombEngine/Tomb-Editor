using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies the sectors of a room into the records of the extensions.
/// </summary>
/// <param name="ids">Numbers the rooms and the portals.</param>
public sealed class SectorReader(LevelIds ids)
{
    /// <summary>
    /// Reads the sectors of a room, on the UI thread.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="id">The room.</param>
    /// <param name="revision">The revision of the level.</param>
    /// <returns>The copy, or <see langword="null"/> when the level does not have the room.</returns>
    public RoomSectors? Read(Level level, RoomId id, long revision)
    {
        if (level.ExistingRooms.FirstOrDefault(candidate => ids.GetId(candidate) == id) is not { } room)
            return null;

        List<FaceTexture>?[] faces = ReadFaces(room, new LevelTextures(level.Settings));
        var sectors = new LevelSector[room.NumXSectors * room.NumZSectors];

        for (int index = 0; index < sectors.Length; index++)
            sectors[index] = ReadSector(room, index / room.NumZSectors, index % room.NumZSectors, faces[index]);

        return new RoomSectors { Room = id, Revision = revision, Width = room.NumXSectors, Length = room.NumZSectors, Sectors = sectors };
    }

    private LevelSector ReadSector(Room room, int x, int z, List<FaceTexture>? faces)
    {
        Sector sector = room.Sectors[x, z];

        return new LevelSector
        {
            X = x,
            Z = z,
            Kind = SectorShapes.GetKind(sector),
            Floor = SectorShapes.GetSurface(sector, isFloor: true),
            Ceiling = SectorShapes.GetSurface(sector, isFloor: false),
            Flags = SectorShapes.GetFlags(sector),
            FloorPortal = GetId(sector.FloorPortal),
            CeilingPortal = GetId(sector.CeilingPortal),
            WallPortal = GetId(sector.WallPortal),
            Triggers = [.. sector.Triggers.Select(ids.GetId)],
            Faces = faces ?? []
        };
    }

    // Goes through the faces of the room once, instead of asking for each that a sector can have.
    private static List<FaceTexture>?[] ReadFaces(Room room, LevelTextures textures)
    {
        var faces = new List<FaceTexture>?[room.NumXSectors * room.NumZSectors];

        foreach (RoomFace drawn in room.Drawn.SortedFaces)
        {
            if (!drawn.Id.TryGetSector(out SectorFaceIdentity place) || SectorFaces.GetName(room.Drawn, drawn, place.Face) is not { } name)
                continue;

            (faces[place.Position.X * room.NumZSectors + place.Position.Y] ??= []).Add(new FaceTexture(name, textures.Create(room.Drawn.TextureOf(drawn))) { IsFitted = true });
        }

        return faces;
    }

    private ObjectId? GetId(PortalInstance? portal)
        => portal is null ? null : ids.GetId(portal);
}
