using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>Gives checks to the list of the problems of a level (<see cref="ILevelProblemList"/>) and runs them. Each registered source adds its own to a run.</summary>
public interface ILevelCheckSource
{
    /// <summary>Gets the checks, in their order. The list asks for them when a run begins, so a source can get more of them.</summary>
    IReadOnlyList<LevelCheckEntry> Checks { get; }

    /// <summary>Starts one check of the level. The list calls it for one check after the other, and drops what the check finds when the level changed meanwhile.</summary>
    /// <param name="check">One of <see cref="Checks"/>.</param>
    /// <param name="progress">Hears from time to time how far the check is, in the language of the user, on any thread.</param>
    /// <param name="cancellationToken">Stops the check. The list does not wait until it has stopped, so the next run can begin before that.</param>
    /// <returns>What the check found. What it throws becomes a warning in the list, unless the level changed meanwhile.</returns>
    /// <remarks>It returns at once and works in the background, where the user can change the level at any time. The list ignores what a check finds or throws after that.</remarks>
    Task<IReadOnlyList<LevelFinding>> RunAsync(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken);
}

/// <summary>A check in the list of the checks.</summary>
/// <param name="Id">The id, unique among all checks, which the findings have (<see cref="LevelFinding.Check"/>).</param>
/// <param name="Name">The name, a few words for a list to choose from.</param>
/// <param name="Description">What the check looks for, or <see langword="null"/>.</param>
public sealed record LevelCheckEntry(string Id, FindingText Name, FindingText? Description)
{
    /// <summary>Gets the id of the extension that has the check, or <see langword="null"/> for one of the program.</summary>
    public string? Extension { get; init; }
}
