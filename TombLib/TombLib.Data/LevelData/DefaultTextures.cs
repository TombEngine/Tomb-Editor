#nullable enable

using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// Gives the faces of a room that have no texture the default texture of the level (<see cref="LevelSettings.DefaultTexture"/>). The sectors keep it as if somebody had put it there, so a later
/// default texture does not change these faces. This is the only part of a rebuild that changes the level.
/// </summary>
internal static class DefaultTextures
{
    /// <summary>
    /// Textures the faces that have none, in the sectors and in <see cref="Room.Plain"/>, which has to be up to date. Without a default texture nothing changes. The second triangle of a floor or a
    /// ceiling gets the texture also while the surface is one quad, so it has one when the surface folds later.
    /// </summary>
    /// <param name="room">The room.</param>
    public static void Fill(Room room)
    {
        TextureArea texture = room.Level.Settings.DefaultTexture;

        if (texture == TextureArea.None)
            return;

        // The order in which the faces of a sector get their textures decides their order in a compiled level: the walls as they were built, then the floor, then the ceiling.
        foreach (RoomFace face in room.Plain.Faces)
        {
            if (room.Plain.TextureOf(face) == TextureArea.None && face.Id.TryGetSector(out SectorFaceIdentity identity) && !IsFloorOrCeiling(identity.Face))
                FillFace(room, identity.Position.X, identity.Position.Y, identity.Face, texture);
        }

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                FillSurface(room, x, z, SectorFace.Floor, SectorFace.Floor_Triangle2, texture);
                FillSurface(room, x, z, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2, texture);
            }
        }
    }

    private static void FillSurface(Room room, int x, int z, SectorFace first, SectorFace second, in TextureArea texture)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.GetFaceTexture(first) != TextureArea.None && sector.GetFaceTexture(second) != TextureArea.None)
            return;

        if (!RoomFaceBuilder.HasSurface(room, x, z, isFloor: first == SectorFace.Floor))
            return;

        FillFace(room, x, z, first, texture);
        FillFace(room, x, z, second, texture);
    }

    private static void FillFace(Room room, int x, int z, SectorFace face, in TextureArea texture)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.GetFaceTexture(face) != TextureArea.None)
            return;

        sector.SetFaceTexture(face, texture);
        room.Plain.SetTexture(new FaceId(x, z, face), sector.GetFaceTexture(face));
    }

    private static bool IsFloorOrCeiling(SectorFace face)
        => face is SectorFace.Floor or SectorFace.Floor_Triangle2 or SectorFace.Ceiling or SectorFace.Ceiling_Triangle2;
}
