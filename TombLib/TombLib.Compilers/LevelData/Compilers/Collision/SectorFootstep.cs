#nullable enable

using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>The footstep sound of a sector as both compilers read it from the texture of its floor.</summary>
internal static class SectorFootstep
{
    /// <summary>
    /// Gets the footstep sound of a sector: the sound of the level texture on the first floor triangle that has one, read at the top left corner of the
    /// texture area, or stone when neither has one.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The X position of the sector in the room.</param>
    /// <param name="z">The Z position of the sector in the room.</param>
    public static TextureFootStep.Type Of(Room room, int x, int z)
    {
        Sector sector = room.Sectors[x, z];

        return SoundOf(!sector.Floor.IsQuad, sector.GetFaceTexture(SectorFace.Floor))
            ?? SoundOf(!sector.Floor.IsQuad, sector.GetFaceTexture(SectorFace.Floor_Triangle2))
            ?? TextureFootStep.Type.Stone;
    }

    private static TextureFootStep.Type? SoundOf(bool isTriangle, TextureArea area)
    {
        if (area.TextureIsInvisible || area.TextureIsUnavailable || area.TextureIsDegenerate || area.Texture is not LevelTexture texture)
            return null;

        Vector2 topLeft = Vector2.Min(Vector2.Min(area.TexCoord0, area.TexCoord1), isTriangle ? area.TexCoord2 : Vector2.Min(area.TexCoord2, area.TexCoord3));
        return texture.GetTextureSoundFromTexCoord(topLeft);
    }
}
