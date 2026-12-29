#nullable enable

using System;
using System.Collections.Immutable;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// The messages of the level checks that the builder of a level does not want to see: the id of each message (<see cref="LevelFinding.Id"/>) with a note that says why, which is empty when there is none.
/// <see cref="LevelSettings.IgnoredFindings"/> holds those of the whole level and <see cref="Room.IgnoredFindings"/> those of one room.
/// </summary>
/// <remarks>The checks still find what is ignored; leaving it out is up to the list that shows the findings.</remarks>
public static class IgnoredFindings
{
    /// <summary>The length that a note has at most when the builder writes it. A file can hold a longer one, which is kept.</summary>
    public const int MaxNoteLength = 200;

    /// <summary>Gets the list without a message, from which every other one is made, so that the ids are always in the same order.</summary>
    public static ImmutableSortedDictionary<string, string> None { get; } = ImmutableSortedDictionary.Create<string, string>(StringComparer.Ordinal);
}
