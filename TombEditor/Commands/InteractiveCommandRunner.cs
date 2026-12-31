#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Commands;
using System;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Runs an interactive command as the main menu does: with the level that is open, and with the window that owns the dialogs of the moment. The key is not given: a command reads the modifier keys live.
/// The command groups (<see cref="CommandGroupContributor"/>) and the undo contributor (<see cref="TombEditorUndoContributor"/>) run the commands that they claim with it.
/// </summary>
/// <param name="sessions">Gives the session of the open level, which is read when a command runs.</param>
/// <param name="messenger">Tells what a command says to the user; without it, only the command itself tells how it ended.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs, or <see langword="null"/> for the window of the moment (<see cref="WPFUtils.GetWindowOwner"/>), which is what the main menu passes; a test gives its own.</param>
public sealed class InteractiveCommandRunner(ILevelSessionHost sessions, IMessenger? messenger = null, Func<IWindowOwner?>? getWindowOwner = null)
{
    private readonly Func<IWindowOwner?> _getWindowOwner = getWindowOwner ?? (static () => WPFUtils.GetWindowOwner());

    /// <summary>
    /// Runs a command. The user knows how it ended, so nothing more is shown when it did not do its work; an extension that runs it learns it from the run.
    /// </summary>
    /// <param name="command">The interactive command.</param>
    /// <param name="values">The values that the caller gives, or <see langword="null"/> for none.</param>
    /// <exception cref="CommandUnavailableException">The command did not do its work (<see cref="CommandEnd"/>).</exception>
    public void Run(CommandObj command, InteractiveCommandValues? values = null)
    {
        var args = new CommandArgs
        {
            Session = sessions.Current ?? throw new InvalidOperationException("No level is open yet."),
            Window = _getWindowOwner(),
            Values = values ?? InteractiveCommandValues.None
        };

        var heard = new HeardRefusal();

        messenger?.Register<HeardRefusal, NotificationPostedMessage>(heard, static (heard, message) => heard.Hear(message));

        try
        {
            command.Execute?.Invoke(args);
        }
        finally
        {
            messenger?.UnregisterAll(heard);
        }

        GetEnd(args.End, heard.End).EndRun();
    }

    // A body tells only that nothing was done, and the message to the user why. One that did its work can have refused a part of it in its window before.
    private static CommandEnd GetEnd(CommandEnd? told, CommandEnd? heard)
        => told is null || told == CommandEnd.Cancelled ? heard ?? told ?? CommandEnd.Done : told;

    // The last message that told the user why nothing was done, or what failed.
    private sealed class HeardRefusal
    {
        public CommandEnd? End { get; private set; }

        public void Hear(NotificationPostedMessage message)
        {
            if (message.IsRefusal)
                End = CommandEnd.NotPossible(message.Text);
            else if (message.Type is PopupType.Error)
                End = CommandEnd.Failed(message.Text);
        }
    }
}
