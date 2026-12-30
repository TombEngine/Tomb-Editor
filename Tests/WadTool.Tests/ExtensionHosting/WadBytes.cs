using System;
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
    // The file holds the time of the wad in seconds, which two wads that a test makes one after the other need not share.
    private static readonly DateTime s_time = new(2000, 1, 1);

    /// <summary>Saves a wad. The time in the file is always the same, so that two wads can be compared.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="time">The time in the file, or <see langword="null"/> for the one of all others.</param>
    /// <returns>The bytes that its file would have.</returns>
    public static byte[] Save(Wad2 wad, DateTime? time = null)
    {
        using var stream = new MemoryStream();
        DateTime own = wad.Timestamp;

        wad.Timestamp = time ?? s_time;
        Wad2Writer.SaveToStream(wad, stream);
        wad.Timestamp = own;

        return stream.ToArray();
    }

    /// <summary>Loads a wad.</summary>
    /// <param name="bytes">The bytes of its file.</param>
    /// <returns>The wad.</returns>
    public static Wad2 Load(byte[] bytes)
        => Wad2Loader.LoadFromStream(new MemoryStream(bytes), string.Empty);
}
