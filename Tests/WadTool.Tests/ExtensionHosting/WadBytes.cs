using System.Collections.Generic;
using System.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The file of a wad, in memory.
/// </summary>
internal static class WadBytes
{
    /// <summary>Saves a wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <returns>The bytes that its file would have.</returns>
    public static byte[] Save(Wad2 wad)
    {
        using var stream = new MemoryStream();
        Wad2Writer.SaveToStream(wad, stream);

        return stream.ToArray();
    }

    /// <summary>Loads a wad.</summary>
    /// <param name="bytes">The bytes of its file.</param>
    /// <returns>The wad.</returns>
    public static Wad2 Load(byte[] bytes)
        => Wad2Loader.LoadFromStream(new MemoryStream(bytes), string.Empty);
}
