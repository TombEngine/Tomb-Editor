#nullable enable

using System.IO;

namespace TombEditor;

/// <summary>
/// Data that the editor copies: objects, sectors or rooms. It writes and reads itself, because the clipboard keeps no objects of other types than a few simple ones:
/// <see cref="ClipboardHelper"/> puts it there as bytes.
/// </summary>
/// <typeparam name="TSelf">The type itself, whose full name is the clipboard format.</typeparam>
public interface IClipboardData<TSelf> where TSelf : class, IClipboardData<TSelf>
{
    /// <summary>Reads what <see cref="Write"/> wrote.</summary>
    /// <param name="reader">The reader of the copied bytes.</param>
    /// <returns>The data.</returns>
    static abstract TSelf Read(BinaryReader reader);

    /// <summary>Writes the data.</summary>
    /// <param name="writer">The writer of the copied bytes.</param>
    void Write(BinaryWriter writer);
}
