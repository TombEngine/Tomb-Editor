using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Builds the open level, tells when it is built, and lets an extension do something before it. A build that starts from a command line or a batch list runs no extensions.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// A command that builds the level and shows its warnings in a list:
/// <code>
/// LevelBuildOutcome outcome = await builds.BuildAsync(cancellationToken: run.CancellationToken);
///
/// if (outcome.End == BuildEnd.Done)
///     Show(outcome.Messages.Where(message => message.Kind == MessageKind.Warning));
/// </code>
/// </example>
public interface ILevelBuilds
{
    /// <summary>
    /// Raised on the UI thread after the editor built the open level, before the game starts with it. The build waits for the handlers until the user ends it. A build that failed or was cancelled raises nothing.
    /// </summary>
    /// <remarks>
    /// The window of the build is still open, so the level cannot be changed and no command of the program can run. <see cref="Ended"/> comes when that is possible again.
    /// </remarks>
    event Func<BuiltLevel, Task> Finished;

    /// <summary>
    /// Raised on the UI thread after a build of the user or of an extension ended in any way and its window is closed. Nothing waits for the handlers, and the game may have started. A build that did not begin raises nothing.
    /// </summary>
    event Func<LevelBuildOutcome, Task> Ended;

    /// <summary>
    /// Builds the level, as the command <c>BuildLevel</c> does it for the user: with the same questions, the same undo step for settings that the build fills in, and a window that shows the log and keeps the level from being
    /// changed. The window closes by itself when the level was built. When the build failed, the user closes it after reading why, and only then the task ends.
    /// </summary>
    /// <param name="progress">Gets the lines of the log while they come, in the background. A <see cref="Progress{T}"/> that was made on the UI thread brings them there.</param>
    /// <param name="cancellationToken">Ends the build. The user can end it too.</param>
    /// <returns>How the build ended. It is refused while another command or window of the program is open, so also while a level is being built.</returns>
    /// <exception cref="InvalidOperationException">The program is not ready yet (<see cref="IProgram.Ready"/>).</exception>
    Task<LevelBuildOutcome> BuildAsync(IProgress<LevelBuildMessage>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds the level like <see cref="BuildAsync(IProgress{LevelBuildMessage}, CancellationToken)"/>, in the way that the extension names.
    /// </summary>
    /// <param name="options">How to build it.</param>
    /// <param name="progress">Gets the lines of the log while they come, in the background.</param>
    /// <param name="cancellationToken">Ends the build. The user can end it too.</param>
    /// <returns>How the build ended, with the reason and the log of one that failed.</returns>
    /// <exception cref="InvalidOperationException">The program is not ready yet (<see cref="IProgram.Ready"/>).</exception>
    /// <example>
    /// Builds the level after each save, and shows a failure in the panel of the extension instead of a window that stays open:
    /// <code>
    /// LevelBuildOutcome outcome = await builds.BuildAsync(new LevelBuildOptions { ClosesWhenFailed = true, IsPreview = true });
    ///
    /// ShowState(outcome.End == BuildEnd.Failed ? outcome.Reason : null);
    /// </code>
    /// </example>
    Task<LevelBuildOutcome> BuildAsync(LevelBuildOptions options, IProgress<LevelBuildMessage>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds work that is done before each build, such as writing a file that the game needs.
    /// </summary>
    /// <param name="step">
    /// Does the work. The editor calls it in the background while it shows the window of the build, and waits for it. The level can be read and not changed until the
    /// build has ended, also not through a command or by what the step leaves behind. Save the level or change it in a command of its own. The step can
    /// read what the last "Check level" found (<see cref="ILevelChecks.ReadResultAsync"/>), but not run the checks. When the step throws, the log of the build says so and the build goes on;
    /// <see cref="LevelBuildRun.Stop"/> ends the build. When the user ends the build, the editor stops waiting, and what a step that goes on still reports is dropped.
    /// </param>
    void AddStep(Func<LevelBuildRun, Task> step);
}

/// <summary>
/// How an extension wants the level to be built.
/// </summary>
public sealed record LevelBuildOptions
{
    /// <summary>
    /// Gets whether the window of the build closes by itself also when the build failed or the user has ended it. The user does not see then why, so tell it with <see cref="LevelBuildOutcome.Reason"/> and
    /// <see cref="LevelBuildOutcome.Messages"/>.
    /// </summary>
    public bool ClosesWhenFailed { get; init; }

    /// <summary>Gets whether it is the fast build for a preview, as with "Build level and play in preview mode": it leaves out the steps that take long, and the level is not meant for players.</summary>
    public bool IsPreview { get; init; }
}

/// <summary>
/// A level that was built.
/// </summary>
/// <param name="FileName">The full path of the level file for the game.</param>
/// <param name="IsPreview">Whether it was the fast build for a preview, which leaves out the steps that take long.</param>
public sealed record BuiltLevel(string FileName, bool IsPreview);

/// <summary>
/// A build that is about to begin.
/// </summary>
public abstract class LevelBuildRun
{
    /// <summary>Gets the full path of the level file for the game, which the build will write.</summary>
    public abstract string FileName { get; }

    /// <summary>Gets whether it is the fast build for a preview, which leaves out the steps that take long.</summary>
    public abstract bool IsPreview { get; }

    /// <summary>Gets the token that is cancelled when the user ends the build.</summary>
    public abstract CancellationToken CancellationToken { get; }

    /// <summary>
    /// Writes a line into the log of the build.
    /// </summary>
    /// <param name="text">The text. The editor puts the name of the extension before it.</param>
    /// <param name="kind">The kind of the line, which gives it its color.</param>
    public abstract void Report(string text, MessageKind kind = MessageKind.Information);

    /// <summary>
    /// Stops the build. The other extensions still do their work before it ends, so the user sees everything that is wrong at once.
    /// </summary>
    /// <param name="reason">Why the level cannot be built, as a text for the user.</param>
    public abstract void Stop(string reason);
}
