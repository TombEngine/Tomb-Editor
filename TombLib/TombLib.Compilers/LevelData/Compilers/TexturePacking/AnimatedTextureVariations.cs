#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The shapes in which a face can show the frames of an animated texture set, so that the texture managers can tell from the corners of a face
/// whether it shows an animation: the whole quad, each of its four triangles, and all of these mirrored.
/// </summary>
internal static class AnimatedTextureVariations
{
    /// <summary>One shape of an animation: every frame cut to the shape, each repeated as often as the set says.</summary>
    /// <param name="IsForTriangle">Whether the frames are triangles.</param>
    /// <param name="Frames">The frames in the order they play.</param>
    public readonly record struct Variation(bool IsForTriangle, IReadOnlyList<TextureArea> Frames);

    /// <summary>Gets the shapes of an animated texture set: the quad and its four triangles, then the same mirrored; none for a trivial set.</summary>
    /// <param name="set">The animated texture set.</param>
    public static IEnumerable<Variation> Of(AnimatedTextureSet set)
    {
        if (set.AnimationIsTrivial)
            yield break;

        foreach (bool mirrored in new[] { false, true })
        {
            for (int triangle = 0; triangle <= 4; triangle++)
                yield return new Variation(triangle > 0, Frames(set, triangle, mirrored));
        }
    }

    // The frames of one shape: triangle 0 is the whole quad, triangles 1 to 4 leave out the fourth, the second, the third and the first corner.
    private static List<TextureArea> Frames(AnimatedTextureSet set, int triangle, bool mirrored)
    {
        var frames = new List<TextureArea>();

        foreach (AnimatedTextureFrame frame in set.Frames)
        {
            var area = new TextureArea { Texture = frame.Texture };

            switch (triangle)
            {
                case 0:
                    area.TexCoord0 = frame.TexCoord0;
                    area.TexCoord1 = frame.TexCoord1;
                    area.TexCoord2 = frame.TexCoord2;
                    area.TexCoord3 = frame.TexCoord3;
                    break;
                case 1:
                    area.TexCoord0 = frame.TexCoord0;
                    area.TexCoord1 = frame.TexCoord1;
                    area.TexCoord2 = frame.TexCoord2;
                    break;
                case 2:
                    area.TexCoord0 = frame.TexCoord0;
                    area.TexCoord1 = frame.TexCoord2;
                    area.TexCoord2 = frame.TexCoord3;
                    break;
                case 3:
                    area.TexCoord0 = frame.TexCoord0;
                    area.TexCoord1 = frame.TexCoord1;
                    area.TexCoord2 = frame.TexCoord3;
                    break;
                case 4:
                    area.TexCoord0 = frame.TexCoord1;
                    area.TexCoord1 = frame.TexCoord2;
                    area.TexCoord2 = frame.TexCoord3;
                    break;
            }

            if (triangle > 0)
                area.TexCoord3 = area.TexCoord2;

            if (mirrored)
                area.Mirror(triangle > 0);

            for (int i = 0; i < frame.Repeat; i++)
                frames.Add(area);
        }

        return frames;
    }
}
