#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The texture areas of a level that belong together, such as those of all rooms or the frames of one animation, gathered in as few parent areas as possible.</summary>
/// <param name="rules">When two textures and two corners count as the same.</param>
internal sealed class TextureAreaCollection(TexInfoLookupRules rules)
{
    private readonly ParentAreaIndex _parents = new(rules);

    /// <summary>Gets the parent areas.</summary>
    public IReadOnlyList<ParentTextureArea> Parents
        => _parents.All;

    /// <summary>Finds the first area that shows exactly what a face asks for. This changes nothing; call <see cref="ParentTextureArea.Use"/> when the face takes the area.</summary>
    /// <param name="request">What the face asks for.</param>
    /// <returns>The area, or <see langword="null"/> when there is none.</returns>
    public TextureMatch? Find(in TextureRequest request)
    {
        Span<Vector2> corners = stackalloc Vector2[request.IsForTriangle ? 3 : 4];
        CopyCorners(request.Area, corners);

        foreach (ParentTextureArea parent in _parents.GetAreasAt(request.Area.Texture, ParentTextureArea.GetCorner(corners)))
        {
            if (parent.Destination != request.Destination)
                continue;

            if (FindIn(parent, parent.GetChildrenAt(corners), request, corners, 0.0f, false) is { } match)
                return match;
        }

        return null;
    }

    /// <summary>Finds the first area that shows about what a face asks for. This changes nothing.</summary>
    /// <param name="request">What the face asks for.</param>
    /// <param name="margin">How far apart the corners may be, in pixels.</param>
    /// <param name="anyBlendMode">Whether the area may have another blend mode.</param>
    /// <param name="findCopies">Whether the area may be in a level texture that shows the same picture as the texture of an object (see <see cref="CopiedPicture"/>).</param>
    /// <returns>The area, or <see langword="null"/> when there is none.</returns>
    public TextureMatch? FindNear(in TextureRequest request, float margin, bool anyBlendMode, bool findCopies)
    {
        Span<Vector2> corners = stackalloc Vector2[request.IsForTriangle ? 3 : 4];

        foreach (ParentTextureArea parent in _parents.All)
        {
            Vector2 offset = Vector2.Zero;

            if (parent.Destination != request.Destination || !rules.IsSameTexture(request.Area.Texture, parent.Texture))
            {
                if (!findCopies || CopiedPicture.FindOffset(request.Area, parent) is not { } found)
                    continue;

                offset = found;
            }

            CopyCorners(request.Area, corners);

            foreach (ref Vector2 corner in corners)
                corner += offset;

            if (FindIn(parent, parent.Children, request, corners, margin, anyBlendMode) is { } match)
                return match;
        }

        return null;
    }

    /// <summary>Adds the area that a face asks for. Its first corner becomes the top left one, so that faces which show it turned share it.</summary>
    /// <param name="request">What the face asks for, which <see cref="Find"/> did not find.</param>
    /// <returns>The new area, without a texture info.</returns>
    public TextureMatch Add(in TextureRequest request)
    {
        (ParentTextureArea parent, ChildTextureArea child) = Add(request.Area.GetCanonicalTexture(request.IsForTriangle), request.Destination, request.IsForTriangle);

        Span<Vector2> corners = stackalloc Vector2[child.AbsCoord.Length];
        CopyCorners(request.Area, corners);

        return new TextureMatch(parent, child, (byte)rules.FindRotation(child.AbsCoord, corners, 0.0f));
    }

    /// <summary>Adds an area to a parent area that holds it, or as a new parent area, which takes in the ones that it holds.</summary>
    /// <param name="area">The area. It is not compared with the ones that are there.</param>
    /// <param name="destination">The group of pages that the area goes to.</param>
    /// <param name="isForTriangle">Whether the area is a triangle.</param>
    /// <param name="maxJoinedSize">The largest side to which a parent area may grow for an area that only overlaps it, in pixels; zero when it has to hold the area.</param>
    /// <returns>The area with its parent.</returns>
    public (ParentTextureArea Parent, ChildTextureArea Child) Add(TextureArea area, TextureDestination destination, bool isForTriangle, int maxJoinedSize = 0)
    {
        Rectangle2 bounds = area.GetRect();

        IReadOnlyList<ParentTextureArea> sameTexture = _parents.GetAreas(area.Texture);

        foreach (ParentTextureArea parent in sameTexture)
        {
            if (parent.Destination != destination || !ParentTextureAreaBounds.CanTake(parent.Area, bounds, maxJoinedSize))
                continue;

            ChildTextureArea added = parent.AddChild(area, isForTriangle);
            _parents.AddCorner(parent, ParentTextureArea.GetCorner(added.AbsCoord));
            return (parent, added);
        }

        Rectangle2 roundedBounds = bounds.Round();
        ParentTextureArea[] held = [.. sameTexture.Where(parent => parent.Destination == destination && roundedBounds.Contains(parent.Area))];

        var newParent = new ParentTextureArea(area, destination);
        ChildTextureArea child = newParent.AddChild(area, isForTriangle);

        foreach (ParentTextureArea parent in held)
        {
            _parents.Remove(parent);
            newParent.TakeIn(parent, rules.TakesInBackwards);
        }

        _parents.Add(newParent);

        return (newParent, child);
    }

    /// <summary>Adds a parent area as it is.</summary>
    /// <param name="parent">The parent area.</param>
    public void Add(ParentTextureArea parent)
        => _parents.Add(parent);

    private TextureMatch? FindIn(ParentTextureArea parent, IReadOnlyList<ChildTextureArea> children, in TextureRequest request, ReadOnlySpan<Vector2> corners, float margin, bool anyBlendMode)
    {
        // An index loop, because this runs for every face and every parent area.
        for (int i = 0; i < children.Count; i++)
        {
            ChildTextureArea child = children[i];

            if (child.IsForTriangle != request.IsForTriangle || (!anyBlendMode && child.BlendMode != request.Area.BlendMode))
                continue;

            int rotation = rules.FindRotation(child.AbsCoord, corners, margin);

            if (rotation != TexInfoLookupRules.NoMatch)
                return new TextureMatch(parent, child, (byte)rotation);
        }

        return null;
    }

    private static void CopyCorners(TextureArea area, Span<Vector2> corners)
    {
        for (int i = 0; i < corners.Length; i++)
            corners[i] = area.GetTexCoord(i);
    }
}
