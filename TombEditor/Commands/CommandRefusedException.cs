#nullable enable

using System;
using TombEditor.Notifications;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Tells that the core of a command group refused to run in the current state: a feature that the game version of the level does not have, a selection that cannot take the change, a room that is
/// locked. It carries the message for the user and the kind of its toast.
/// </summary>
/// <remarks>
/// A core is an Action and shows nothing, so it throws this instead of sending the message. The interactive wrapper of the command catches it with <see cref="ReportOn"/> and shows the message with
/// <see cref="INotificationService"/>. A wrapper that calls a core without <see cref="ReportOn"/> lets the exception escape its Interactive command: the run ends as failed and the failure reporter shows an error box.
/// </remarks>
public sealed class CommandRefusedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandRefusedException"/> class.
    /// </summary>
    /// <param name="message">The words for the user; they must not be empty.</param>
    /// <param name="popup">The kind of the toast that the interactive command showed.</param>
    /// <exception cref="ArgumentException"><paramref name="message"/> is <see langword="null"/>, empty or white space.</exception>
    public CommandRefusedException(string message, PopupType popup)
        : base(Validate(message))
        => Popup = popup;

    /// <summary>Gets the kind of the toast that shows the refusal.</summary>
    public PopupType Popup { get; }

    /// <summary>
    /// Runs a core and shows its refusal, if it throws one, as the toast of the old command. This is the catch of every interactive wrapper of a command group.
    /// </summary>
    /// <param name="notifications">Shows the toast.</param>
    /// <param name="core">The call of the core.</param>
    /// <returns><see langword="true"/> when the core refused and the toast was shown, so a wrapper can leave out what follows (selecting what the command made, for example); otherwise, <see langword="false"/>.</returns>
    public static bool ReportOn(INotificationService notifications, Action core)
        => !Run(notifications, core).IsDone;

    /// <summary>Runs a core as <see cref="ReportOn"/> does, for a command that says how it ended.</summary>
    /// <param name="notifications">Shows the toast.</param>
    /// <param name="core">The call of the core.</param>
    /// <returns>How the core ended.</returns>
    public static CommandEnd Run(INotificationService notifications, Action core)
    {
        string? refusal = null;

        try
        {
            core();
        }
        catch (CommandRefusedException exception)
        {
            notifications.Refuse(exception.Message, exception.Popup);
            refusal = exception.Message;
        }

        return refusal is null ? CommandEnd.Done : CommandEnd.NotPossible(refusal);
    }

    private static string Validate(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return message;
    }
}
