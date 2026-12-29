using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// What an extension keeps in the file of a level. Two of them are equal when everything in them is.
/// </summary>
/// <param name="Data">The version and the bytes.</param>
public sealed record OwnLevelData(ExtensionData Data)
{
    /// <summary>Gets the rooms that <see cref="ChangeOwnData.Rooms"/> named, in the same order and with the ids that they have now. One that is not in the level any more is <see langword="null"/>.</summary>
    public IReadOnlyList<RoomId?> Rooms { get; init; } = [];

    /// <summary>Gets the objects that <see cref="ChangeOwnData.Objects"/> named, in the same order and with the ids that they have now. One that is not in the level any more is <see langword="null"/>.</summary>
    public IReadOnlyList<ObjectId?> Objects { get; init; } = [];

    /// <inheritdoc />
    public bool Equals(OwnLevelData? other)
        => other is not null && Data == other.Data && Rooms.SequenceEqual(other.Rooms) && Objects.SequenceEqual(other.Objects);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Data, Rooms.Count, Objects.Count);
}
