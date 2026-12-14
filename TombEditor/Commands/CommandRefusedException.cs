#nullable enable

using System;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// Tells that the core of a command group refused to run in the current state: a feature that the game version of the level does not have, a selection that cannot take the change, a room that is
/// locked. It carries the message that the user saw as a toast before the core existed, and the kind of that toast.
/// </summary>
/// <remarks>
/// A core is an Action and shows nothing, so it throws this instead of sending the message. The legacy wrapper of the command catches it and sends the message with
/// <see cref="Editor.SendMessage"/> (<see cref="Report"/>), so the toast of the old command is the same text of the same kind. Run through the host by an agent, the exception ends the run as
/// unavailable, with the message as the reason.
/// </remarks>
public sealed class CommandRefusedException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandRefusedException"/> class.
    /// </summary>
    /// <param name="message">The words for the user.</param>
    /// <param name="popup">The kind of the toast that the legacy command showed.</param>
    public CommandRefusedException(string message, PopupType popup = PopupType.Info)
        : base(message)
        => Popup = popup;

    /// <summary>Gets the kind of the toast that shows the refusal.</summary>
    public PopupType Popup { get; }

    /// <summary>
    /// Shows the refusal to the user as the old command did.
    /// </summary>
    /// <param name="editor">The editor that shows the toast.</param>
    public void Report(Editor editor)
        => editor.SendMessage(Message, Popup);
}
