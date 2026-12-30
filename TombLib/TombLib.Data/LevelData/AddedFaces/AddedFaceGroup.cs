#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// Faces without collision that an extension added to a face of a sector. The game draws them and collides with the face of the sector as before.
/// </summary>
/// <remarks>
/// A group never changes: a change replaces it, so copies of sectors and steps of the undo history share it. The editor keeps, shows, lights and compiles it without the extension.
/// </remarks>
public sealed class AddedFaceGroup : IEquatable<AddedFaceGroup>
{
    /// <summary>The largest number of corners of a group.</summary>
    public const int MaxCorners = 4096;

    /// <summary>The largest number of faces of a group.</summary>
    public const int MaxFaces = 4096;

    /// <summary>The largest number of characters that an extension can name a group with. A file can have a longer name, because a later version may allow it.</summary>
    public const int MaxNameLength = 64;

    /// <summary>The largest number of bytes that an extension can keep with a group. A file can have more, because a later version may allow it.</summary>
    public const int MaxDataSize = 64 * 1024;

    /// <summary>Initializes a new instance of the <see cref="AddedFaceGroup"/> class.</summary>
    /// <param name="extension">The id of the extension, for which case does not count.</param>
    /// <param name="target">The face of the sector.</param>
    /// <param name="corners">The corners.</param>
    /// <param name="faces">The triangles and quads between them.</param>
    /// <param name="textures">
    /// The texture of each face, whose coordinates belong to the corners of that face, or <see cref="TextureArea.None"/> for what the face of the sector shows at this place. No textures at all
    /// means that for every face.
    /// </param>
    /// <exception cref="ArgumentException">A value is out of its range.</exception>
    public AddedFaceGroup(string extension, AddedFaceTarget target, ImmutableArray<AddedFaceCorner> corners, ImmutableArray<AddedFacePolygon> faces, ImmutableArray<TextureArea> textures = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);

        ExtensionId = extension;
        Target = target;
        Corners = corners.IsDefault ? [] : corners;
        Faces = faces.IsDefault ? [] : faces;
        Textures = Normalize(textures.IsDefault ? [] : textures, Faces);

