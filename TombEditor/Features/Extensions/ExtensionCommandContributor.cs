#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.Workbench.Commands;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Declares the commands of the extensions to the command host, so they run, fail and are undone like the commands of the editor.
/// </summary>
/// <param name="commands">The commands of the extensions, which run before the host is made.</param>
public sealed class ExtensionCommandContributor(ExtensionCommands commands) : ICommandContributor
{
    /// <summary>The category of the commands, which the lists of commands show.</summary>
    public const string Category = "Extensions";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public string Contributor => "extensions";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        => commands.All.Select(entry => Create(entry, state));

    private CommandDescriptor Create(ExtensionCommandEntry entry, ICommandStateNotifier state)
    {
        (string id, ExtensionCommand command) = (entry.Id, entry.Command);

        CommandDescriptor descriptor = CommandDescriptor.CreateWithoutResult(id, CommandKind.Interactive, (_, cancellationToken) => RunAsync(entry, state, cancellationToken))
            .WithTitle(command.Title)
            .WithCategory(Category)
            .WithDescription(string.IsNullOrWhiteSpace(command.Description) ? command.Title : command.Description)
            .WithSingleRun();

        if (command.Unavailable is { } unavailable)
            descriptor = descriptor.WithAvailability(() => Ask(unavailable, static exception => exception.Message, id));

        return command.IsChecked is { } isChecked ? descriptor.WithChecked(() => Ask(isChecked, static _ => false, id)) : descriptor;
    }

    // A command can change the state of the other commands of its extension, for example when two of them are a choice.
    private async Task RunAsync(ExtensionCommandEntry entry, ICommandStateNotifier state, CancellationToken cancellationToken)
    {
        try
        {
            await entry.Command.RunAsync(cancellationToken);
        }
        finally
        {
            foreach (ExtensionCommandEntry other in commands.All.Where(other => other.Extension == entry.Extension))
                state.RaiseCommandStateChanged(other.Id);
        }
    }

    // The surfaces ask for the state while they draw, where an exception of an extension would reach the user again and again.
    private static T Ask<T>(Func<T> ask, Func<Exception, T> getFallback, string id)
    {
        try
        {
            return ask();
        }
        catch (Exception exception)
        {
            s_logger.Warn(exception, "The state of the command {0} could not be read.", id);

            return getFallback(exception);
        }
    }
}
