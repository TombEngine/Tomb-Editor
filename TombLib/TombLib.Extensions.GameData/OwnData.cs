using System.Collections.Generic;
using TombLib.Extensions.Hosting;
using TombLib.IO;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Finds and replaces what one extension keeps in a level or a wad. No extension gets to the part of another one.
/// </summary>
public static class OwnData
{
    /// <summary>Gets what an extension keeps.</summary>
    /// <param name="parts">What all extensions keep in the file.</param>
    /// <param name="extension">The extension.</param>
    /// <returns>The data, or <see langword="null"/> when there is none.</returns>
    public static ExtensionData? Get(ExtensionParts parts, ExtensionManifest extension)
        => parts.Find(extension.Id) is { } part ? new ExtensionData(part.Version, part.Content) : null;

    /// <summary>Puts new data in the place of the one that an extension keeps.</summary>
    /// <param name="parts">What all extensions keep in the file.</param>
    /// <param name="extension">The extension.</param>
    /// <param name="data">The data, or <see langword="null"/> to keep nothing any more.</param>
    /// <param name="rooms">The rooms that the data names, or <see langword="null"/> for none.</param>
    /// <param name="objects">The objects that the data names, or <see langword="null"/> for none.</param>
    /// <returns>What all extensions keep then: the same object when nothing changes.</returns>
    public static ExtensionParts Set(ExtensionParts parts, ExtensionManifest extension, ExtensionData? data,
        IReadOnlyList<ExtensionReference>? rooms = null, IReadOnlyList<ExtensionReference>? objects = null)
        => data is null
            ? parts.Without(extension.Id)
            : parts.With(new ExtensionPart(extension.Id, extension.Name, data.Version, data.Bytes) { Rooms = rooms ?? [], Objects = objects ?? [] });
}
