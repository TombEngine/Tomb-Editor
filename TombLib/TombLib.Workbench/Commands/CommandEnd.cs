using Nickelony.Toolkit.Commands;
using System;

namespace TombLib.Workbench.Commands;

/// <summary>
/// How a command ended that talks to the user by itself. The user knows it already: they cancelled, or a message told them what is missing or what went wrong. A caller that is not the user, such
/// as an extension, reads it from the result of the run.
/// </summary>
public sealed class CommandEnd
{
    private readonly Exception? _cause;

    private CommandEnd(string? reason, Exception? cause)
    {
        Reason = reason;
        _cause = cause;
    }

    /// <summary>Gets the end of a command that did its work.</summary>
    public static CommandEnd Done { get; } = new(null, null);

    /// <summary>Gets the end of a command that the user cancelled in one of its windows.</summary>
    public static CommandEnd Cancelled { get; } = new("The user cancelled the command.", new OperationCanceledException());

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
    }
}

/// <summary>
/// The cause of a run that ended because the command failed and has told the user about it.
/// </summary>
public sealed class ReportedFailureException : Exception;
