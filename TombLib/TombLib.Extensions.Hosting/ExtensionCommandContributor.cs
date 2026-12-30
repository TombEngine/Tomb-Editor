using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Declares the commands of the extensions to the command host, so they run and fail like the commands of the program.
/// </summary>
/// <param name="commands">The commands of the extensions, which run before the host is made.</param>
/// <param name="prompt">Asks the user for the values of a command, or <see langword="null"/> to run it with the defaults.</param>
/// <param name="progress">Shows how far a command is, or <see langword="null"/> to show nothing.</param>
/// <param name="runs">Marks what a run does, so the changes of one run can be one undo step, or <see langword="null"/> when nothing asks for it.</param>
/// <param name="program">Ends the runs with the program, or <see langword="null"/> to leave them.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
/// <param name="logs">Takes the commands that failed and the states that could not be read, or <see langword="null"/>.</param>
/// <param name="keys">Knows the modifier keys of a click, or <see langword="null"/> when the program has no keyboard.</param>
public sealed class ExtensionCommandContributor(ExtensionCommands commands, ICommandValuePrompt? prompt = null, ICommandProgressWindows? progress = null, ExtensionRuns? runs = null,
    IProgram? program = null, IUiDispatcher? dispatcher = null, ExtensionLogs? logs = null, IHeldKeys? keys = null) : ICommandContributor
{
    /// <summary>The category of the commands, which the lists of commands show.</summary>
    public const string Category = "Extensions";

    /// <inheritdoc />
    public string Contributor => "extensions";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        => commands.All.Select(entry => Create(entry, state));

    private CommandDescriptor Create(ExtensionCommandEntry entry, ICommandStateNotifier state)
    {
        (string id, ExtensionCommand command) = (entry.Id, entry.Command);

        CommandDescriptor descriptor = CommandDescriptor.Create<ExtensionCommandArguments, ExtensionCommandAnswer>(id, CommandKind.Interactive, (arguments, _, cancellationToken) => RunAsync(entry, arguments, state, cancellationToken))
            .WithTitle(command.Title)
            .WithCategory(Category)
            .WithDescription(string.IsNullOrWhiteSpace(command.Description) ? command.Title : command.Description)
            .WithSingleRun();

        if (command.Unavailable is { } unavailable)
            descriptor = descriptor.WithAvailability(() => Ask(unavailable, static exception => exception.Message, entry));

        return command.IsChecked is { } isChecked ? descriptor.WithChecked(() => Ask(isChecked, static _ => false, entry)) : descriptor;
    }

    // A command can change the state of the other commands of its extension, for example when two of them are a choice.
    private async Task<ExtensionCommandAnswer> RunAsync(ExtensionCommandEntry entry, ExtensionCommandArguments arguments, ICommandStateNotifier state, CancellationToken cancellationToken)
    {
        // The user lets go of the keys while the values are asked for.
        HeldKeys heldKeys = keys is null || arguments.IsFromExtension ? HeldKeys.None : keys.Read();

        if (GetValues(entry, arguments) is not { } values)
            return new ExtensionCommandAnswer(IsCancelled: true);

        // The window of the progress and the end of the program can cancel the run too, which is no cancel of who started it.
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program?.CancellationToken ?? CancellationToken.None);
        using ICommandProgressWindow? window = progress?.Begin(entry, cancellation.Cancel);
        CommandRun run = window is null
            ? new CommandRun { CancellationToken = cancellation.Token, Values = values, HeldKeys = heldKeys }
            : new CommandRun { CancellationToken = cancellation.Token, Values = values, HeldKeys = heldKeys, Progress = window };

        try
        {
            using ExtensionRun? mark = runs?.BeginCommand(entry.Command.Title, entry.Extension.Manifest.Id);

            await dispatcher.CallWithNormalPriority(() => entry.Command.RunAsync(run));

            return new ExtensionCommandAnswer(IsCancelled: false, run.Answer);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ExtensionCommandAnswer(IsCancelled: true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The host of the commands tells the user.
            logs?.For(entry.Extension.Manifest.Id).Fail($"The command \"{entry.Command.Title}\" failed.", exception);
            throw;
        }
        finally
        {
            foreach (ExtensionCommandEntry other in commands.All.Where(other => other.Extension == entry.Extension))
                state.RaiseCommandStateChanged(other.Id);
        }
    }

    private IReadOnlyDictionary<string, object>? GetValues(ExtensionCommandEntry entry, ExtensionCommandArguments arguments)
    {
        if (arguments.Values is { } texts)
            return ExtensionCommandArguments.Read(entry.Command, texts);

        if (entry.Command.Values.Count == 0 || prompt is null)
            return new Dictionary<string, object>();

        return prompt.Ask(entry);
    }

    // The surfaces ask for the state while they draw, where an exception of an extension would reach the user again and again.
    private T Ask<T>(Func<T> ask, Func<Exception, T> getFallback, ExtensionCommandEntry entry)
    {
        try
        {
            return ask();
        }
        catch (Exception exception)
        {
            logs?.For(entry.Extension.Manifest.Id).Warning($"The state of the command \"{entry.Command.Title}\" could not be read.", exception);

            return getFallback(exception);
        }
    }
}
