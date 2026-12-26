#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The frames of an animated texture set in the shape in which a face shows them.</summary>
/// <param name="origin">The animated texture set.</param>
/// <param name="areas">The collection that the frames go to, which is empty yet.</param>
/// <param name="showsPart">Whether the frames are cut to a part (see <see cref="AnimatedTexturePart"/>).</param>
internal sealed class TextureAnimation(AnimatedTextureSet origin, TextureAreaCollection areas, bool showsPart)
{
    /// <summary>Gets the animated texture set.</summary>
    public AnimatedTextureSet Origin { get; } = origin;

    /// <summary>Gets the areas of the frames. Frames that overlap share a parent area, so the areas are not in the order of the frames.</summary>
    public TextureAreaCollection Areas { get; } = areas;

    /// <summary>
    /// Gets a value that says whether the frames are cut to a part. Only a face that shows that part of a frame takes the animation; a face that shows the same pixels as an ordinary texture stands still.
    /// </summary>
    public bool ShowsPart { get; } = showsPart;

    /// <summary>Gets the frames in the order they play.</summary>
    public IEnumerable<ChildTextureArea> Frames
        => Areas.Parents.SelectMany(static parent => parent.Children).OrderBy(static frame => frame.FrameNumber);

    /// <summary>Adds the frames. They are not compared with each other, because an animation can show the same area more than once.</summary>
    /// <param name="frames">The frames in the order they play.</param>
    /// <param name="destination">The group of pages of the faces that can show the animation.</param>
    /// <param name="isForTriangle">Whether the faces are triangles.</param>
    /// <param name="maxJoinedSize">The largest side of the area to which overlapping frames may join, in pixels.</param>
    public void AddFrames(IEnumerable<TextureArea> frames, TextureDestination destination, bool isForTriangle, int maxJoinedSize)
    {
        int number = 0;

        foreach (TextureArea frame in frames)
            Areas.Add(frame, destination, isForTriangle, maxJoinedSize).Child.FrameNumber = number++;
    }

    /// <summary>Gets the sequence for the level file. Its frames stay the same when other areas take over their places.</summary>
    public AnimatedSequence ToSequence()
        => new(Origin, [.. Frames]);
}
