using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Makes level textures with squares of footstep sounds and bump levels, and selections of those squares as the maps of the Texture sounds and Bump maps windows
/// give them.
/// </summary>
internal static class TextureSquares
{
    /// <summary>The width and height of a square, in pixels, for footstep sounds and bump levels alike.</summary>
    public const float Size = LevelTexture.FootStepSoundGranularity;

    /// <summary>
    /// Adds a texture of 4 by 4 squares to the level, every square with one footstep sound and no bump level.
    /// </summary>
    /// <param name="workspace">The workspace whose level gets the texture.</param>
    /// <returns>The texture.</returns>
    public static LevelTexture Add(Workspace workspace)
    {
        var texture = new LevelTexture();

        texture.ResizeFootStepSounds(4, 4);
        texture.ResizeBumpMappingInfos(4, 4);
        workspace.Level.Settings.Textures.Add(texture);

        return texture;
    }

    /// <summary>
    /// Selects the squares from (<paramref name="x0"/>, <paramref name="y0"/>) up to, and without, (<paramref name="x1"/>, <paramref name="y1"/>).
    /// </summary>
    public static TextureArea Select(LevelTexture texture, int x0, int y0, int x1, int y1)
    {
        return new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(x0 * Size, y0 * Size),
            TexCoord1 = new Vector2(x1 * Size, y0 * Size),
            TexCoord2 = new Vector2(x1 * Size, y1 * Size),
            TexCoord3 = new Vector2(x0 * Size, y1 * Size)
        };
    }
}
