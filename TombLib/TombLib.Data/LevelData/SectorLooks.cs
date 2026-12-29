#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// What the faces of a sector show: their textures and the faces that extensions added to them, and how these are copied, turned, mirrored and compared. A face that the shape of the sector does
/// not have at the moment keeps both, so a wall that comes back shows them again.
/// </summary>
/// <remarks>
/// The order in which the textures were set is the order of the faces in a compiled level and in a project file, so nothing sorts them. A texture that is replaced keeps its place, and a new one
/// fills the place that became free last, or comes behind all others when no place is free. The turns depend on this too: the steps that they are made of and the order of the steps count.
/// </remarks>
public sealed class SectorLooks
{
    private readonly Dictionary<SectorFace, TextureArea> _faceTextures = [];

    private ImmutableArray<AddedFaceGroup> _addedFaces = [];

    /// <summary>Gets the textures of the faces that have one, in their order.</summary>
    public IReadOnlyDictionary<SectorFace, TextureArea> Textures => _faceTextures;

    /// <summary>Gets the faces that extensions added, one group for each extension, face and name, in the order in which they came.</summary>
    public ImmutableArray<AddedFaceGroup> AddedFaces => _addedFaces;

    /// <summary>Gets the texture of a face.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The texture, or <see cref="TextureArea.None"/>.</returns>
    public TextureArea GetTexture(SectorFace face)
        => _faceTextures.GetValueOrDefault(face);

    /// <summary>Gives a face a texture. A texture without an area becomes the invisible one.</summary>
    /// <param name="face">The face.</param>
    /// <param name="texture">The texture, or <see cref="TextureArea.None"/> to take the texture of the face away.</param>
    /// <returns><see langword="false"/> when the face has the texture already; taking a texture away always gives <see langword="true"/>.</returns>
    public bool SetTexture(SectorFace face, TextureArea texture)
    {
        if (texture == TextureArea.None)
        {
            _faceTextures.Remove(face);
            return true;
        }

        if (texture.TextureIsDegenerate)
            texture = TextureArea.Invisible;

        if (_faceTextures.TryGetValue(face, out TextureArea current) && current == texture)
            return false;

        _faceTextures[face] = texture;
        return true;
    }

    /// <summary>Adds a group of faces, in the place of the one that the extension has under the same name on the same face.</summary>
    /// <param name="group">The group.</param>
    public void AddFaces(AddedFaceGroup group)
    {
        for (int i = 0; i < _addedFaces.Length; i++)
        {
            if (group.Replaces(_addedFaces[i]))
            {
                _addedFaces = _addedFaces.SetItem(i, group);
                return;
            }
        }

        _addedFaces = _addedFaces.Add(group);
    }

    /// <summary>Removes groups of added faces.</summary>
    /// <param name="isRemoved">Tells whether a group goes.</param>
    public void RemoveAddedFaces(Predicate<AddedFaceGroup> isRemoved)
        => _addedFaces = _addedFaces.RemoveAll(isRemoved);

    /// <summary>Gives the added faces other textures (<see cref="AddedFaceGroup.WithTextures"/>).</summary>
    /// <param name="change">Gets the new texture for a texture that an added face has of its own.</param>
    /// <returns>The number of faces that have another texture now.</returns>
    public int ChangeAddedTextures(Func<TextureArea, TextureArea> change)
    {
        int count = 0;

        for (int i = 0; i < _addedFaces.Length; i++)
        {
            AddedFaceGroup changed = _addedFaces[i].WithTextures(change);

            if (ReferenceEquals(changed, _addedFaces[i]))
                continue;

            for (int face = 0; face < changed.Faces.Length; face++)
                count += changed.GetTexture(face) == _addedFaces[i].GetTexture(face) ? 0 : 1;

            _addedFaces = _addedFaces.SetItem(i, changed);
        }

        return count;
    }

    /// <summary>Makes a face show what it shows in another sector, which can be nothing, with the faces that are added to it.</summary>
    /// <param name="face">The face.</param>
    /// <param name="source">The looks of the other sector.</param>
    public void CopyFace(SectorFace face, SectorLooks source)
    {
        SetTexture(face, source.GetTexture(face));

        if (!_addedFaces.IsEmpty || !source._addedFaces.IsEmpty)
            _addedFaces = [.. _addedFaces.Where(group => group.Target.Face != face), .. source._addedFaces.Where(group => group.Target.Face == face)];
    }

