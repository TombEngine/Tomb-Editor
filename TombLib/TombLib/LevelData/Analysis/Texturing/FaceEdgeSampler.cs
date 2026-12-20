#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Reads the texture pixels that two faces show along the edge they share, from the same points in space, so the pixels of the two faces face each other one to one.
/// </summary>
internal static class FaceEdgeSampler
{
    private const int MinSamples = 4;
    private const int MaxSamples = 64;

    /// <summary>
    /// Measures how the textures of two faces join along their shared edge.
    /// </summary>
    /// <param name="edge">The shared edge.</param>
    /// <param name="first">The face of <see cref="SharedEdge.First"/>.</param>
    /// <param name="firstUvs">The texture coordinates to read the first face with.</param>
    /// <param name="second">The face of <see cref="SharedEdge.Second"/>.</param>
    /// <param name="secondUvs">The texture coordinates to read the second face with.</param>
    /// <returns>The join, or <see langword="null"/> when a face has no texture area along the edge or too few opaque pixels.</returns>
    public static EdgeJoin? Join(SharedEdge edge, TexturedFace first, IReadOnlyList<Vector2> firstUvs, TexturedFace second, IReadOnlyList<Vector2> secondUvs)
    {
        if (FaceMap.Create(first.Corners, firstUvs, edge.First.Triangle) is not { } firstMap
            || FaceMap.Create(second.Corners, secondUvs, edge.Second.Triangle) is not { } secondMap)
        {
            return null;
        }

        float texels = Math.Max(
            Vector2.Distance(firstMap.UvAt(edge.Start), firstMap.UvAt(edge.End)),
            Vector2.Distance(secondMap.UvAt(edge.Start), secondMap.UvAt(edge.End)));
        int count = Math.Clamp((int)MathF.Ceiling(texels), MinSamples, MaxSamples);

        if (Read(edge, first, edge.First, firstMap, count) is not { } firstStrip || Read(edge, second, edge.Second, secondMap, count) is not { } secondStrip)
            return null;

        return firstStrip.Join(secondStrip);
    }

    private static EdgeStrip? Read(SharedEdge edge, TexturedFace face, FaceEdge faceEdge, FaceMap map, int count)
    {
        Vector3 inward = SharedEdgeFinder.Inward(face, faceEdge);

        if (inward == Vector3.Zero)
            return null;

        ImageC image = face.Texture.Image;
        var edgePixels = new ColorC[count];
        var innerPixels = new ColorC[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 point = Vector3.Lerp(edge.Start, edge.End, (i + 0.5f) / count);
            Vector2 uv = map.UvAt(point);
            Vector2 step = map.UvAt(point + inward) - uv;

            if (step.LengthSquared() < 1e-12f)
                return null;

            step = Vector2.Normalize(step);
            edgePixels[i] = PixelAt(image, uv + step * 0.5f);
            innerPixels[i] = PixelAt(image, uv + step * 1.5f);
        }

        return new EdgeStrip(edgePixels, innerPixels);
    }

    private static ColorC PixelAt(ImageC image, Vector2 uv)
        => image.GetPixel((int)MathF.Floor(uv.X), (int)MathF.Floor(uv.Y));
}
