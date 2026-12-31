#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Tells which animation a face shows. A face shows an animation when its corners are about those of a frame, whole or as one of its triangles, mirrored or not. So the frames of each set are prepared in
/// all these shapes. Only the shapes that a face shows go into the level: the first such face makes a copy with texture infos, and the next ones find that copy.
/// </summary>
/// <param name="rules">When two textures and two corners count as the same.</param>
/// <param name="maxJoinedSize">The largest side of the area to which overlapping frames may join, in pixels.</param>
/// <param name="levelSets">The animated texture sets of the level, whose frames a face of a room can also show in part.</param>
/// <param name="counter">Numbers the texture infos.</param>
/// <param name="findCopies">Whether an object that carries a copy of a frame in its own texture shows the animation too.</param>
internal sealed class TextureAnimations(TexInfoLookupRules rules, int maxJoinedSize, IReadOnlyList<AnimatedTextureSet> levelSets, TexInfoCounter counter, bool findCopies = false)
{
    // How far apart the corners of a face and of a frame may be, in pixels.
    private const float LookupMargin = 5.0f;

    private readonly AnimationIndex _prepared = new(LookupMargin, findCopies);
    private readonly List<TextureAnimation> _shown = [];
    private readonly AnimatedPartIndex _shownParts = new();

    // The animations in the list above that show whole frames.
    private readonly AnimationIndex _shownWhole = new(LookupMargin, findCopies);

    /// <summary>
    /// Gets a value that says whether a triangle with a texture that scrolls becomes a quad with two equal corners. The classic engines need that, because they scroll the texture of a whole quad only.
    /// </summary>
    public bool ScrollTrianglesAsQuads { get; init; }

    /// <summary>Gets the animations that the faces show, in the order in which they were found.</summary>
    public IReadOnlyList<TextureAnimation> Shown
        => _shown;

    /// <summary>Prepares animated texture sets, so that faces can show them.</summary>
    /// <param name="sets">The sets.</param>
    /// <param name="destination">The group of pages of the faces that can show them.</param>
    public void Prepare(IEnumerable<AnimatedTextureSet> sets, TextureDestination destination)
    {
        foreach (AnimatedTextureSet set in sets)
        {
            foreach (AnimatedTextureVariations.Variation variation in AnimatedTextureVariations.Of(set))
            {
                // The frames that scroll start at the top left corner. The others keep their corners, since an animator can turn them.
                IEnumerable<TextureArea> frames = set.IsUvRotate
                    ? variation.Frames.Select(frame => frame.GetCanonicalTexture(variation.IsForTriangle))
                    : variation.Frames;

                TextureAnimation animation = CreateAnimation(set, false);
                animation.AddFrames(frames, destination, variation.IsForTriangle, maxJoinedSize);
                _prepared.Add(animation);
            }
        }
    }

    /// <summary>Gets the texture info of the frame that a face shows. The first face that shows an animation brings it into the level.</summary>
    /// <param name="request">What the face asks for.</param>
    /// <returns>The texture info, or <see langword="null"/> when the face shows no animation.</returns>
    public FaceTexture? Find(TextureRequest request)
    {
        // An animated texture never goes to the top of a page.
        request = request with { TopmostAndUnpadded = false };

        TextureRequest quadRequest = request;
        byte firstCorner = 0;

        if (ScrollTrianglesAsQuads && request.IsForTriangle)
        {
            (TextureArea quad, firstCorner) = GetQuadAround(request.Area);
            quadRequest = request with { Area = quad, IsForTriangle = false };
        }

        foreach (TextureAnimation animation in _shownWhole.GetCandidates(request, quadRequest))
        {
            if (FindFrame(animation, animation.Origin.IsUvRotate ? quadRequest : request, false) is { } frame)
                return frame with { FirstQuadCorner = firstCorner };
        }

        foreach (TextureAnimation animation in _prepared.GetCandidates(request, quadRequest))
        {
            TextureRequest shapedRequest = animation.Origin.IsUvRotate ? quadRequest : request;

            if (FindFrame(animation, shapedRequest, true) is not null)
            {
                FaceTexture shown = FindFrame(Show(animation, request), shapedRequest, false)
                    ?? throw new InvalidOperationException("The frame of an animation is not in the copy of the animation.");

                return shown with { FirstQuadCorner = firstCorner };
            }
        }

        return FindPart(request);
    }

