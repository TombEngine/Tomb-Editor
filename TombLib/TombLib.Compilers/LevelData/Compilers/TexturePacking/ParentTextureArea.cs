#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// A rectangle of a texture that goes onto a page as one picture, with the areas in it that the faces show. The areas of faces that lie inside another one join it, so that each pixel is on the pages as
/// seldom as possible.
/// </summary>
internal sealed class ParentTextureArea
{
    private readonly List<ChildTextureArea> _children = [];

    // The children by the whole pixel of their top left corner, since a large picture on a model can have thousands of them.
    private readonly Dictionary<(int X, int Y), List<ChildTextureArea>> _childrenByCorner = [];

    /// <summary>Makes a parent area around the area of a face: the whole pixels that hold it, or the area that a group texturing tool spread over several faces.</summary>
    /// <param name="area">The area of the face.</param>
    /// <param name="destination">The group of pages that the area goes to.</param>
    public ParentTextureArea(TextureArea area, TextureDestination destination)
        : this((area.ParentArea.IsZero ? area.GetRect() : area.ParentArea).Round(), area.Texture, destination)
    {
    }

    /// <summary>Makes a parent area from a rectangle of a texture.</summary>
    /// <param name="area">The rectangle, in whole pixels.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="destination">The group of pages that the area goes to.</param>
    public ParentTextureArea(Rectangle2 area, Texture texture, TextureDestination destination)
    {
        Area = area;
        Texture = texture;
        Destination = destination;
    }

    /// <summary>Gets the texture.</summary>
    public Texture Texture { get; }

    /// <summary>Gets the group of pages that the area goes to.</summary>
    public TextureDestination Destination { get; }

    /// <summary>Gets the rectangle in the texture, in whole pixels.</summary>
    public Rectangle2 Area { get; private set; }

    /// <summary>Gets the areas that the faces show.</summary>
    public IReadOnlyList<ChildTextureArea> Children
        => _children;

    /// <summary>Gets the corners of the children (see <see cref="GetCorner"/>), each one once.</summary>
    public IReadOnlyCollection<(int X, int Y)> Corners
        => _childrenByCorner.Keys;

    /// <summary>Gets or sets the place of the area in the order in which the areas of its collection were added.</summary>
    public int Order { get; set; }

    /// <summary>Gets a value that says whether a face needs the area at the top of its page without a border above it (see <see cref="TextureRequest.TopmostAndUnpadded"/>).</summary>
    public bool TopmostAndUnpadded { get; private set; }

    /// <summary>Gets the blend mode by which the area is sorted onto the pages, which is the one of the last face (see <see cref="TextureRequest.SortingBlendMode"/>).</summary>
    public BlendMode SortingBlendMode { get; private set; }

    /// <summary>Gets a value that says whether the area is a frame of an animation that scrolls.</summary>
    public bool IsScrolled { get; init; }

    /// <summary>Gets or sets the number of the page that holds the area.</summary>
    public int Page { get; set; }

    /// <summary>Gets or sets the top left corner of the area with its border on the page, in pixels.</summary>
    public VectorInt2 PositionInPage { get; set; }

    /// <summary>Gets or sets the border around the area on the page.</summary>
    public PagePadding Padding { get; set; }

    /// <summary>Gets the top left corner of the area itself on the page, in pixels.</summary>
    public VectorInt2 PicturePosition
        => new(PositionInPage.X + Padding.Left, PositionInPage.Y + Padding.Top);

    /// <summary>Gets the size of the area, in pixels.</summary>
    public VectorInt2 Size
        => new((int)Area.Width, (int)Area.Height);

    /// <summary>Gets the strength of the bump map: the one that the level gives the place in the texture, or the first one for a texture with a bump map in a file of its own.</summary>
    public BumpMappingLevel GetBumpLevel()
    {
        if (Texture is not LevelTexture levelTexture)
            return BumpMappingLevel.None;

        // The engine does not use the strength of a bump map that is not drawn from the texture.
        return string.IsNullOrEmpty(levelTexture.BumpPath) ? levelTexture.GetBumpMappingLevelFromTexCoord(Area.GetMid()) ?? BumpMappingLevel.None : BumpMappingLevel.Level1;
    }

