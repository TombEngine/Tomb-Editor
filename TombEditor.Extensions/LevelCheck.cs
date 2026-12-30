using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// A check of the level that an extension adds (<see cref="ILevelChecks.Add"/>).
/// </summary>
/// <remarks>
/// <para>
/// The check runs in the background while the user goes on. It reads the level with <see cref="IOpenLevel"/> and cannot change it. Each read waits a moment for the user interface, so read the sectors and the drawn faces
/// only of the rooms that the check needs. A change of the level stops the run, so everything that a run reads belongs together, and what a stopped check still finds is left out.
/// </para>
/// <para>
/// A check that throws, that finds something with a wrong code or without a text, or that tells no progress for two minutes is listed as failed. The checks after it still run.
/// </para>
/// </remarks>
/// <param name="Name">
/// The name, which no other check of the extension has: up to 64 lower case letters, digits, dots and hyphens. The level keeps it when the user ignores a problem, so do not change it in a later version.
/// </param>
/// <param name="Title">The name for the user, a few words such as <c>Names of doors</c>. The program puts the name of the extension before it.</param>
/// <param name="FindAsync">Looks for the problems. It returns an empty list when there are none.</param>
public sealed record LevelCheck(string Name, string Title, Func<LevelCheckRun, Task<IReadOnlyList<LevelFinding>>> FindAsync)
{
    /// <summary>Gets what the check looks for, in one or two sentences for a tooltip, or <see langword="null"/>.</summary>
    public string? Description { get; init; }
}

/// <summary>
/// One run of a check.
/// </summary>
public sealed class LevelCheckRun
{
    /// <summary>Gets the token that is cancelled when the user stops the run, changes the level or closes it. A check that takes long hands it on or looks at it.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>Gets what shows how far the check is, beside its name. It can be used on any thread.</summary>
    public IProgress<CommandProgress> Progress { get; init; } = new NoProgress();

    private sealed class NoProgress : IProgress<CommandProgress>
    {
        public void Report(CommandProgress value)
        { }
    }
}
