#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Animations that a face can look up by what it shows. Most faces show no animation, and a level has ten shapes of each animated texture set, so a face must not go through all of them.
/// </summary>
/// <param name="margin">How far apart the corners of a face and of a frame may be on each axis, in pixels.</param>
/// <param name="findCopies">Whether an object that carries a copy of a frame in its own texture shows the animation too (see <see cref="CopiedPicture"/>).</param>
internal sealed class AnimationIndex(float margin, bool findCopies)
{
    // The side of a cell, in pixels: much larger than the margin, so that a face looks into one cell most of the time.
    private const float CellSize = 32.0f;

    private readonly List<TextureAnimation> _animations = [];
    private readonly Dictionary<(int X, int Y), List<int>> _byCell = [];
    private readonly Dictionary<PictureKey, List<int>> _byPicture = [];
    private readonly SortedSet<int> _found = [];

    /// <summary>Adds an animation behind the others.</summary>
    /// <param name="animation">The animation with all of its frames.</param>
    public void Add(TextureAnimation animation)
    {
        int number = _animations.Count;
        _animations.Add(animation);

        foreach (ParentTextureArea parent in animation.Areas.Parents)
        {
            foreach (ChildTextureArea frame in parent.Children)
            {
                Rectangle2 area = frame.GetRect();
                Add(_byCell, (GetCell(area.X0), GetCell(area.Y0)), number);

                if (findCopies && parent.Texture is LevelTexture)
                    Add(_byPicture, PictureKey.Of(parent.Texture.Image, area), number);
            }
        }
    }

    /// <summary>
    /// Gets the animations that a face can show, in the order in which they were added. Every animation that has a frame near the corners of the face, or a frame with the same picture, is among them,
    /// but not each of them has one.
    /// </summary>
    /// <param name="first">What the face shows.</param>
    /// <param name="second">What the face shows when it takes the shape of an animation that scrolls. It can be the same.</param>
    /// <returns>The animations, until the next call.</returns>
    public IEnumerable<TextureAnimation> GetCandidates(in TextureRequest first, in TextureRequest second)
    {
        _found.Clear();
        AddCandidates(first);

        if (first.IsForTriangle != second.IsForTriangle)
            AddCandidates(second);

        return _found.Count == 0 ? [] : GetFound();
    }

    private IEnumerable<TextureAnimation> GetFound()
    {
        foreach (int number in _found)
            yield return _animations[number];
    }

    private void AddCandidates(in TextureRequest request)
    {
        TextureArea shown = request.Area;

        // A triangle can still have the fourth corner of a quad, which can lie anywhere and does not count.
        Rectangle2 area = shown.GetRect(request.IsForTriangle);

        // One pixel more than the margin takes up the rounding of the numbers.
        (int fromX, int toX) = (GetCell(area.X0 - margin - 1.0f), GetCell(area.X0 + margin + 1.0f));
        (int fromY, int toY) = (GetCell(area.Y0 - margin - 1.0f), GetCell(area.Y0 + margin + 1.0f));

        // The corner is near one line between two cells at most on each axis.
        AddFound(_byCell, (fromX, fromY));

        if (toX != fromX)
            AddFound(_byCell, (toX, fromY));

        if (toY != fromY)
            AddFound(_byCell, (fromX, toY));

        if (toX != fromX && toY != fromY)
            AddFound(_byCell, (toX, toY));

        // The picture is compared with all corners (see CopiedPicture.FindOffset).
        if (findCopies && _byPicture.Count > 0 && shown.Texture is ImportedGeometryTexture or WadTexture)
            AddFound(_byPicture, PictureKey.Of(shown.Texture.Image, shown.GetRect()));
    }

    private void AddFound<TKey>(Dictionary<TKey, List<int>> numbers, TKey key) where TKey : notnull
    {
        if (!numbers.TryGetValue(key, out List<int>? found))
            return;

        foreach (int number in found)
            _found.Add(number);
    }

    private static void Add<TKey>(Dictionary<TKey, List<int>> numbers, TKey key, int number) where TKey : notnull
    {
        if (!numbers.TryGetValue(key, out List<int>? list))
        {
            list = [];
            numbers.Add(key, list);
        }

        // The numbers only grow.
        if (list.Count == 0 || list[^1] != number)
            list.Add(number);
    }

    private static int GetCell(float coordinate)
        => (int)MathF.Floor(coordinate / CellSize);

    // What two equal pictures have in common and what is read quickly: the size and the pixels at the corners.
    private readonly record struct PictureKey(float Width, float Height, uint TopLeft, uint TopRight, uint BottomRight, uint BottomLeft)
    {
        public static PictureKey Of(ImageC image, Rectangle2 area)
        {
            (int left, int top, int right, int bottom) = ((int)area.X0, (int)area.Y0, (int)area.X1 - 1, (int)area.Y1 - 1);

            return new PictureKey(area.Width, area.Height, Pixel(left, top), Pixel(right, top), Pixel(right, bottom), Pixel(left, bottom));

            uint Pixel(int x, int y)
            {
                ColorC color = image.GetPixel(x, y);
                return (uint)(color.A << 24 | color.R << 16 | color.G << 8 | color.B);
            }
        }
    }
}
