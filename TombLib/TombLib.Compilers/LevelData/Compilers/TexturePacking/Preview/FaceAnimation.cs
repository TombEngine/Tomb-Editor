#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking.Preview;

/// <summary>The animation that a face shows in the game, from the frame that the face is painted with. All faces with the same picture share one.</summary>
public sealed class FaceAnimation
{
    internal FaceAnimation(AnimatedTextureSet set, IReadOnlyList<TextureArea> frames, int paintedFrame, bool scrolls)
    {
        Set = set;
        Frames = frames;
        PaintedFrame = paintedFrame;
        Scrolls = scrolls;
    }

    /// <summary>Gets the animated texture set, for its speed.</summary>
    public AnimatedTextureSet Set { get; }

    /// <summary>
    /// Gets what the face shows of each frame, in the order they play and as often as the set repeats them. The corners of all of them belong together (see <see cref="AnimatedRoomFace.Corners"/>); a
    /// triangle has its last corner twice. A picture that scrolls is the only one.
    /// </summary>
    public IReadOnlyList<TextureArea> Frames { get; }

    /// <summary>Gets the number of the frame that the face is painted with, which it shows first.</summary>
    public int PaintedFrame { get; }

    /// <summary>Gets a value that says whether the picture moves over the face. Otherwise the frames follow one another.</summary>
    public bool Scrolls { get; }
}