    /// <summary>Makes these looks the same as others, with the same order.</summary>
    /// <param name="source">The looks to copy.</param>
    public void CopyFrom(SectorLooks source)
    {
        _faceTextures.Clear();
        _faceTextures.EnsureCapacity(source._faceTextures.Count);

        foreach (KeyValuePair<SectorFace, TextureArea> entry in source._faceTextures)
            _faceTextures.Add(entry.Key, entry.Value);

        _addedFaces = source._addedFaces;
    }

    /// <summary>
    /// Makes every face show what it shows in another sector, except that a face whose texture there is not available keeps its own. Unlike after <see cref="CopyFrom"/>, the faces that had a
    /// texture keep their places in the order. The added faces are those of the other sector; one whose own texture is not available shows what the face of the sector shows.
    /// </summary>
    /// <param name="source">The looks of the other sector. A face without a texture there loses its own.</param>
    /// <param name="available">The textures that the faces may use, which are those of the level. The invisible texture is always available.</param>
    public void TakeOver(SectorLooks source, IEnumerable<Texture> available)
    {
        foreach (SectorFace face in source._faceTextures.Keys.Union(_faceTextures.Keys))
        {
            TextureArea texture = source.GetTexture(face);

            // A face without a texture can still have an area (TextureAreaRemap), which an undo has to bring back.
            if (texture.TextureIsInvisible || available.Contains(texture.Texture))
                SetTexture(face, texture);
        }

        _addedFaces = source._addedFaces;

        if (!_addedFaces.IsEmpty)
            ChangeAddedTextures(texture => available.Contains(texture.Texture) ? texture : TextureArea.None);
    }

    /// <summary>Tells whether the faces show the same as in another sector, with the added ones. The order of the textures does not count.</summary>
    /// <param name="other">The looks of the other sector.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    public bool IsSameAs(SectorLooks other)
    {
        return _faceTextures.Count == other._faceTextures.Count &&
            _faceTextures.All(entry => other._faceTextures.TryGetValue(entry.Key, out TextureArea texture) && texture == entry.Value) &&
            _addedFaces.AsSpan().SequenceEqual(other._addedFaces.AsSpan());
    }

    /// <summary>Turns and mirrors what the floor or the ceiling shows, with the walls below the floor or above the ceiling.</summary>
    /// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
    /// <param name="isFloor">Whether to turn the floor instead of the ceiling.</param>
    /// <param name="extraSplitCount">The number of extra splits of the floor or the ceiling.</param>
    /// <param name="oldCut">Whether the surface was cut along X = Z before the change, or <see langword="null"/> when it was drawn as one quad.</param>
    /// <param name="hasDiagonalSplit">Whether the surface has a diagonal split.</param>
    /// <param name="oldShapeOf">Gets the shape that a face had before the change. A mirror needs it for walls with a texture.</param>
    /// <exception cref="ArgumentNullException">A wall with a texture is mirrored without <paramref name="oldShapeOf"/>.</exception>
    public void TransformSurface(RectTransformation transformation, bool isFloor, int extraSplitCount, bool? oldCut, bool hasDiagonalSplit, Func<SectorFace, FaceShape>? oldShapeOf)
    {
        if (transformation.MirrorX)
        {
            foreach (SectorFace face in _faceTextures.Keys.Where(face => isFloor ? face.IsFloorWall() : face.IsCeilingWall()).ToList())
                MirrorWall(face, oldShapeOf);
        }

        TransformWalls(transformation, isFloor ? SectorFaceExtensions.GetQaFace : SectorFaceExtensions.GetWsFace);

        for (int i = 0; i < extraSplitCount; i++)
        {
            int split = i;
            TransformWalls(transformation, direction => isFloor ? SectorFaceExtensions.GetExtraFloorSplitFace(direction, split) : SectorFaceExtensions.GetExtraCeilingSplitFace(direction, split));
        }

        SectorFace first = isFloor ? SectorFace.Floor : SectorFace.Ceiling;
        SectorFace second = isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;

        if (oldCut is { } isCutAlongXEqualsZ)
            TransformTriangles(transformation, first, second, isCutAlongXEqualsZ, hasDiagonalSplit);
        else if (_faceTextures.TryGetValue(first, out TextureArea texture))
            _faceTextures[first] = texture.Transform(transformation * new RectTransformation { QuadrantRotation = 2 });

        TransformAddedFaces(transformation, isFloor ? static face => face.IsFloor() || face.IsFloorWall() : static face => face.IsCeiling() || face.IsCeilingWall());
    }

