using System;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>Checks the destination region and source byte range before a native texture upload.</summary>
public static class TextureUpload
{
    /// <summary>Size of one uncompressed texel in the transfer buffer.</summary>
    public static int BytesPerPixel(Format format) => format switch
    {
        Format.R8G8B8A8_UNorm or Format.R8G8B8A8_UNorm_SRgb or Format.B8G8R8A8_UNorm
            or Format.R8G8B8A8_UInt or Format.R32_UInt or Format.R32_Float
            or Format.R16G16_UNorm or Format.R16G16_Float
            or Format.D24_UNorm_S8_UInt or Format.D32_Float => 4,
        Format.R16G16B16A16_Float or Format.R16G16B16A16_UNorm or Format.R32G32_Float => 8,
        Format.R32G32B32_Float => 12,
        Format.R32G32B32A32_Float => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "BytesPerPixel undefined"),
    };

    /// <summary>Returns the number of pixel bytes per row, excluding padding.</summary>
    public static int Validate(int textureWidth, int textureHeight, int mipLevels, int arrayLayers, int samples, int bytesPerPixel,
        int subresource, int x, int y, int width, int height, int rowPitchBytes, ReadOnlySpan<byte> data)
    {
        if (samples != 1)
            throw new NotSupportedException("Pixel uploads require a single-sample texture.");

        ArgumentOutOfRangeException.ThrowIfNegative(subresource);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(subresource, arrayLayers * mipLevels);
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        int mip = subresource % mipLevels;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, Math.Max(1, textureWidth >> mip) - x);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, Math.Max(1, textureHeight >> mip) - y);

        int rowBytes = checked(width * bytesPerPixel);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowPitchBytes, rowBytes);

        if (data.Length < checked((height - 1) * rowPitchBytes + rowBytes))
            throw new ArgumentException("The pixel data does not cover the requested region.", nameof(data));

        return rowBytes;
    }
}
