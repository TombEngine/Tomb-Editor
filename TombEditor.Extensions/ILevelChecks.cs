using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The command "Check level": it runs the checks that an extension adds together with those of the program, and tells what they found.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// A check that wants a name for each camera:
/// <code>
/// checks.Add(new LevelCheck("camera-names", "Names of cameras", async run =>
/// {
///     LevelContent? content = await level.ReadAsync(run.CancellationToken);
///
///     return [.. (content?.Objects ?? [])
///         .Where(item => item.Kind == LevelObjectKind.Camera &amp;&amp; item.LuaName is null)
///         .Select(item => new LevelFinding("no-name", MessageKind.Warning, "This camera has no name.") { Place = FindingPlace.Of(item) })];
/// }));
/// </code>
/// </example>
public interface ILevelChecks
{
    /// <summary>
    /// Raised on the UI thread after all checks ran to their end and the list has what they found, also when that is nothing. A run that was stopped raises nothing.
    /// </summary>
    event Func<LevelCheckNotice, Task> Checked;

    /// <summary>Adds a check that runs with "Check level", after those of the program. Call it when the extension starts.</summary>
    /// <param name="check">The check.</param>
    /// <exception cref="ArgumentException">The name is no name of a check, the title is empty, or the extension has a check with this name.</exception>
    void Add(LevelCheck check);

    /// <summary>Reads which checks "Check level" runs: those of the program and then those of all extensions, in the order of a run. An extension that starts later can add more.</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The checks, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    /// <example>
    /// A page that explains each check:
    /// <code>
    /// foreach (LevelCheckInfo check in await checks.ReadChecksAsync() ?? [])
    ///     page.AppendLine($"## {check.Title}\n{check.Description}");
    /// </code>
    /// </example>
    Task<IReadOnlyList<LevelCheckInfo>?> ReadChecksAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads what the last run found: the problems of the program and of all extensions, also those that the user ignores.</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The problems, or <see langword="null"/> when no level is open or it was not checked since it was opened.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<LevelCheckResult?> ReadResultAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs all checks as the command "Check level" does for the user, who sees how far they are and can stop them, and waits for the end.</summary>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>
    /// What was found, or a refusal: <see cref="RefusalKind.Busy"/> while another run, a build or a window of the program goes on, in a check itself and in the work before a build, <see cref="RefusalKind.Changed"/> when the level was changed
    /// meanwhile, <see cref="RefusalKind.Declined"/> when the user stopped the run, and <see cref="RefusalKind.NothingOpen"/> when the level was closed.
    /// </returns>
    /// <exception cref="InvalidOperationException">The program is not ready yet (<see cref="IProgram.Ready"/>).</exception>
    /// <exception cref="OperationCanceledException">The run was canceled with the token.</exception>
    Task<LevelCheckOutcome> RunAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a run of the checks.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record LevelCheckOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets what was found, or <see langword="null"/> when the run was refused or stopped.</summary>
    public LevelCheckResult? Result { get; init; }
}
