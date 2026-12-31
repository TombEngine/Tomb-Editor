#nullable enable

using System;
using System.Numerics;

namespace TombLib.Imaging;

/// <summary>
/// Resizes images of four bytes per pixel with straight alpha in the last byte (<see cref="Utils.ImageC"/> holds blue, green, red, alpha), on the
/// bytes as they are stored: the colors are not converted to linear light.
/// </summary>
/// <remarks>
/// <para>
/// The colors are weighted by their alpha, so a transparent pixel adds nothing to the color of its neighbors. The filter runs over the rows first and
/// over the columns after that, in managed code.
/// </para>
/// <para>
/// The result feeds texture atlases and pixel comparisons, so every byte is the same on every processor. The order of the additions, the fused
/// multiplications and the rounding are therefore part of the result: another order moves a value that lies exactly between two bytes.
/// </para>
/// </remarks>
public static class ImageResampler
{
    private const int BytesPerPixel = 4;

    // Rows from this width on scale to and from the range of zero to one with other roundings than shorter ones; see Unpack and Pack.
    private const int WideRow = 256;

    // A sample position this close to a whole number counts as that number.
    private const double PositionTolerance = 1e-8;

    /// <summary>Resizes an image. An image that already has the size is copied unchanged.</summary>
    /// <param name="source">The rows of the image; the span starts at its first pixel.</param>
    /// <param name="sourceStride">The distance between two rows of the source, in bytes.</param>
    /// <param name="sourceWidth">The width of the image in pixels.</param>
    /// <param name="sourceHeight">The height of the image in pixels.</param>
    /// <param name="destination">Receives the resized image without space between the rows.</param>
    /// <param name="width">The new width in pixels.</param>
    /// <param name="height">The new height in pixels.</param>
    /// <param name="filter">The filter that weights the source pixels.</param>
    public static void Resize(ReadOnlySpan<byte> source, int sourceStride, int sourceWidth, int sourceHeight,
        Span<byte> destination, int width, int height, ResampleFilter filter)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        int sourceRowBytes = sourceWidth * BytesPerPixel;
        int rowBytes = width * BytesPerPixel;

        if (width == sourceWidth && height == sourceHeight)
        {
            for (int y = 0; y < height; y++)
                source.Slice(y * sourceStride, rowBytes).CopyTo(destination[(y * rowBytes)..]);

            return;
        }

        Kernel[] horizontal = BuildKernels(sourceWidth, width, filter);
        Kernel[] vertical = BuildKernels(sourceHeight, height, filter);
        int bandHeight = 0;

        foreach (Kernel kernel in vertical)
            bandHeight = Math.Max(bandHeight, kernel.Weights.Length);

        // Only the rows that one output row reads are kept: the filtered row y is in the slot y % bandHeight of each column.
        var band = new Vector4[width * bandHeight];
        var sourceRow = new Vector4[sourceWidth];
        var samples = new Vector4[bandHeight];
        var row = new Vector4[width];
        int nextRow = 0;

