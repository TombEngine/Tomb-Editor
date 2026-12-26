#nullable enable

using System;
using TombEditor.Sessions;
using TombLib.Services;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// Runs an interactive command as the main menu does: with the level that is open, and with the window that owns the dialogs of the moment. The key is not given: a command reads the modifier keys live.
/// The command groups (<see cref="CommandGroupContributor"/>) and the undo contributor (<see cref="TombEditorUndoContributor"/>) run the commands that they claim with it.
/// </summary>
/// <param name="sessions">Gives the session of the open level, which is read when a command runs.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs, or <see langword="null"/> for the window of the moment (<see cref="WPFUtils.GetWindowOwner"/>), which is what the main menu passes; a test gives its own.</param>
public sealed class InteractiveCommandRunner(ILevelSessionHost sessions, Func<IWindowOwner?>? getWindowOwner = null)
{
    private readonly Func<IWindowOwner?> _getWindowOwner = getWindowOwner ?? (static () => WPFUtils.GetWindowOwner());

    /// <summary>Runs a command.</summary>
    /// <param name="command">The interactive command.</param>
    public void Run(CommandObj command)
    {
        command.Execute?.Invoke(new CommandArgs
        {
            Session = sessions.Current ?? throw new InvalidOperationException("No level is open yet."),
            Window = _getWindowOwner()
        });
    }
}
