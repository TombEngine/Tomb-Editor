using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TestSupport;

/// <summary>Textures test levels, so that the check for faces without a texture finds nothing in them.</summary>
internal static class FaceTextures
{
    /// <summary>Gives a texture to every face that the built geometry of the rooms draws.</summary>
    /// <param name="level">The level, with its geometry built.</param>
    /// <returns>The level.</returns>
    public static Level Fill(Level level)
    {
        var texture = new TextureArea { Texture = new LevelTexture() };

        foreach (Room room in level.ExistingRooms)
        {
            foreach (SectorFaceIdentity face in room.RoomGeometry.VertexRangeLookup.Keys)
                room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, texture);
        }

        return level;
    }
}
