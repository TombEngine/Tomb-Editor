#nullable enable

using System.Collections.Generic;
using System.Linq;
using NLog;
using TombLib.IO;
using TombLib.LevelData.AddedFaces;

namespace TombLib.LevelData.IO;

/// <summary>
/// Writes and reads the faces that extensions added to the sectors of a room as a chunk of the room in a PRJ2 file.
/// </summary>
/// <remarks>
/// A room without such faces has no chunk, so its bytes are the same as before the faces existed. Each group is a child chunk of its own: one that is damaged or unknown to this version takes
/// no other with it. A group that this version knows only in part marks the level as one with unknown data, which the editor does not save, so that nothing is lost.
/// </remarks>
internal static class Prj2AddedFacesChunk
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Writes the added faces of a room, if it has any.</summary>
    /// <param name="chunkIO">The writer, inside the chunk of the room.</param>
    /// <param name="room">The room.</param>
    /// <param name="textures">The numbers of the textures of the level.</param>
    public static void Write(ChunkWriter chunkIO, Room room, IReadOnlyDictionary<LevelTexture, int> textures)
    {
        if (!room.Sectors.Cast<Sector>().Any(static sector => !sector.Looks.AddedFaces.IsEmpty))
            return;

        using (chunkIO.WriteChunk(Prj2Chunks.RoomAddedFaces, long.MaxValue))
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                for (int x = 0; x < room.NumXSectors; x++)
                {
                    foreach (AddedFaceGroup group in room.Sectors[x, z].Looks.AddedFaces)
                    {
                        byte[] bytes = AddedFaceGroupBytes.Write(group, GetNumber);

                        using (chunkIO.WriteChunk(Prj2Chunks.AddedFaceGroup, long.MaxValue))
                        {
                            LEB128.Write(chunkIO.Raw, x + (z * room.NumXSectors));
                            chunkIO.Raw.Write(bytes, 0, bytes.Length);
                        }
                    }
                }
            }

            chunkIO.WriteChunkEnd();
        }

        int GetNumber(LevelTexture texture)
        {
            if (textures.TryGetValue(texture, out int number))
                return number;

            s_logger.Warn("The added faces of room " + room.Name + " have a texture referring to a texture file " + texture.Path + " which is missing from project.");
            return -1;
        }
    }

    /// <summary>Reads the added faces of a room.</summary>
    /// <param name="chunkIO">The reader, at the children of the chunk.</param>
    /// <param name="room">The room.</param>
    /// <param name="textures">The textures of the level by their numbers.</param>
    public static void Read(ChunkReader chunkIO, Room room, IReadOnlyDictionary<long, LevelTexture> textures)
    {
        chunkIO.ReadChunks((id, size) =>
        {
            if (id != Prj2Chunks.AddedFaceGroup)
                return false;

            long start = chunkIO.Raw.BaseStream.Position;
            int sector = LEB128.ReadInt(chunkIO.Raw);
            byte[] bytes = chunkIO.ReadChunkArrayOfBytes(size - (chunkIO.Raw.BaseStream.Position - start));
            AddedFaceGroup? group = AddedFaceGroupBytes.Read(bytes, number => textures.GetValueOrDefault(number), out bool hasUnknownData);

            if (hasUnknownData)
            {
                s_logger.Warn("The added faces of room " + room.Name + " have data that this version does not know.");
                chunkIO.ReportUnknownData();
            }

            if (group is not null)
                room.Sectors[sector % room.NumXSectors, sector / room.NumXSectors].Looks.AddFaces(group);

            return true;
        });
    }
}
