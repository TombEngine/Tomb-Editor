#nullable enable

using System;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Dialogs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of a command of the editor that goes on, such as the build of the level or one with a window: they would change the level under it, and their
/// changes would be in its undo step. A window that no command opened, such as the one of an object or the color picker of a light after a double click, keeps them out too, because the
/// object could leave the level under it.
/// </summary>
/// <param name="history">The undo history of the level, which knows the command.</param>
/// <param name="getDialogs">Gets what shows the windows that block the main window.</param>
/// <param name="refusals">Says why a command is refused.</param>
/// <param name="getStates">Gets what tells which commands the menu shows gray or hides.</param>
internal sealed class OpenCommand(ICurrent<EditorUndoManager> history, Func<DialogHost> getDialogs, LevelEditRefusals refusals, Func<InteractiveCommandStates> getStates) : IProgramActivity
{
    /// <inheritdoc />
    public string? GetBusyReason()
    {
        if (history.Value.Bridge.OpenRunTitle is { } title)
            return refusals.Describe("CommandRunning", title);

        return getDialogs().IsModalOpen ? refusals.Describe("WindowOpen") : null;
    }

    /// <inheritdoc />
    /// <remarks>A key goes on to run a command that the menu shows gray, and the command then does nothing or tells the user why. An extension gets the reason instead.</remarks>
    public string? GetUnavailableReason(string commandId)
    {
        InteractiveCommandStates states = getStates();

        return states.IsVisible(commandId) && states.IsEnabled(commandId, CommandSurface.Menu) ? null : refusals.Describe("CommandUnavailable");
    }
}
