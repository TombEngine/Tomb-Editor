using System;

namespace TombLib.Extensions;

/// <summary>
/// A picture. It never changes, so it can be used on any thread and shared, and two pictures with the same pixels are equal.
/// </summary>
/// <example>
/// A white picture:
/// <code>
/// byte[] pixels = new byte[64 * 64 * 4];
/// Array.Fill(pixels, (byte)255);
/// var white = new ExtensionPicture(64, 64, pixels);
/// </code>
/// </example>
public sealed class ExtensionPicture : IEquatable<ExtensionPicture>
{
    private readonly byte[] _pixels;

    /// <summary>Initializes a new instance of the <see cref="ExtensionPicture"/> class.</summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="pixels">Red, green, blue and alpha of each pixel, one byte each, row by row from the top. They are copied.</param>
    /// <exception cref="ArgumentException">The picture is empty, or the pixels are not as many as it needs.</exception>
    public ExtensionPicture(int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (width < 1 || height < 1 || pixels.Length != (long)width * height * 4)
            throw new ArgumentException($"A picture of {width} by {height} pixels cannot have {pixels.Length} bytes.", nameof(pixels));

        (Width, Height) = (width, height);
        _pixels = pixels.ToArray();
    }

    /// <summary>Gets the width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets red, green, blue and alpha of each pixel, one byte each, row by row from the top.</summary>
    public ReadOnlyMemory<byte> Pixels => _pixels;

    /// <inheritdoc />
    public bool Equals(ExtensionPicture? other)
        => other is not null && (ReferenceEquals(this, other) || (Width == other.Width && Height == other.Height && _pixels.AsSpan().SequenceEqual(other._pixels)));

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => Equals(obj as ExtensionPicture);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();

        hash.Add(Width);
        hash.Add(Height);
        hash.AddBytes(_pixels.AsSpan(0, Math.Min(_pixels.Length, 1024)));

        return hash.ToHashCode();
    }
}
