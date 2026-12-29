using System.Collections.Generic;
using System.Collections.Immutable;
using TombLib.LevelData;

namespace TombEditor.LevelProblems;

/// <summary>The messages that are ignored in the level and in some of its rooms, by their ids with their notes (<see cref="TombLib.LevelData.Analysis.Checks.IgnoredFindings"/>).</summary>
/// <param name="Level">Those of the whole level.</param>
/// <param name="Rooms">Those of the rooms that a change is about.</param>
public sealed record IgnoredFindingsState(ImmutableSortedDictionary<string, string> Level, IReadOnlyDictionary<Room, ImmutableSortedDictionary<string, string>> Rooms);
