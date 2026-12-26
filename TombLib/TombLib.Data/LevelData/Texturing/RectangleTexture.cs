#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>A rectangle of a texture with its turns and its mirroring, from which a face got its texture (see <see cref="TextureAreas.FromRectangle"/>).</summary>
/// <param name="Area">The rectangle, in pixels of the texture.</param>
/// <param name="QuarterTurns">How many quarter turns the texture has, after the mirroring.</param>
/// <param name="Mirror">Whether the texture is mirrored.</param>
/// <param name="UvFixer">Whether the texture was fitted to the shape of the face (see <see cref="FaceTextureFit"/>).</param>
public readonly record struct RectangleTexture(Rectangle2 Area, int QuarterTurns, bool Mirror, bool UvFixer)
{
    // The corners are floats that went through a few sums; a hundredth of a pixel shows nowhere.
    private const float Tolerance = 0.01f;

    /// <summary>Finds the rectangle, the turns and the mirroring that give a face the texture that it holds.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="pos">The sector in the room.</param>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture that the face holds.</param>
    /// <returns>
    /// The rectangle, fitted and with as few turns as possible, or <see langword="null"/> when no rectangle gives this texture: one that was stretched over several faces or cut freely, or one of a
    /// face whose shape changed since.
    /// </returns>
    public static RectangleTexture? Find(Room room, VectorInt2 pos, SectorFace face, TextureArea texture)
    {
        Rectangle2 area = texture.GetRect();

        foreach (RectangleTexture candidate in Candidates(area))
        {
            TextureArea applied = TextureAreas.FromRectangle(texture.Texture, area, candidate.QuarterTurns, candidate.Mirror, texture.BlendMode, texture.DoubleSided);

            if (candidate.On(room, pos, face, applied) is { } fitted && HasSameCorners(fitted, texture))
                return candidate;
        }

        return null;
    }

    private static IEnumerable<RectangleTexture> Candidates(Rectangle2 area)
    {
        foreach (bool uvFixer in new[] { true, false })
        {
            foreach (bool mirror in new[] { false, true })
            {
                for (int turns = 0; turns < 4; turns++)
                    yield return new RectangleTexture(area, turns, mirror, uvFixer);
            }
        }
    }

    // What a face holds after the Fill tool put a texture on it: a texture on a ceiling is mirrored first, and once more as every texture on a ceiling is.
    private TextureArea? On(Room room, VectorInt2 pos, SectorFace face, TextureArea texture)
    {
        if (face.IsCeiling())
            texture.Mirror();

        return FaceTextureFit.TryFit(room, pos, face, texture, UvFixer, autocorrectCeiling: true, out TextureArea fitted) ? fitted : null;
    }

    private static bool HasSameCorners(TextureArea first, TextureArea second)
    {
        for (int corner = 0; corner < 4; corner++)
        {
            if (Vector2.Distance(first.GetTexCoord(corner), second.GetTexCoord(corner)) > Tolerance)
                return false;
        }

        return true;
    }
}
