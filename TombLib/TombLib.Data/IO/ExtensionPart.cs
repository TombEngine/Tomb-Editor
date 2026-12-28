#nullable enable

using System;
using System.Collections.Generic;

namespace TombLib.IO;

/// <summary>
/// What one extension keeps in a level file or a wad file.
/// </summary>
/// <param name="Id">The id of the extension, for which case does not count.</param>
/// <param name="Name">The name that the user sees, so that it is known where the extension is not installed.</param>
/// <param name="Version">The version of the content, which the extension chooses.</param>
/// <param name="Content">The bytes, which only the extension understands.</param>
public sealed record ExtensionPart(string Id, string Name, int Version, ReadOnlyMemory<byte> Content)
{
    /// <summary>Gets the rooms that the content names by their place in this list. A wad has none.</summary>
    public IReadOnlyList<ExtensionReference> Rooms { get; init; } = [];

    /// <summary>Gets the objects that the content names by their place in this list. A wad has none.</summary>
    public IReadOnlyList<ExtensionReference> Objects { get; init; } = [];
}