    // Adds the fourth corner to a triangle. The corners of the quad have to go around it, so the triangle starts at the corner before its right angle, wherever the texture was turned to.
    private static (TextureArea Quad, byte FirstCorner) GetQuadAround(TextureArea triangle)
    {
        TextureArea quad = triangle.RestoreQuadWithRotation();

        for (byte first = 1; first < 3; first++)
        {
            Vector2 rightAngle = triangle.GetTexCoord((first + 1) % 3);
            Vector2 before = triangle.GetTexCoord(first);
            Vector2 behind = triangle.GetTexCoord((first + 2) % 3);

            if (rightAngle + quad.TexCoord3 == before + behind)
            {
                (quad.TexCoord0, quad.TexCoord1, quad.TexCoord2) = (before, rightAngle, behind);
                return (quad, first);
            }
        }

        return (quad, 0);
    }

    private FaceTexture? FindFrame(TextureAnimation animation, in TextureRequest request, bool anyBlendMode)
    {
        if (animation.Areas.FindNear(request, LookupMargin, anyBlendMode, findCopies) is not { } match)
            return null;

        match.Parent.Use(request);
        return GetTexture(match, animation);
    }

    // The group texturing tools spread a frame over several faces, so a face can show a part of a frame. The same part of every frame makes an animation of its own.
    private FaceTexture? FindPart(in TextureRequest request)
    {
        if (request.Destination != TextureDestination.RoomOrAggressive || AnimatedTexturePart.Find(levelSets, request.Area, request.IsForTriangle, LookupMargin) is not { } part)
            return null;

        // With the corners as the face has them, because the match tells how it is turned against the part.
        TextureRequest partRequest = request with { Area = request.Area with { Texture = part.Shown.Texture } };

        foreach (TextureAnimation shown in _shownParts.FindNear(part, request.IsForTriangle))
        {
            if (FindIn(shown) is { } existing)
                return existing;
        }

        TextureAnimation animation = CreateAnimation(part.Origin, true);
        animation.AddFrames(part.CutFrames(request.IsForTriangle), request.Destination, request.IsForTriangle, maxJoinedSize);

        TextureAnimation copy = Show(animation, partRequest);
        _shownParts.Add(copy);

        return FindIn(copy) ?? throw new InvalidOperationException("The part of an animation frame is not in the animation made from it.");

        FaceTexture? FindIn(TextureAnimation parts)
            => parts.Areas.FindNear(partRequest, AnimatedTexturePart.LookupMargin, false, false) is { } match ? GetTexture(match, parts) : null;
    }

    // Copies an animation into the level, with the blend mode and the pages of the face that shows it.
    private TextureAnimation Show(TextureAnimation animation, in TextureRequest request)
    {
        TextureAnimation copy = CreateAnimation(animation.Origin, animation.ShowsPart);

        foreach (ParentTextureArea parent in animation.Areas.Parents)
        {
            var parentCopy = new ParentTextureArea(parent.Area, parent.Texture, request.Destination) { IsScrolled = animation.Origin.IsUvRotate };

            foreach (ChildTextureArea frame in parent.Children)
                parentCopy.AddChild(frame.CopyWith(request.Area.BlendMode));

            copy.Areas.Add(parentCopy);
        }

        foreach (ChildTextureArea frame in copy.Frames)
            frame.TexInfoIndex = counter.Take();

        _shown.Add(copy);

        if (!copy.ShowsPart)
            _shownWhole.Add(copy);

        return copy;
    }

    private FaceTexture GetTexture(in TextureMatch match, TextureAnimation animation)
        => new(match.Child.TexInfoIndex, match.Rotation) { Animated = true, ConvertToQuad = ScrollTrianglesAsQuads && animation.Origin.IsUvRotate };

    private TextureAnimation CreateAnimation(AnimatedTextureSet origin, bool showsPart)
        => new(origin, new TextureAreaCollection(rules), showsPart);
}
