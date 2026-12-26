#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The part of an animation that a face shows when a group texturing tool spread one frame over several faces: the texture area of the face then lies inside its parent area,
/// which is the frame. The same part of every frame makes an animation of its own, which plays in step with the parts on the other faces.
/// </summary>
/// <param name="Origin">The animated texture set of the frame.</param>
/// <param name="ShownFrame">The frame that the face shows a part of.</param>
/// <param name="Shown">What the face shows, with the corners in their canonical order and the texture of the frame.</param>
internal readonly record struct AnimatedTexturePart(AnimatedTextureSet Origin, AnimatedTextureFrame ShownFrame, TextureArea Shown)
{
    /// <summary>
    /// How far apart the corners of two faces may be to share a part, in pixels. The tools cut a frame into parts of any size, often of a few pixels only, so this is much less than
    /// what the lookup of whole frames allows: it takes up rounding, not a neighboring part.
    /// </summary>
    public const float LookupMargin = 0.5f;

    /// <summary>
    /// Finds the frame that a face shows a part of. Only level textures have frames in parts: the parent area of an object or an imported geometry is its whole picture. Animations
    /// that scroll and videos have no parts, because they do not play by showing one frame after another.
    /// </summary>
    /// <param name="sets">The animated texture sets of the level.</param>
    /// <param name="texture">The texture area of the face.</param>
    /// <param name="isForTriangle">Whether the face is a triangle.</param>
    /// <param name="margin">How far the parent area and the frame may be apart on each side, in pixels.</param>
    /// <returns>The part of the closest frame, or <see langword="null"/> when the parent area of the face is no frame.</returns>
    public static AnimatedTexturePart? Find(IReadOnlyList<AnimatedTextureSet> sets, TextureArea texture, bool isForTriangle, float margin)
    {
        if (sets.Count == 0 || texture.ParentArea.IsZero || texture.Texture is not LevelTexture || !texture.ParentArea.Inflate(margin).Contains(texture.GetRect(isForTriangle)))
            return null;

        AnimatedTextureSet? origin = null;
        AnimatedTextureFrame? shownFrame = null;
        float closest = margin;

        foreach (AnimatedTextureSet set in sets)
        {
            if (set.AnimationIsTrivial || set.IsUvRotate || set.AnimationType == AnimatedTextureAnimationType.Video)
                continue;

            foreach (AnimatedTextureFrame frame in set.Frames)
            {
                if (!ShowSamePicture(frame.Texture, texture.Texture) || !IsParallelogram(frame))
                    continue;

                float distance = GetDistance(Rectangle2.FromCoordinates(frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3), texture.ParentArea);

                // The first one of frames that are equally close, as a set can repeat a frame.
                if (distance < closest || (shownFrame is null && distance == closest))
                {
                    (origin, shownFrame, closest) = (set, frame, distance);
                }
            }
        }

        if (origin is null || shownFrame is null)
            return null;

        TextureArea shown = texture.GetCanonicalTexture(isForTriangle);
        shown.Texture = shownFrame.Texture;
        shown.ParentArea = Rectangle2.Zero;

        return new AnimatedTexturePart(origin, shownFrame, shown);
    }

    /// <summary>Cuts the part out of every frame of the animation.</summary>
    /// <param name="isForTriangle">Whether the face is a triangle.</param>
    /// <returns>The parts in the order they play, each repeated as often as its frame. The parent area of each is the whole pixels around it, so that a part is never empty.</returns>
    public IReadOnlyList<TextureArea> CutFrames(bool isForTriangle)
    {
        int cornerCount = isForTriangle ? 3 : 4;
        Span<Vector2> places = stackalloc Vector2[cornerCount];

        for (int i = 0; i < cornerCount; i++)
            places[i] = GetPlaceInFrame(ShownFrame, Shown.GetTexCoord(i));

        var frames = new List<TextureArea>();

        foreach (AnimatedTextureFrame frame in Origin.Frames)
        {
            var part = new TextureArea { Texture = frame.Texture };

            // The frame that the face shows takes the corners of the face themselves. A frame need not be an exact parallelogram, so cutting it at the places can miss them.
            bool isShown = frame.Equals(ShownFrame);

            for (int i = 0; i < cornerCount; i++)
                part.SetTexCoord(i, PixelSnap.Snap(isShown ? Shown.GetTexCoord(i) : GetPointAt(frame, places[i])));

            if (isForTriangle)
                part.TexCoord3 = part.TexCoord2;

            Rectangle2 area = part.GetRect(isForTriangle);
            part.ParentArea = new Rectangle2(MathF.Floor(area.X0), MathF.Floor(area.Y0), MathF.Ceiling(area.X1), MathF.Ceiling(area.Y1));

            for (int i = 0; i < frame.Repeat; i++)
                frames.Add(part);
        }

        return frames;
    }

    private static bool ShowSamePicture(Texture? first, Texture second)
        => ReferenceEquals(first, second)
            || (first is LevelTexture && !string.IsNullOrEmpty(first.AbsolutePath) && string.Equals(first.AbsolutePath, second.AbsolutePath, StringComparison.OrdinalIgnoreCase));

    // Where a point lies in a frame: 0 to 1 along the edge from the first to the second corner, and along the edge from the first to the fourth. The frame is a parallelogram.
    private static Vector2 GetPlaceInFrame(AnimatedTextureFrame frame, Vector2 point)
    {
        Vector2 across = frame.TexCoord1 - frame.TexCoord0;
        Vector2 down = frame.TexCoord3 - frame.TexCoord0;
        Vector2 offset = point - frame.TexCoord0;

        return new Vector2(Cross(offset, down), Cross(across, offset)) / Cross(across, down);
    }

    // The point at a place of a frame. The frames of an animator can have any four corners, so the place is weighed between all of them.
    private static Vector2 GetPointAt(AnimatedTextureFrame frame, Vector2 place)
        => Vector2.Lerp(Vector2.Lerp(frame.TexCoord0, frame.TexCoord1, place.X), Vector2.Lerp(frame.TexCoord3, frame.TexCoord2, place.X), place.Y);

    private static bool IsParallelogram(AnimatedTextureFrame frame)
        => Vector2.Distance(frame.TexCoord1 + frame.TexCoord3, frame.TexCoord0 + frame.TexCoord2) < LookupMargin
            && MathF.Abs(Cross(frame.TexCoord1 - frame.TexCoord0, frame.TexCoord3 - frame.TexCoord0)) >= 1.0f;

    private static float Cross(Vector2 first, Vector2 second)
        => first.X * second.Y - first.Y * second.X;

    // The largest distance between two sides that belong together.
    private static float GetDistance(Rectangle2 first, Rectangle2 second)
    {
        Vector2 start = Vector2.Abs(first.Start - second.Start);
        Vector2 end = Vector2.Abs(first.End - second.End);

        return MathF.Max(MathF.Max(start.X, start.Y), MathF.Max(end.X, end.Y));
    }
}
