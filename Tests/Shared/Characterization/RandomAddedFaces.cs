using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TestSupport;

/// <summary>Makes added faces for the faces of sectors: a grid with random offsets, colors and textures. The same seed gives the same ones on every machine.</summary>
public sealed class RandomAddedFaces(int seed)
{
    /// <summary>The id of the extension that the faces belong to.</summary>
    public const string Extension = "test.faces";

    private const int Parts = 4;
    private const int Step = AddedFaceCorner.PlaceSize / Parts;

    private readonly Random _random = new(seed);

    // Its own numbers, so that the faces do not depend on it.
    private readonly Random _own = new(~seed);

    /// <summary>Adds faces to every face of a sector that can have some with its present shape, also to walls that it does not have.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="textures">The textures that the added faces can have.</param>
    public void Fill(Sector sector, IReadOnlyList<Texture> textures)
    {
        foreach (SectorFace face in Enum.GetValues<SectorFace>())
        {
            if (!AddedFaceTarget.IsValid(face, null))
                continue;

            DiagonalSplit split = face == SectorFace.Floor ? sector.Floor.DiagonalSplit : face == SectorFace.Ceiling ? sector.Ceiling.DiagonalSplit : DiagonalSplit.None;

            if (split == DiagonalSplit.None)
            {
                sector.Looks.AddFaces(Create(new AddedFaceTarget(face), textures));
                continue;
            }

            foreach (SurfaceHalf half in Enum.GetValues<SurfaceHalf>())
                sector.Looks.AddFaces(Create(new AddedFaceTarget(face, half), textures, split));
        }
    }

    /// <summary>Makes a group of added faces.</summary>
    /// <param name="target">The face that it belongs to.</param>
    /// <param name="textures">The textures that the added faces can have, or none for faces that show what the face of the sector shows.</param>
    /// <param name="split">The diagonal of the surface, when the group belongs to a half.</param>
    /// <returns>The group.</returns>
    public AddedFaceGroup Create(AddedFaceTarget target, IReadOnlyList<Texture> textures, DiagonalSplit split = DiagonalSplit.None)
    {
        ImmutableArray<AddedFaceCorner> corners = [.. from up in Enumerable.Range(0, Parts + 1) from along in Enumerable.Range(0, Parts + 1) select CreateCorner(along * Step, up * Step)];
        var faces = new List<AddedFacePolygon>();

        for (int row = 0; row < Parts; row++)
        {
            for (int column = 0; column < Parts; column++)
            {
                var lower = (ushort)(row * (Parts + 1) + column);
                var upper = (ushort)(lower + Parts + 1);
                AddedFacePolygon square = target.Face == SectorFace.Ceiling ? new(lower, (ushort)(lower + 1), (ushort)(upper + 1), upper) : new(upper, (ushort)(upper + 1), (ushort)(lower + 1), lower);

                if (target.Half is not { } half)
                {
                    faces.Add(square);
                    continue;
                }

                for (int first = 0; first < 4; first++)
                {
                    var triangle = new AddedFacePolygon(square[first], square[(first + 1) % 4], square[(first + 2) % 4]);

                    if (Enumerable.Range(0, 3).All(number => IsInHalf(split, half, corners[triangle[number]])))
                        faces.Add(triangle);
                }
            }
        }

        if (target.Half is { } corner)
            corners = [.. corners.Select(place => IsInHalf(split, corner, place) ? place : place with { Along = Diagonal(split, place.Along), Up = place.Along })];

        ImmutableArray<TextureArea> own = textures.Count == 0 ? [] : [.. faces.Select(_ => CreateTexture(textures))];

        return new AddedFaceGroup(Extension, target, corners, [.. faces], own)
        {
            ExtensionName = "Test",
            CoversFace = _random.Next(2) == 0,
            IsLitByRoom = _random.Next(4) != 0,
            IsSmooth = _random.Next(3) != 0,
            Name = _own.Next(2) == 0 ? string.Empty : "Set " + _own.Next(3),
            Data = _own.Next(2) == 0 ? null : new AddedFaceData(_own.Next(9), [.. Enumerable.Range(0, _own.Next(20)).Select(_ => (byte)_own.Next(256))]),
            Turn = new RectTransformation { MirrorX = _own.Next(3) == 0, QuadrantRotation = _own.Next(4) }
        };
    }

    // The corner between the edges of the main half is the one that the diagonal is named after.
    private static bool IsInHalf(DiagonalSplit split, SurfaceHalf half, AddedFaceCorner corner)
    {
        const int size = AddedFaceCorner.PlaceSize;

        int inMain = split switch
        {
            DiagonalSplit.XnZp => corner.Up - corner.Along,
            DiagonalSplit.XpZn => corner.Along - corner.Up,
            DiagonalSplit.XpZp => corner.Along + corner.Up - size,
            _ => size - corner.Along - corner.Up
        };

        return half == SurfaceHalf.Main ? inMain >= 0 : inMain <= 0;
    }

    // A place on the diagonal for a corner of the grid that no face of the half uses.
    private static ushort Diagonal(DiagonalSplit split, ushort up)
        => split is DiagonalSplit.XnZp or DiagonalSplit.XpZn ? up : (ushort)(AddedFaceCorner.PlaceSize - up);

    private AddedFaceCorner CreateCorner(int along, int up)
    {
        bool isOnFace = _random.Next(3) == 0;

        return new AddedFaceCorner((ushort)along, (ushort)up)
        {
            OffsetX = isOnFace ? (short)0 : (short)_random.Next(-60, 61),
            OffsetY = isOnFace ? (short)0 : (short)_random.Next(-60, 61),
            OffsetZ = isOnFace ? (short)0 : (short)_random.Next(-60, 61),
            Color = _random.Next(3) == 0 ? new Vector3(_random.Next(1, 9), _random.Next(1, 9), _random.Next(1, 9)) / 8.0f : Vector3.One
        };
    }

    private TextureArea CreateTexture(IReadOnlyList<Texture> textures)
    {
        if (_random.Next(2) == 0)
            return TextureArea.None;

        Vector2 start = new Vector2(_random.Next(4), _random.Next(4)) * 32.0f;

        return new TextureArea
        {
            Texture = textures[_random.Next(textures.Count)],
            TexCoord0 = start,
            TexCoord1 = start + new Vector2(32.0f, 0.0f),
            TexCoord2 = start + new Vector2(32.0f, 32.0f),
            TexCoord3 = start + new Vector2(0.0f, 32.0f),
            BlendMode = _random.Next(3) == 0 ? BlendMode.Additive : BlendMode.Normal,
            DoubleSided = _random.Next(3) == 0
        };
    }
}