    /// <summary>Gets the whole pixel of the top left corner of what a face shows. Children with exactly the same corners have the same one.</summary>
    /// <param name="corners">The corners in the texture.</param>
    public static (int X, int Y) GetCorner(ReadOnlySpan<Vector2> corners)
    {
        Vector2 topLeft = corners[0];

        foreach (Vector2 corner in corners[1..])
            topLeft = Vector2.Min(topLeft, corner);

        // Rounded and not cut off, so that corners a hair apart around zero have the same key.
        return ((int)MathF.Round(topLeft.X), (int)MathF.Round(topLeft.Y));
    }

    /// <summary>Gets the children whose corners can be exactly the given ones, in any order.</summary>
    /// <param name="corners">The corners in the texture.</param>
    public IReadOnlyList<ChildTextureArea> GetChildrenAt(ReadOnlySpan<Vector2> corners)
    {
        if (_childrenByCorner.TryGetValue(GetCorner(corners), out List<ChildTextureArea>? children))
            return children;

        // Not in one expression with the list above: that would make a new empty list for each parent area that a face does not match.
        return [];
    }

    /// <summary>Adds the area of a face and grows around it.</summary>
    /// <param name="area">The area in the same texture.</param>
    /// <param name="isForTriangle">Whether the face is a triangle.</param>
    /// <returns>The new child, without a texture info.</returns>
    public ChildTextureArea AddChild(TextureArea area, bool isForTriangle)
    {
        var child = ChildTextureArea.Of(area, isForTriangle, Area.Start);
        AddChild(child);

        Rectangle2 bounds = area.GetRect();

        if (!Area.Contains(bounds))
            GrowTo(Area.Union(bounds).Round());

        return child;
    }

    /// <summary>Adds a child whose corners already belong to this area.</summary>
    /// <param name="child">The child.</param>
    public void AddChild(ChildTextureArea child)
    {
        _children.Add(child);

        (int X, int Y) key = GetCorner(child.AbsCoord);

        if (!_childrenByCorner.TryGetValue(key, out List<ChildTextureArea>? children))
        {
            children = [];
            _childrenByCorner.Add(key, children);
        }

        children.Add(child);
    }

    /// <summary>Notes what a face that shows this area needs: its place on the page, and the whole area of a group texturing tool.</summary>
    /// <param name="request">What the face asked for.</param>
    public void Use(in TextureRequest request)
    {
        TopmostAndUnpadded |= request.TopmostAndUnpadded;
        SortingBlendMode = request.SortingBlendMode;

        // The area of a face that shows the same picture in another texture lies elsewhere.
        if (request.Area.Texture == Texture && !request.Area.ParentArea.IsZero)
            GrowTo(request.Area.ParentArea);
    }

    /// <summary>Takes in another area of the same texture with all its children, and grows around it.</summary>
    /// <param name="other">The other area, which must not be used afterwards.</param>
    /// <param name="backwards">Whether its children come from the last to the first.</param>
    public void TakeIn(ParentTextureArea other, bool backwards)
    {
        GrowTo(Area.Union(other.Area));
        TakeNeedsOf(other);

        for (int i = 0; i < other._children.Count; i++)
            AddChild(other._children[backwards ? ^(i + 1) : i].RelativeTo(Area.Start));
    }

    /// <summary>Takes over the children of an area that shows the same picture elsewhere, so that both need one place only.</summary>
    /// <param name="other">The other area, which has no children afterwards.</param>
    public void TakeChildrenOfCopy(ParentTextureArea other)
    {
        TakeNeedsOf(other);

        foreach (ChildTextureArea child in other._children)
            AddChild(child.MovedTo(Area.Start));

        other._children.Clear();
        other._childrenByCorner.Clear();
    }

    private void TakeNeedsOf(ParentTextureArea other)
    {
        TopmostAndUnpadded |= other.TopmostAndUnpadded;
        SortingBlendMode = other.SortingBlendMode;
    }

    private void GrowTo(Rectangle2 area)
        => Area = ParentTextureAreaBounds.Grow(Area, area, _children);
}
