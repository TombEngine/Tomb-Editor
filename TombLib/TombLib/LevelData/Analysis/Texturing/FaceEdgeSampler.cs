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
        => Read(edge, first, firstUvs, second, secondUvs)?.Join;

    /// <summary>
    /// Reads both faces along their shared edge, so a change of one face can be measured again without reading the other one (<see cref="EdgeReading.JoinWith"/>).
    /// </summary>
    /// <param name="edge">The shared edge.</param>
    /// <param name="first">The face of <see cref="SharedEdge.First"/>.</param>
    /// <param name="firstUvs">The texture coordinates to read the first face with.</param>
    /// <param name="second">The face of <see cref="SharedEdge.Second"/>.</param>
    /// <param name="secondUvs">The texture coordinates to read the second face with.</param>
    /// <returns>The reading, or <see langword="null"/> when a face has no texture area along the edge.</returns>
    public static EdgeReading? Read(SharedEdge edge, TexturedFace first, IReadOnlyList<Vector2> firstUvs, TexturedFace second, IReadOnlyList<Vector2> secondUvs)
    {
        if (Locate(edge, first, edge.First, firstUvs) is not { } firstLine || Locate(edge, second, edge.Second, secondUvs) is not { } secondLine)
            return null;

        int count = SampleCount(firstLine.Texels, secondLine.Texels);

        return new EdgeReading(edge, new EdgeSide(first, firstUvs, firstLine.Texels, firstLine.Read(count)), new EdgeSide(second, secondUvs, secondLine.Texels, secondLine.Read(count)), count);
    }

    // Where the shared stretch lies in the texture of a face: the texture coordinates at its ends and the direction into the face. The map of a triangle is affine, so the
    // coordinates run evenly along the edge and the step into the face is the same at every point of it.
    private static PixelLine? Locate(SharedEdge edge, TexturedFace face, FaceEdge faceEdge, IReadOnlyList<Vector2> uvs)
    {
        Vector3 inward = SharedEdgeFinder.Inward(face, faceEdge);

        if (inward == Vector3.Zero || FaceMap.Create(face.Corners, uvs, faceEdge.Triangle) is not { } map)
            return null;

        Vector2 start = map.UvAt(edge.Start);
        Vector2 end = map.UvAt(edge.End);
        Vector2 step = map.UvAt(edge.Start + inward) - start;

        return new PixelLine(face.Texture.Image, start, end, step.LengthSquared() < 1e-12f ? null : Vector2.Normalize(step), Vector2.Distance(start, end));
    }

    // One sample per texel of the face that shows more of them along the edge, within limits.
    private static int SampleCount(float firstTexels, float secondTexels)
        => Math.Clamp((int)MathF.Ceiling(Math.Max(firstTexels, secondTexels)), MinSamples, MaxSamples);

    // The pixels of a face along a stretch of an edge: the edge pixel of a sample lies half a texel inside the face and the inner pixel one texel further. A face whose texture
    // does not change across the edge has no step into it and no pixels.
    private readonly record struct PixelLine(ImageC Image, Vector2 Start, Vector2 End, Vector2? Step, float Texels)
    {
        // The edge pixel and the inner pixel of one of the samples, which are spread evenly over the stretch.
        public (ColorC Edge, ColorC Inner) PixelsAt(int sample, int count)
        {
            Vector2 step = Step ?? Vector2.Zero;
            Vector2 uv = Vector2.Lerp(Start, End, (sample + 0.5f) / count);

            return (PixelAt(uv + step * 0.5f), PixelAt(uv + step * 1.5f));
        }

        public EdgeStrip? Read(int count)
        {
            if (Step is null)
                return null;

            var edgePixels = new ColorC[count];
            var innerPixels = new ColorC[count];

            for (int i = 0; i < count; i++)
                (edgePixels[i], innerPixels[i]) = PixelsAt(i, count);

            return new EdgeStrip(edgePixels, innerPixels);
        }

        private ColorC PixelAt(Vector2 uv)
            => Image.GetPixel((int)MathF.Floor(uv.X), (int)MathF.Floor(uv.Y));
    }

    // One face of a reading: the texture coordinates it was read with, the texels that the stretch spans on it, and its pixels.
    internal sealed record EdgeSide(TexturedFace Face, IReadOnlyList<Vector2> Uvs, float Texels, EdgeStrip? Strip);

    /// <summary>
    /// The pixels that the two faces of a shared edge show along it, as they were read, and how they join.
    /// </summary>
    internal sealed class EdgeReading
    {
        private readonly SharedEdge _edge;
        private readonly EdgeSide _first;
        private readonly EdgeSide _second;
        private readonly int _count;

        /// <summary>
        /// Initializes a new instance of the <see cref="EdgeReading"/> class.
        /// </summary>
        /// <param name="edge">The shared edge.</param>
        /// <param name="first">The face of <see cref="SharedEdge.First"/> as it was read.</param>
        /// <param name="second">The face of <see cref="SharedEdge.Second"/> as it was read.</param>
        /// <param name="count">The samples along the edge.</param>
        public EdgeReading(SharedEdge edge, EdgeSide first, EdgeSide second, int count)
        {
            _edge = edge;
            _first = first;
            _second = second;
            _count = count;
            Join = first.Strip is { } firstStrip && second.Strip is { } secondStrip ? firstStrip.Join(secondStrip) : null;
        }

        /// <summary>Gets how the faces join, or <see langword="null"/> when a face has no pixels along the edge or too few are opaque to compare.</summary>
        public EdgeJoin? Join { get; }

        /// <summary>
        /// Measures the join again with other texture coordinates for one of the faces; the other face is not read again. The pixels of the changed face are read one by one, and
        /// the reading stops once the mean jump is sure to be above <paramref name="giveUpAbove"/>.
        /// </summary>
        /// <param name="changeFirst">Whether the first face changes; otherwise the second one does.</param>
        /// <param name="uvs">The texture coordinates of the face that changes.</param>
        /// <param name="giveUpAbove">The largest mean jump that is of use, from 0 to 255.</param>
        /// <returns>The join, or <see langword="null"/> when the jump is above <paramref name="giveUpAbove"/>, or the face has no pixels along the edge or too few opaque ones.</returns>
        public EdgeJoin? JoinWith(bool changeFirst, IReadOnlyList<Vector2> uvs, double giveUpAbove = double.PositiveInfinity)
        {
            (EdgeSide changed, FaceEdge faceEdge, EdgeSide kept) = changeFirst ? (_first, _edge.First, _second) : (_second, _edge.Second, _first);

            if (kept.Strip is not { } keptStrip || Locate(_edge, changed.Face, faceEdge, uvs) is not { Step: not null } line)
                return null;

            // A change that shows another number of texels along the edge is read again with another number of samples on both faces.
            if (SampleCount(line.Texels, kept.Texels) != _count)
            {
                EdgeJoin? join = changeFirst ? FaceEdgeSampler.Join(_edge, _first.Face, uvs, _second.Face, _second.Uvs) : FaceEdgeSampler.Join(_edge, _first.Face, _first.Uvs, _second.Face, uvs);

                return join?.Difference <= giveUpAbove ? join : null;
            }

            var sum = new EdgeStrip.JoinSum();

            for (int i = 0; i < _count; i++)
            {
                (ColorC edge, ColorC inner) = line.PixelsAt(i, _count);

                sum.Add(edge, inner, keptStrip.Edge[i], keptStrip.Inner[i]);

                if (sum.IsSurelyAbove(giveUpAbove, _count))
                    return null;
            }

            return sum.ToJoin(_count) is { } result && result.Difference <= giveUpAbove ? result : null;
        }
    }
}
