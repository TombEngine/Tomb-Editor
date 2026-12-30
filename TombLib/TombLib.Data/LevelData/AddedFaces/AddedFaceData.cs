#nullable enable

using System;
using System.Collections.Immutable;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// What an extension keeps with a group of added faces, to find it again when it changes the group. Two of them are equal when their version and their bytes are.
/// </summary>
/// <param name="Version">The version of the content, which the extension chooses.</param>
/// <param name="Content">The bytes, which only the extension understands.</param>
public sealed record AddedFaceData(int Version, ImmutableArray<byte> Content)
{
    /// <inheritdoc/>
    public bool Equals(AddedFaceData? other)
        => other is not null && Version == other.Version && Content.AsSpan().SequenceEqual(other.Content.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(Version, Content.Length);
}
