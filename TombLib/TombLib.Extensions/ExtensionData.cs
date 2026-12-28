using System;
using System.Text;

namespace TombLib.Extensions;

/// <summary>
/// What an extension keeps in a file of the user, such as a level or a wad. The program stores the bytes and does not look into them. Two of them are equal when their version and their bytes are.
/// </summary>
/// <param name="Version">
/// The version of the bytes. The extension chooses it and raises it when it writes them in another way. The file can come from a newer version of the extension, so one that finds a higher number than it knows
/// leaves the data alone.
/// </param>
/// <param name="Bytes">The bytes. They must not change after they were given to the program.</param>
/// <remarks>
/// The user can have worked with the file while the extension was not there, and the data does not follow such work. So an extension checks that what the data names still exists.
/// </remarks>
/// <example>
/// Settings as text:
/// <code>
/// ExtensionData data = ExtensionData.FromText(1, JsonSerializer.Serialize(settings));
/// Settings? settings = data.Version == 1 ? JsonSerializer.Deserialize&lt;Settings&gt;(data.ReadText()) : null;
/// </code>
/// </example>
public sealed record ExtensionData(int Version, ReadOnlyMemory<byte> Bytes)
{
    /// <summary>Makes data of a text.</summary>
    /// <param name="version">The version.</param>
    /// <param name="text">The text, which is stored as UTF-8.</param>
    /// <returns>The data.</returns>
    public static ExtensionData FromText(int version, string text)
        => new(version, Encoding.UTF8.GetBytes(text));

    /// <summary>Reads the bytes as a text.</summary>
    /// <returns>The text that was given to <see cref="FromText"/>.</returns>
    public string ReadText()
        => Encoding.UTF8.GetString(Bytes.Span);

    /// <inheritdoc />
    public bool Equals(ExtensionData? other)
        => other is not null && Version == other.Version && Bytes.Span.SequenceEqual(other.Bytes.Span);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();

        hash.Add(Version);
        hash.AddBytes(Bytes.Span);

        return hash.ToHashCode();
    }
}
