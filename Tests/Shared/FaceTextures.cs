using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TestSupport;

/// <summary>Textures test levels, so that the check for faces without a texture finds nothing in them.</summary>
internal static class FaceTextures
{
    /// <summary>Gets a texture that a face shows: a tile of 64 by 64 pixels. An area without a size would be stored as the invisible texture.</summary>
    public static TextureArea Tile => new()
    {
        Texture = new LevelTexture(),
        TexCoord0 = new Vector2(0, 0),
        TexCoord1 = new Vector2(64, 0),
        TexCoord2 = new Vector2(64, 64),
        TexCoord3 = new Vector2(0, 64)
    };

    /// <summary>Gives a texture to every face that the built geometry of the rooms draws.</summary>
    /// <param name="level">The level, with its geometry built.</param>
    /// <returns>The level.</returns>
    public static Level Fill(Level level)
    {
        TextureArea texture = Tile;

        foreach (Room room in level.ExistingRooms)
        {
            foreach (SectorFaceIdentity face in room.RoomGeometry.VertexRangeLookup.Keys)
                room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, texture);
        }

        return level;
    }
}
