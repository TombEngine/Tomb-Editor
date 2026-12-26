#nullable enable

using CommunityToolkit.Mvvm.Input;
using System;
using System.Windows.Input;
using TombEditor.Sessions;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Commands;

/// <summary>
/// Gives the view models and the context menus the command that runs an interactive command through the command host, which is where its run is kept in the history and where a failure is
/// reported to the user.
/// </summary>
/// <remarks>
/// <para>
/// This is the composition boundary of the views that are created by the window, which resolve their services through the service locator. The command is the one of the host
/// (<see cref="HostCommand"/>), so it runs the interactive command with the editor and the window of the moment, as the call that it replaces did.
/// </para>
/// <para>
/// A view that is created where no host exists (a test of a view model, a design surface) gets a command that runs the interactive command directly, on the level that is open, so the view
/// does not need a container to be built.
/// </para>
/// </remarks>
public static class HostedCommands
{
    /// <summary>Gets the command that runs an interactive command.</summary>
    /// <param name="commandName">The name of the interactive command, which is its id in the host.</param>
    /// <param name="editor">The editor on whose level the command runs when there is no host.</param>
    /// <returns>The command; it never has a state of its own that disables it.</returns>
    public static ICommand GetCommand(string commandName, Editor editor)
        => GetCommand(commandName, editor.Service<LevelSession>);

    /// <summary>Gets the command that runs an interactive command.</summary>
    /// <param name="commandName">The name of the interactive command, which is its id in the host.</param>
    /// <param name="sessions">Gives the session of the open level on which the command runs when there is no host.</param>
    /// <returns>The command; it never has a state of its own that disables it.</returns>
    public static ICommand GetCommand(string commandName, ILevelSessionHost sessions)
        => GetCommand(commandName, () => sessions.Current ?? throw new InvalidOperationException("No level is open yet."));

    private static ICommand GetCommand(string commandName, Func<LevelSession> getSession)
    {
        if (ServiceLocator.GetService<HostCommands>() is { } commands)
            return commands[commandName];

        CommandObj command = CommandHandler.GetCommand(commandName);

        return new RelayCommand(() => command.Execute?.Invoke(new CommandArgs { Session = getSession(), Window = WPFUtils.GetWindowOwner() }));
    }
}