        for (int y = 0; y < height; y++)
        {
            Kernel kernel = vertical[y];
            int end = kernel.Start + kernel.Weights.Length;

            for (; nextRow < end; nextRow++)
            {
                Unpack(source.Slice(nextRow * sourceStride, sourceRowBytes), sourceRow);
                int slot = nextRow % bandHeight;

                for (int x = 0; x < width; x++)
                    band[x * bandHeight + slot] = Convolve(sourceRow.AsSpan(horizontal[x].Start), horizontal[x].Weights);
            }

            int first = kernel.Start % bandHeight;

            for (int x = 0; x < width; x++)
            {
                ReadOnlySpan<Vector4> column = band.AsSpan(x * bandHeight, bandHeight);
                column[first..].CopyTo(samples);
                column[..first].CopyTo(samples.AsSpan(bandHeight - first));
                row[x] = Convolve(samples, kernel.Weights);
            }

            Pack(row, destination.Slice(y * rowBytes, rowBytes));
        }
    }

    private static Kernel[] BuildKernels(int sourceLength, int length, ResampleFilter filter)
    {
        double ratio = (double)sourceLength / length;
        double scale = Math.Max(ratio, 1.0);
        double radius = Ceiling(scale * (filter == ResampleFilter.Box ? 0.5 : 2.0));
        var kernels = new Kernel[length];

        for (int i = 0; i < length; i++)
        {
            double center = (i + 0.5) * ratio - 0.5;
            int start = Math.Max((int)Ceiling(center - radius), 0);
            int end = Math.Min((int)Floor(center + radius), sourceLength - 1);
            var values = new double[end - start + 1];
            double sum = 0.0;

            for (int j = 0; j < values.Length; j++)
            {
                values[j] = GetWeight((float)((start + j - center) / scale), filter);
                sum += values[j];
            }

            kernels[i] = new Kernel(start, Array.ConvertAll(values, value => (float)(value / sum)));
        }

        return kernels;
    }

    private static float GetWeight(float distance, ResampleFilter filter)
    {
        if (filter == ResampleFilter.Box)
            return distance is > -0.5f and <= 0.5f ? 1.0f : 0.0f;

        // The cubic convolution of Keys with the parameter -0.5.
        distance = MathF.Abs(distance);

        if (distance <= 1.0f)
            return (1.5f * distance - 2.5f) * distance * distance + 1.0f;

        return distance < 2.0f ? ((-0.5f * distance + 2.5f) * distance - 4.0f) * distance + 2.0f : 0.0f;
    }

    private static double Ceiling(double value)
        => Math.Abs(value - Math.Round(value)) < PositionTolerance ? Math.Round(value) : Math.Ceiling(value);

    private static double Floor(double value)
        => Math.Abs(value - Math.Round(value)) < PositionTolerance ? Math.Round(value) : Math.Floor(value);

    // Four running sums, each over every fourth sample, are added up in pairs at the end.
    private static Vector4 Convolve(ReadOnlySpan<Vector4> samples, ReadOnlySpan<float> weights)
    {
        Vector4 sum0 = Vector4.Zero;
        Vector4 sum1 = Vector4.Zero;
        Vector4 sum2 = Vector4.Zero;
        Vector4 sum3 = Vector4.Zero;
        int i = 0;

        for (; i + 4 <= weights.Length; i += 4)
        {
            sum0 = MultiplyAdd(samples[i], weights[i], sum0);
            sum1 = MultiplyAdd(samples[i + 1], weights[i + 1], sum1);
            sum2 = MultiplyAdd(samples[i + 2], weights[i + 2], sum2);
            sum3 = MultiplyAdd(samples[i + 3], weights[i + 3], sum3);
        }

        sum0 += sum2;
        sum1 += sum3;

        if (i + 2 <= weights.Length)
        {
            sum0 = MultiplyAdd(samples[i], weights[i], sum0);
            sum1 = MultiplyAdd(samples[i + 1], weights[i + 1], sum1);
            i += 2;
        }

        Vector4 sum = sum0 + sum1;
        return i < weights.Length ? MultiplyAdd(samples[i], weights[i], sum) : sum;
    }

    // The fused form gives the same bits whether or not the processor has an instruction for it.
    private static Vector4 MultiplyAdd(Vector4 sample, float weight, Vector4 sum)
        => Vector4.FusedMultiplyAdd(sample, new Vector4(weight), sum);

    private static void Unpack(ReadOnlySpan<byte> pixels, Span<Vector4> row)
    {
        for (int x = 0; x < row.Length; x++)
        {
            ReadOnlySpan<byte> pixel = pixels.Slice(x * BytesPerPixel, BytesPerPixel);
            var value = new Vector4(pixel[0], pixel[1], pixel[2], pixel[3]);

            // A wide row is multiplied by the rounded reciprocal, but for its last pixel.
            value = row.Length < WideRow || x == row.Length - 1 ? value / 255.0f : value * (1.0f / 255.0f);

            float alpha = value.W;
            value *= alpha;
            value.W = alpha;
            row[x] = value;
        }
    }

    private static void Pack(ReadOnlySpan<Vector4> row, Span<byte> pixels)
    {
        // A wide row rounds a half to the even byte in every whole group of eight pixels. All other pixels round it up.
        int roundedToEven = row.Length < WideRow ? 0 : row.Length & ~7;

        for (int x = 0; x < row.Length; x++)
        {
            Vector4 value = row[x];
            float alpha = value.W;

            if (alpha != 0.0f)
            {
                value /= alpha;
                value.W = alpha;
            }

            value *= 255.0f;
            value = x < roundedToEven ? Vector4.Round(value, MidpointRounding.ToEven) : value + new Vector4(0.5f);
            value = Vector4.Clamp(value, Vector4.Zero, new Vector4(255.0f));

            Span<byte> pixel = pixels.Slice(x * BytesPerPixel, BytesPerPixel);
            pixel[0] = (byte)value.X;
            pixel[1] = (byte)value.Y;
            pixel[2] = (byte)value.Z;
            pixel[3] = (byte)value.W;
        }
    }

    // The weights of the source pixels from Start on that make one pixel of the result.
    private readonly record struct Kernel(int Start, float[] Weights);
}
