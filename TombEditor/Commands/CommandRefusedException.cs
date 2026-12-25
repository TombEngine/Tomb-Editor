#nullable enable

using System;
using TombEditor.Notifications;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// Tells that the core of a command group refused to run in the current state: a feature that the game version of the level does not have, a selection that cannot take the change, a room that is
/// locked. It carries the message that the user saw as a toast before the core existed, and the kind of that toast.
/// </summary>
/// <remarks>
/// A core is an Action and shows nothing, so it throws this instead of sending the message. The interactive wrapper of the command catches it with <see cref="ReportOn(Editor, Action)"/> and sends the message with
/// <see cref="Editor.SendMessage"/>, so the toast of the old command is the same text of the same kind. Run through the host by an agent, the exception ends the run as unavailable, with the message
/// as the reason. A wrapper that calls a core without <see cref="ReportOn(Editor, Action)"/> lets the exception escape its Interactive command: the run ends as failed and the failure reporter shows an error box.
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
    /// Shows the refusal to the user as the old command did.
    /// </summary>
    /// <param name="editor">The editor that shows the toast.</param>
    public void Report(Editor editor)
        => editor.SendMessage(Message, Popup);

    /// <summary>
    /// Runs a core and shows its refusal, if it throws one, as the toast of the old command.
    /// </summary>
    /// <param name="notifications">Shows the toast.</param>
    /// <param name="core">The call of the core.</param>
    /// <returns><see langword="true"/> when the core refused and the toast was shown; otherwise, <see langword="false"/>.</returns>
    public static bool ReportOn(INotificationService notifications, Action core)
    {
        try
        {
            core();

            return false;
        }
        catch (CommandRefusedException refusal)
        {
            notifications.NotifyOrClear(refusal.Message, refusal.Popup);

            return true;
        }
    }

    /// <summary>
    /// Runs a core and shows its refusal, if it throws one, as the toast of the old command. This is the catch of every interactive wrapper of a command group.
    /// </summary>
    /// <param name="editor">The editor that shows the toast.</param>
    /// <param name="core">The call of the core.</param>
    /// <returns><see langword="true"/> when the core refused and the toast was shown, so a wrapper can leave out what follows (selecting what the command made, for example); otherwise, <see langword="false"/>.</returns>
    public static bool ReportOn(Editor editor, Action core)
    {
        try
        {
            core();

            return false;
        }
        catch (CommandRefusedException refusal)
        {
            refusal.Report(editor);

            return true;
        }
    }

    private static string Validate(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return message;
    }
}
