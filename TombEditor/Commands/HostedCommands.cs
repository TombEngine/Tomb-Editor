#nullable enable

using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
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
/// A view that is created where no host exists (a test of a view model, a design surface) gets a command that runs the interactive command directly, with the editor that it names, so the view
/// does not need a container to be built.
/// </para>
/// </remarks>
public static class HostedCommands
{
    /// <summary>Gets the command that runs an interactive command.</summary>
    /// <param name="commandName">The name of the interactive command, which is its id in the host.</param>
    /// <param name="editor">The editor that the command runs on when there is no host.</param>
    /// <returns>The command; it never has a state of its own that disables it.</returns>
    public static ICommand GetCommand(string commandName, Editor editor)
    {
        if (ServiceLocator.GetService<HostCommands>() is { } commands)
            return commands[commandName];

        CommandObj command = CommandHandler.GetCommand(commandName);

        return new RelayCommand(() => command.Execute?.Invoke(new CommandArgs { Editor = editor, Window = WPFUtils.GetWindowOwner() }));
    }
}
