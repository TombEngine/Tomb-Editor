#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of added faces, and makes the groups that the sectors get.
/// </summary>
/// <param name="textures">Checks the textures.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class AddedFaceCheck(FaceTextureCheck textures, LevelEditRefusals refusals)
{
    /// <summary>Checks a change. The level does not change.</summary>
    /// <param name="change">The change.</param>
    /// <param name="extension">The extension that it comes from.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector, with the shape that it has after the edit and the added faces that it has before.</param>
    /// <param name="isDrawn">Whether the room draws the face under the name of the change now, and the edit does not shape the sector.</param>
    /// <param name="files">The textures of the level, which all changes of an edit share.</param>
    /// <returns>What to do.</returns>
    /// <exception cref="LevelEditRefusedException">The change is not possible.</exception>
    public AddedFacesPlan Check(ChangeAddedFaces change, ExtensionManifest extension, Room room, Sector sector, bool isDrawn, LevelTextures files)
    {
        IReadOnlyList<AddedFaceTarget> targets = AddedFaceNames.Find(sector, change.Face, isDrawn);
        var plan = new AddedFacesPlan(room, new VectorInt2(change.X, change.Z), change.Face, extension.Id, change.Set, targets, null);

        if (change.Set.Length > AddedFaceGroup.MaxNameLength)
            throw refusals.Create("AddedSetName", AddedFaceGroup.MaxNameLength);

        if (change.Faces is not { } given)
            return plan;

        bool hasHalves = AddedFaceNames.HasHalves(sector, change.Face);

        if (hasHalves && change.Face.Half == SectorCorner.None)
            throw refusals.Create("AddedToHalves");

        // A half that the diagonal does not have, and a half of a flat surface.
        if (targets.Count == 0)
            throw refusals.Create("AddedToWhole");

        AddedFaceTarget target = targets[0];
        AddedFaceGroup? before = sector.Looks.AddedFaces.FirstOrDefault(group => plan.IsMeant(group) && group.Target == target);

        return plan with { Targets = [target], Group = Create(given, extension, change.Set, target, hasHalves ? change.Face.Half : SectorCorner.None, before, files) };
    }

    private AddedFaceGroup Create(AddedFaces given, ExtensionManifest extension, string set, AddedFaceTarget target, SectorCorner half, AddedFaceGroup? before, LevelTextures files)
    {
        if (given.Corners.Count > AddedFaceGroup.MaxCorners || given.Faces.Count > AddedFaceGroup.MaxFaces)
            throw refusals.Create("AddedTooMany", AddedFaceGroup.MaxCorners, AddedFaceGroup.MaxFaces);

        if (given.CoversFace && given.Faces.Count == 0)
            throw refusals.Create("AddedNone");

        if (given.Data is { Bytes.Length: > AddedFaceGroup.MaxDataSize })
            throw refusals.Create("AddedData", AddedFaceGroup.MaxDataSize / 1024);

        ImmutableArray<AddedFaceCorner> corners = [.. given.Corners.Select(corner => Create(corner, half))];
        ImmutableArray<AddedFacePolygon> faces = [.. given.Faces.Select(face => Create(face, corners.Length))];

        return new AddedFaceGroup(extension.Id, target, corners, faces, Create(given.Faces, before, files))
        {
            ExtensionName = extension.Name,
            Name = set,
            CoversFace = given.CoversFace,
            IsLitByRoom = given.IsLitByRoom,
            IsSmooth = given.IsSmooth,
            Data = given.Data is { } data ? new AddedFaceData(data.Version, [.. data.Bytes.Span]) : null,
            Turn = new RectTransformation { MirrorX = given.Turn.IsMirrored, QuadrantRotation = given.Turn.QuarterTurns }
        };
    }

    private AddedFaceCorner Create(AddedCorner corner, SectorCorner half)
    {
        const int Size = AddedFaceCorner.PlaceSize;

        if (corner.Along is < 0 or > Size || corner.Up is < 0 or > Size)
            throw refusals.Create("AddedPlace", Size);

        // A half has the places on the side of its corner, and those of the diagonal.
        bool isOnHalf = half switch
        {
            SectorCorner.NorthWest => corner.Along <= corner.Up,
            SectorCorner.NorthEast => corner.Along + corner.Up >= Size,
            SectorCorner.SouthEast => corner.Along >= corner.Up,
            SectorCorner.SouthWest => corner.Along + corner.Up <= Size,
            _ => true
        };

        if (!isOnHalf)
            throw refusals.Create("AddedPlaceOfHalf");

        if (!IsOffset(corner.OffsetX) || !IsOffset(corner.OffsetY) || !IsOffset(corner.OffsetZ))
            throw refusals.Create("AddedOffset", short.MaxValue);

        // A value that is no number is not above 0 either.
        if (!(corner.Color.X >= 0.0f && corner.Color.Y >= 0.0f && corner.Color.Z >= 0.0f && float.IsFinite(corner.Color.X + corner.Color.Y + corner.Color.Z)))
            throw refusals.Create("AddedColor");

        return new AddedFaceCorner((ushort)corner.Along, (ushort)corner.Up)
        {
            OffsetX = (short)corner.OffsetX,
            OffsetY = (short)corner.OffsetY,
            OffsetZ = (short)corner.OffsetZ,
            Color = corner.Color
        };
    }

    private static bool IsOffset(int value)
        => value is >= -short.MaxValue and <= short.MaxValue;

    private AddedFacePolygon Create(AddedFace face, int cornerCount)
    {
        int[] corners = face.Corner4 is { } fourth ? [face.Corner1, face.Corner2, face.Corner3, fourth] : [face.Corner1, face.Corner2, face.Corner3];

        if (corners.Any(corner => corner < 0 || corner >= cornerCount) || corners.Distinct().Count() != corners.Length)
            throw refusals.Create("AddedCorners", cornerCount);

        return corners.Length == 4
            ? new AddedFacePolygon((ushort)corners[0], (ushort)corners[1], (ushort)corners[2], (ushort)corners[3])
            : new AddedFacePolygon((ushort)corners[0], (ushort)corners[1], (ushort)corners[2]);
    }

    // What the faces show already is not checked, because the picture can have become smaller, or its file can be missing now.
    private ImmutableArray<TextureArea> Create(IReadOnlyList<AddedFace> faces, AddedFaceGroup? before, LevelTextures files)
    {
        if (faces.All(static face => face.Texture is null))
            return [];

        Dictionary<PickedTexture, TextureArea> known = [];

        foreach (TextureArea texture in before?.Textures ?? [])
        {
            if (files.Create(texture) is { } shown)
                known.TryAdd(shown, texture);
        }

        return [.. faces.Select(Find)];

        TextureArea Find(AddedFace face)
        {
            if (face.Texture is not { } texture)
                return TextureArea.None;

            if (texture.File is null)
                throw refusals.Create("AddedInvisible");

            if (face.Corner4 is null)
                texture = texture with { Corner4 = texture.Corner3 };

            if (!known.TryGetValue(texture, out TextureArea found))
                known.Add(texture, found = textures.Find(texture, files));

            return found;
        }
    }
}