    /// <summary>Turns and mirrors what the walls between the floor and the ceiling show.</summary>
    /// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
    /// <param name="oldShapeOf">Gets the shape that a face had before the change. A mirror needs it for walls with a texture.</param>
    /// <exception cref="ArgumentNullException">A wall with a texture is mirrored without <paramref name="oldShapeOf"/>.</exception>
    public void TransformMiddleWalls(RectTransformation transformation, Func<SectorFace, FaceShape>? oldShapeOf)
    {
        if (transformation.MirrorX)
        {
            MirrorWall(SectorFace.Wall_PositiveX_Middle, oldShapeOf);
            MirrorWall(SectorFace.Wall_PositiveZ_Middle, oldShapeOf);
            MirrorWall(SectorFace.Wall_NegativeX_Middle, oldShapeOf);
            MirrorWall(SectorFace.Wall_NegativeZ_Middle, oldShapeOf);
            MirrorWall(SectorFace.Wall_Diagonal_Middle, oldShapeOf);
        }

        TransformWalls(transformation, SectorFaceExtensions.GetMiddleFace);
        TransformAddedFaces(transformation, SectorFaceExtensions.IsMiddleWall);
    }

    private void TransformAddedFaces(RectTransformation transformation, Predicate<SectorFace> isTransformed)
    {
        if (!_addedFaces.IsEmpty)
            _addedFaces = [.. _addedFaces.Select(group => isTransformed(group.Target.Face) ? group.Transform(transformation) : group)];
    }

    // The two triangles change places where a mirror or a turn moves them into the place of the other one. The faces of a diagonal split name its halves and not a side of the cut, so they change
    // back.
    private void TransformTriangles(RectTransformation transformation, SectorFace first, SectorFace second, bool isCutAlongXEqualsZ, bool hasDiagonalSplit)
    {
        if (transformation.MirrorX)
        {
            _faceTextures.TrySwap(first, second);
            MirrorTriangle(first);
            MirrorTriangle(second);

            if (hasDiagonalSplit)
                _faceTextures.TrySwap(first, second);

            isCutAlongXEqualsZ = !isCutAlongXEqualsZ;
        }

        for (int i = 0; i < transformation.QuadrantRotation; i++)
        {
            if (!isCutAlongXEqualsZ)
                _faceTextures.TrySwap(first, second);

            if (hasDiagonalSplit)
                _faceTextures.TrySwap(first, second);

            isCutAlongXEqualsZ = !isCutAlongXEqualsZ;
        }
    }

    private void MirrorTriangle(SectorFace face)
    {
        if (!_faceTextures.TryGetValue(face, out TextureArea texture))
            return;

        Swap.Do(ref texture.TexCoord0, ref texture.TexCoord2);
        _faceTextures[face] = texture;
    }

    private void MirrorWall(SectorFace face, Func<SectorFace, FaceShape>? oldShapeOf)
    {
        if (!_faceTextures.TryGetValue(face, out TextureArea texture))
            return;

        if (oldShapeOf is null)
            throw new ArgumentNullException(nameof(oldShapeOf), "Mirroring a sector with wall textures needs the old shapes of its faces.");

        switch (oldShapeOf(face))
        {
            case FaceShape.Triangle:
                Swap.Do(ref texture.TexCoord0, ref texture.TexCoord1);

                // A triangle shows three corners, but a texture from when the wall was a square still has its fourth. With two of the others swapped, the four would cross and have no area,
                // and a texture without an area becomes the invisible one as soon as it is set again.
                texture.TexCoord3 = texture.TexCoord2;
                break;

            case FaceShape.Quad:
                Swap.Do(ref texture.TexCoord0, ref texture.TexCoord3);
                Swap.Do(ref texture.TexCoord1, ref texture.TexCoord2);
                break;
        }

        _faceTextures[face] = texture;
    }

    // Moves the textures of the walls of one kind from side to side.
    private void TransformWalls(RectTransformation transformation, Func<Direction, SectorFace> getWall)
    {
        SectorFace positiveX = getWall(Direction.PositiveX);
        SectorFace positiveZ = getWall(Direction.PositiveZ);
        SectorFace negativeX = getWall(Direction.NegativeX);
        SectorFace negativeZ = getWall(Direction.NegativeZ);

        if (transformation.MirrorX)
            _faceTextures.TrySwap(positiveX, negativeX);

        for (int i = 0; i < transformation.QuadrantRotation; i++)
        {
            bool hasTexture = _faceTextures.TryGetValue(positiveX, out TextureArea texture);

            _faceTextures.TrySwap(positiveX, negativeZ);
            _faceTextures.TrySwap(negativeZ, negativeX);
            _faceTextures.TrySwap(negativeX, positiveZ);

            if (hasTexture)
                _faceTextures[positiveZ] = texture;
        }
    }
}
