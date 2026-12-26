#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// Counts the compiles that the commands of an agent ran since the program started, and keeps the log of the last one for <c>level.compile-log</c>, also after another level was opened.
/// </summary>
public sealed class CompileHistory
{
    /// <summary>Gets the last compile, or <see langword="null"/> before the first one.</summary>
    public Compile? Last { get; private set; }

    /// <summary>Adds a compile, which becomes the last one.</summary>
    /// <param name="outcome">How the compile ended.</param>
    /// <param name="entries">The log of the compile.</param>
    /// <returns>The number of the compile: the first one of the program run is 1.</returns>
    public int Add(CompileOutcome outcome, IReadOnlyList<CompileLogEntry> entries)
    {
        Last = new Compile((Last?.Number ?? 0) + 1, outcome, entries);

        return Last.Number;
    }

    /// <summary>A compile.</summary>
    /// <param name="Number">The number of the compile.</param>
    /// <param name="Outcome">How the compile ended.</param>
    /// <param name="Entries">The log of the compile.</param>
    public sealed record Compile(int Number, CompileOutcome Outcome, IReadOnlyList<CompileLogEntry> Entries);
}
