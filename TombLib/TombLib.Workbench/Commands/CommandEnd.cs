using Nickelony.Toolkit.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Commands;

/// <summary>
/// How a command ended that talks to the user by itself. The user knows it already: they cancelled, or a message told them what is missing or what went wrong. A caller that is not the user, such
/// as an extension, reads it from the result of the run.
/// </summary>
public sealed class CommandEnd
{
    private readonly Exception? _cause;
    private Task<CommandEnd>? _work;

    private CommandEnd(string? reason, Exception? cause)
    {
        Reason = reason;
        _cause = cause;
    }

    /// <summary>Gets the end of a command that did its work.</summary>
    public static CommandEnd Done { get; } = new(null, null);

    /// <summary>Gets the end of a command that the user cancelled in one of its windows.</summary>
    public static CommandEnd Cancelled { get; } = new("The user cancelled the command.", new OperationCanceledException());

    /// <summary>
    /// Gets the end of a command that has asked the user everything and goes on with its work while the user goes on too, such as an export that writes its file.
    /// </summary>
    /// <param name="work">The work, which tells the user how it went and ends as the command would. It never faults.</param>
    /// <remarks>The run of the command ends at once, so nothing waits for it, except for a caller that asks (<see cref="CommandWork"/>).</remarks>
    public static CommandEnd InBackground(Task<CommandEnd> work) => new(null, null) { _work = work };

    /// <summary>Gets why the command did not do its work, or <see langword="null"/> when it did.</summary>
    public string? Reason { get; }

    /// <summary>Gets a value indicating whether the command did its work.</summary>
    public bool IsDone => Reason is null;

    /// <summary>
    /// Gets the end of a command for which something is missing, such as a selected object.
    /// </summary>
    /// <param name="reason">What the user was told.</param>
    public static CommandEnd NotPossible(string reason) => new(reason, null);

    /// <summary>
    /// Gets the end of a command that failed at its work.
    /// </summary>
    /// <param name="reason">What the user was told.</param>
    public static CommandEnd Failed(string reason) => new(reason, new ReportedFailureException());

    /// <summary>
    /// Gets the end of a command that shows one window.
    /// </summary>
    /// <param name="isAccepted">Whether the user accepted the window.</param>
    public static CommandEnd FromWindow(bool isAccepted) => isAccepted ? Done : Cancelled;

    /// <summary>
    /// Goes on when the command did its work, and ends the run as unavailable otherwise, which no surface of the program shows.
    /// </summary>
    /// <exception cref="CommandUnavailableException">The command did not do its work. The inner exception tells a cancel and a failure from each other.</exception>
    public void EndRun()
    {
        if (Reason is not null)
            throw new CommandUnavailableException(Reason, _cause);

        if (_work is not null)
            CommandWork.Leave(_work);
    }
}

/// <summary>
/// Gets the work that a command leaves behind when its run ends (<see cref="CommandEnd.InBackground"/>), for a caller that has to know how that ends, such as an extension.
/// </summary>
public sealed class CommandWork
{
    // It goes with the call to the command, also to another thread, so two runs at the same time do not mix.
    private static readonly AsyncLocal<CommandWork?> s_current = new();

    private volatile Task<CommandEnd>? _work;

    private CommandWork()
    { }

    /// <summary>
    /// Follows the run that the calling async method starts next.
    /// </summary>
    /// <returns>What gets the work.</returns>
    public static CommandWork Follow()
        => s_current.Value = new CommandWork();

    /// <summary>
    /// Waits for the work that the run has left behind, and ends as it does.
    /// </summary>
    /// <returns>A task that has ended when there is none.</returns>
    /// <exception cref="CommandUnavailableException">The work was not done, as in <see cref="CommandEnd.EndRun"/>.</exception>
    public async Task WaitAsync()
    {
        if (_work is not null)
            (await _work.ConfigureAwait(false)).EndRun();
    }

    internal static void Leave(Task<CommandEnd> work)
    {
        if (s_current.Value is { } followed)
            followed._work = work;
    }
}

/// <summary>
/// The cause of a run that ended because the command failed and has told the user about it.
/// </summary>
public sealed class ReportedFailureException : Exception;
