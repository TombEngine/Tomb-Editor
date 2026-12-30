#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The animations that were made of parts of frames (<see cref="AnimatedTexturePart"/>), by the places of their frames. A face looks only at those near it: there can be thousands of parts, each on
/// a face of its own.
/// </summary>
internal sealed class AnimatedPartIndex
{
    private readonly List<TextureAnimation> _animations = [];

    // The numbers of the animations that have a frame whose top left corner lies in a pixel.
    private readonly Dictionary<(AnimatedTextureSet Origin, int X, int Y), List<int>> _numbers = [];

    /// <summary>Adds an animation.</summary>
    /// <param name="animation">The animation, with its frames.</param>
    public void Add(TextureAnimation animation)
    {
        foreach ((int x, int y) in animation.Frames.Select(static frame => PixelOf(frame.GetRect().Start)).Distinct())
        {
            if (!_numbers.TryGetValue((animation.Origin, x, y), out List<int>? numbers))
                _numbers.Add((animation.Origin, x, y), numbers = []);

            numbers.Add(_animations.Count);
        }

        _animations.Add(animation);
    }

    /// <summary>Gets the animations that can have a frame whose corners are within <see cref="AnimatedTexturePart.LookupMargin"/> of those of a part.</summary>
    /// <param name="part">The part.</param>
    /// <param name="isForTriangle">Whether the part is a triangle.</param>
    /// <returns>The animations in the order in which they were added.</returns>
    public IEnumerable<TextureAnimation> FindNear(AnimatedTexturePart part, bool isForTriangle)
    {
        (int partX, int partY) = PixelOf(part.Shown.GetRect(isForTriangle).Start);
        var near = new SortedSet<int>();

        // The margin is less than a pixel.
        for (int x = partX - 1; x <= partX + 1; x++)
        {
            for (int y = partY - 1; y <= partY + 1; y++)
            {
                if (_numbers.TryGetValue((part.Origin, x, y), out List<int>? numbers))
                    near.UnionWith(numbers);
            }
        }

        return near.Select(number => _animations[number]).Where(animation => animation.Origin == part.Origin);
    }

    private static (int X, int Y) PixelOf(Vector2 corner)
        => ((int)float.Floor(corner.X), (int)float.Floor(corner.Y));
}
