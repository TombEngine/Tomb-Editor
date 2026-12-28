using System.Collections.Generic;

namespace WadTool.Extensions;

/// <summary>
/// A wad as it was when the extension read it.
/// </summary>
public sealed record OpenWad
{
    /// <summary>Gets the full path of the file, or <see langword="null"/> when the wad was never saved.</summary>
    public required string? FileName { get; init; }

    /// <summary>Gets the engine that the wad is for: <c>TR1</c> to <c>TR5</c> or <c>TombEngine</c>. A later version of WadTool can have more of them.</summary>
    public required string Engine { get; init; }

    /// <summary>Gets the revision that was read, to compare with <see cref="IOpenWads.GetRevision"/>.</summary>
    public required long Revision { get; init; }

    /// <summary>Gets whether the wad has changes that its file does not hold.</summary>
    public required bool HasUnsavedChanges { get; init; }

    /// <summary>Gets the objects: the moveables, then the statics, then the sprite sequences, each by their numbers.</summary>
    public required IReadOnlyList<WadObject> Objects { get; init; }
}
