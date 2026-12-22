#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.Imaging;

/// <summary>Writes images as files of one format.</summary>
public interface IImageEncoder
{
    /// <summary>Gets the file extensions of the format, without the period and in lower case.</summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>Encodes an image.</summary>
    /// <param name="image">The image.</param>
    /// <returns>The complete content of the file.</returns>
    byte[] Encode(ImageC image);
}