        CheckSizes();
        CheckCorners();
        CheckFaces();
        CheckTextures();
    }

    /// <summary>Gets the id of the extension that the group belongs to.</summary>
    public string ExtensionId { get; }

    /// <summary>Gets the name of the extension for the user, who may not have it installed.</summary>
    public string ExtensionName { get; init; } = string.Empty;

    /// <summary>Gets the name by which the extension knows the group among its others on the same face, or nothing when it does not name its groups. Case counts.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the face of the sector.</summary>
    public AddedFaceTarget Target { get; }

    /// <summary>Gets a value indicating whether the group is drawn instead of the face of the sector.</summary>
    public bool CoversFace { get; init; }

    /// <summary>Gets a value indicating whether the lights of the room fall on the faces. Otherwise a corner has just its own color.</summary>
    public bool IsLitByRoom { get; init; } = true;

    /// <summary>Gets a value indicating whether the light goes round over the edges between the faces, also to those of other groups. Otherwise each face is lit as a flat one.</summary>
    public bool IsSmooth { get; init; } = true;

    /// <summary>Gets what the extension keeps with the group, or <see langword="null"/>.</summary>
    public AddedFaceData? Data { get; init; }

    /// <summary>Gets how the sector was mirrored and turned since the extension made the group, all changes taken together. <see cref="Data"/> does not follow the sector, so the extension needs it for the directions in there.</summary>
    public RectTransformation Turn { get; init; }

    /// <summary>Gets the corners.</summary>
    public ImmutableArray<AddedFaceCorner> Corners { get; }

    /// <summary>Gets the triangles and quads.</summary>
    public ImmutableArray<AddedFacePolygon> Faces { get; }

    /// <summary>Gets the texture of each face, or nothing when no face has one of its own.</summary>
    public ImmutableArray<TextureArea> Textures { get; }

    /// <summary>Gets the texture that a face has of its own.</summary>
    /// <param name="face">The number of the face.</param>
    /// <returns>The texture, or <see cref="TextureArea.None"/> for what the face of the sector shows.</returns>
    public TextureArea GetTexture(int face)
        => Textures.IsEmpty ? TextureArea.None : Textures[face];

    /// <summary>Tells whether the group takes the place of another one: a face of a sector has one group of each extension and name.</summary>
    /// <param name="other">The other group.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public bool Replaces(AddedFaceGroup other)
        => Target == other.Target && Name == other.Name && string.Equals(ExtensionId, other.ExtensionId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the group with other textures.</summary>
    /// <param name="change">Gets the new texture for a texture that a face has of its own. <see cref="TextureArea.None"/> makes the face show what the face of the sector shows.</param>
    /// <returns>The new group, or this one when nothing changes.</returns>
    public AddedFaceGroup WithTextures(Func<TextureArea, TextureArea> change)
    {
        ImmutableArray<TextureArea>.Builder? changed = null;

        for (int i = 0; i < Textures.Length; i++)
        {
            if (Textures[i] == TextureArea.None || change(Textures[i]) is var texture && texture == Textures[i])
                continue;

            changed ??= Textures.ToBuilder();
            changed[i] = texture;
        }

        return changed is null ? this : Copy(Target, Corners, Faces, changed.MoveToImmutable(), Turn);
    }

    /// <summary>Turns and mirrors the group with its sector.</summary>
    /// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
    /// <returns>The new group.</returns>
    internal AddedFaceGroup Transform(RectTransformation transformation)
    {
        ImmutableArray<AddedFaceCorner> corners = [.. Convert(Corners, corner => corner.Transform(transformation, Target.IsWall))];
        RectTransformation turn = Combine(Turn, transformation);

        if (!transformation.MirrorX)
            return Copy(Target.Transform(transformation), corners, Faces, Textures, turn);

        ImmutableArray<AddedFacePolygon> faces = [.. Convert(Faces, static face => face.Reverse())];
        ImmutableArray<TextureArea>.Builder textures = Textures.ToBuilder();

        for (int i = 0; i < textures.Count; i++)
        {
            TextureArea texture = textures[i];
            bool isTriangle = Faces[i].CornerCount == 3;

            (texture.TexCoord1, texture.TexCoord2, texture.TexCoord3) = isTriangle
                ? (texture.TexCoord2, texture.TexCoord1, texture.TexCoord1)
                : (texture.TexCoord3, texture.TexCoord2, texture.TexCoord1);

            textures[i] = texture;
        }

        return Copy(Target.Transform(transformation), corners, faces, textures.ToImmutable(), turn);
    }

    /// <inheritdoc/>
    public bool Equals(AddedFaceGroup? other)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is not null && Replaces(other) && ExtensionName == other.ExtensionName &&
            CoversFace == other.CoversFace && IsLitByRoom == other.IsLitByRoom && IsSmooth == other.IsSmooth &&
            Data == other.Data && Turn.MirrorX == other.Turn.MirrorX && Turn.QuadrantRotation == other.Turn.QuadrantRotation &&
            Corners.AsSpan().SequenceEqual(other.Corners.AsSpan()) && Faces.AsSpan().SequenceEqual(other.Faces.AsSpan()) && Textures.AsSpan().SequenceEqual(other.Textures.AsSpan());
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as AddedFaceGroup);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(ExtensionId), Name, Target, Corners.Length, Faces.Length);

    // The last coordinate of a triangle is that of its third corner, as in the textures of sectors. Nothing is kept when no face has a texture.
    private static ImmutableArray<TextureArea> Normalize(ImmutableArray<TextureArea> textures, ImmutableArray<AddedFacePolygon> faces)
    {
        bool hasTexture = false;
        ImmutableArray<TextureArea>.Builder? changed = null;

        for (int i = 0; i < textures.Length; i++)
        {
            TextureArea texture = textures[i];
            hasTexture |= texture != TextureArea.None;

            if (i >= faces.Length || faces[i].CornerCount == 4 || texture.TexCoord3 == texture.TexCoord2)
                continue;

            texture.TexCoord3 = texture.TexCoord2;
            changed ??= textures.ToBuilder();
            changed[i] = texture;
        }

        if (!hasTexture)
            return textures.Length == faces.Length ? [] : textures;

        return changed?.MoveToImmutable() ?? textures;
    }

    private static IEnumerable<T> Convert<T>(ImmutableArray<T> values, Func<T, T> convert)
    {
        foreach (T value in values)
            yield return convert(value);
    }

    // Turns before a mirror go the other way behind it.
    private static RectTransformation Combine(RectTransformation first, RectTransformation second) => new()
    {
        MirrorX = first.MirrorX != second.MirrorX,
        QuadrantRotation = second.QuadrantRotation + (second.MirrorX ? -first.QuadrantRotation : first.QuadrantRotation)
    };

    private AddedFaceGroup Copy(AddedFaceTarget target, ImmutableArray<AddedFaceCorner> corners, ImmutableArray<AddedFacePolygon> faces, ImmutableArray<TextureArea> textures, RectTransformation turn)
        => new(ExtensionId, target, corners, faces, textures)
        {
            ExtensionName = ExtensionName,
            Name = Name,
            CoversFace = CoversFace,
            IsLitByRoom = IsLitByRoom,
            IsSmooth = IsSmooth,
            Data = Data,
            Turn = turn
        };

    private void CheckSizes()
    {
        if (Corners.Length > MaxCorners || Faces.Length > MaxFaces)
            throw new ArgumentException($"A group can have {MaxCorners} corners and {MaxFaces} faces, and this one has {Corners.Length} and {Faces.Length}.");

        if (!Textures.IsEmpty && Textures.Length != Faces.Length)
            throw new ArgumentException($"There are {Textures.Length} textures for {Faces.Length} faces.");
    }

    private void CheckCorners()
    {
        foreach (AddedFaceCorner corner in Corners)
        {
            if (corner.Along > AddedFaceCorner.PlaceSize || corner.Up > AddedFaceCorner.PlaceSize)
                throw new ArgumentException($"The place {corner.Along}, {corner.Up} is not on the face.");

            // The other end of a turned or mirrored offset would not fit.
            if (corner.OffsetX == short.MinValue || corner.OffsetY == short.MinValue || corner.OffsetZ == short.MinValue)
                throw new ArgumentException($"An offset cannot be more than {short.MaxValue}.");

            Vector3 color = corner.Color;

            if (!float.IsFinite(color.X + color.Y + color.Z) || color.X < 0.0f || color.Y < 0.0f || color.Z < 0.0f)
                throw new ArgumentException($"The color {color} of a corner is no light.");
        }
    }

    private void CheckFaces()
    {
        foreach (AddedFacePolygon face in Faces)
        {
            for (int i = 0; i < face.CornerCount; i++)
            {
                if (face[i] >= Corners.Length)
                    throw new ArgumentException($"A face has the corner {face[i]}, and there are {Corners.Length}.");

                for (int j = 0; j < i; j++)
                {
                    if (face[j] == face[i])
                        throw new ArgumentException($"A face has the corner {face[i]} twice.");
                }
            }
        }
    }

    private static bool IsFinite(Vector2 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y);

    private void CheckTextures()
    {
        foreach (TextureArea texture in Textures)
        {
            if (texture != TextureArea.None && texture.Texture is not LevelTexture)
                throw new ArgumentException("A face can only have a texture of the level.");

            if (!IsFinite(texture.TexCoord0) || !IsFinite(texture.TexCoord1) || !IsFinite(texture.TexCoord2) || !IsFinite(texture.TexCoord3)
                || !IsFinite(texture.ParentArea.Start) || !IsFinite(texture.ParentArea.End))
            {
                throw new ArgumentException("A texture has a coordinate that is no number.");
            }
        }
    }
}
