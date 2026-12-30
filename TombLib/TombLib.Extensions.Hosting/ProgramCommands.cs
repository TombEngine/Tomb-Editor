using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Commands;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Lets the extensions run the commands of the command host.
/// </summary>
/// <param name="program">Knows when the program is ready.</param>
/// <param name="getHost">Gets the command host, which is made after the extensions have started, because it lists their commands.</param>
/// <param name="getExtensionCommands">Gets the commands of the extensions, which are given this service while they start.</param>
/// <param name="logger">Takes the runs that failed.</param>
/// <param name="runs">Knows the work that may change nothing, or <see langword="null"/> when there is none.</param>
/// <param name="activity">Tells whether the program is busy, or <see langword="null"/> when it never is.</param>
/// <param name="offersCommand">Tells whether the extensions see the command of the program with an id, or <see langword="null"/> when they see them all.</param>
/// <param name="values">The values that commands of the program take, or <see langword="null"/> when none takes any.</param>
public sealed class ProgramCommands(
    ExtensionProgram program, Func<CommandHost> getHost, Func<ExtensionCommands> getExtensionCommands, ILogger<ProgramCommands>? logger = null, ExtensionRuns? runs = null,
    IProgramActivity? activity = null, Func<string, bool>? offersCommand = null, IEnumerable<ProgramCommandValues>? values = null) : IProgramCommands
{
    // A runner of its own: the program tells the user about each failure of the runner of the host, and here the extension gets it.
    // It asks on the UI thread, in the turn that starts the command, so nothing can begin in between.
    private readonly Lazy<CommandRunner> _runner = new(() => getHost().CreateRunner(command => AskWhetherBusy(command, activity)));

    private readonly Dictionary<string, ProgramCommandValues> _values = (values ?? []).ToDictionary(static command => command.CommandId);

    /// <inheritdoc />
    public IReadOnlyList<ProgramCommand> GetAll()
        => [.. GetHost().Catalog.Descriptors.Where(command => command.BindsWithoutArguments && IsOffered(command.Id)).Select(Describe)];

    /// <inheritdoc />
    public async Task<CommandOutcome> RunAsync(string id, IReadOnlyDictionary<string, object>? values = null, CancellationToken cancellationToken = default)
    {
        CommandHost host = GetHost();
        JsonElement? arguments = null;

        // An extension writes the id of another one as its author does.
        if (getExtensionCommands().Find(id) is { } entry)
            id = entry.Id;

        if (!IsOffered(id))
            return CreateOutcome(CommandOutcomeKind.NotFound, "The program has no such command.");

        // The commands of the extensions change the open file through the services of the program, which ask the same.
        if (runs?.Current is { IsReadOnly: true } run && !ExtensionCommands.IsExtensionCommand(id))
            return CreateOutcome(CommandOutcomeKind.Unavailable, $"The commands of the program cannot be run here: {run.Title}.");

        if (ExtensionCommands.IsExtensionCommand(id))
        {
            arguments = JsonSerializer.SerializeToElement(new { values = values?.ToDictionary(static pair => pair.Key, static pair => ExtensionOptionValues.ToText(pair.Value)), isFromExtension = true });
        }
        else if (values is not null && host.Catalog.TryGetDescriptor(id, out _))
        {
            if (_values.TryGetValue(id, out ProgramCommandValues? taken))
            {
                arguments = taken.CreateArguments(values, out string? refusal);

                if (refusal is not null)
                    return CreateOutcome(CommandOutcomeKind.InvalidValues, refusal);
            }
            else if (values.Count > 0)
            {
                return CreateOutcome(CommandOutcomeKind.InvalidValues, "The command takes no values.");
            }
        }

        var work = CommandWork.Follow();
        CommandRunResult result = await _runner.Value.RunAsync(new CommandRunRequest(id, arguments), cancellationToken);

        if (result.Exception is ProgramBusyException busy)
            return CreateOutcome(CommandOutcomeKind.Unavailable, busy.Message);

        if (result.Outcome is CommandRunOutcome.Unavailable)
            return CreateOutcome(GetKind(result.Exception), result.Message);

        // The user goes on while a file is written, but the extension wants the file.
        if (result.Outcome is CommandRunOutcome.Completed)
        {
            try
            {
                await work.WaitAsync();
            }
            catch (CommandUnavailableException end)
            {
                return CreateOutcome(GetKind(end.InnerException), end.Message);
            }
        }

        if (result.Outcome is CommandRunOutcome.Failed)
            logger?.LogWarning(result.Exception, "The command {Command}, which an extension ran, failed.", id);

        if (ExtensionCommands.IsExtensionCommand(id) && result.Value?.Deserialize<ExtensionCommandAnswer>(JsonSerializerOptions.Web) is { } answer)
            return new CommandOutcome(answer.IsCancelled ? CommandOutcomeKind.Cancelled : CommandOutcomeKind.Done) { Answer = answer.Text };

        return CreateOutcome(GetKind(result.Outcome), result.Message);
    }

    private static CommandOutcome CreateOutcome(CommandOutcomeKind kind, string? reason)
        => new(kind) { Reason = string.IsNullOrEmpty(reason) ? null : reason };

    // The command of an extension changes the open file through services that ask by themselves, and through this one. The runner asks only a command without arguments whether it is available.
    private static IDisposable? AskWhetherBusy(CommandDescriptor command, IProgramActivity? activity)
    {
        string? reason = ExtensionCommands.IsExtensionCommand(command.Id) ? command.GetUnavailableReason() : activity?.GetBusyReason() ?? activity?.GetUnavailableReason(command.Id);

        return reason is null ? null : throw new ProgramBusyException(reason);
    }

    private bool IsOffered(string id)
        => offersCommand is null || ExtensionCommands.IsExtensionCommand(id) || offersCommand(id);

    private ProgramCommand Describe(CommandDescriptor command)
        => new(command.Id, command.Title, command.Category ?? string.Empty, command.Description ?? string.Empty) { Values = getExtensionCommands().Find(command.Id)?.Command.Values ?? _values.GetValueOrDefault(command.Id)?.GetOptions() ?? [] };

    private CommandHost GetHost()
        => program.IsReady ? getHost() : throw new InvalidOperationException($"The commands can be used when {nameof(IProgram)}.{nameof(IProgram.Ready)} was raised.");

    // A command that the user cancelled in its own dialog, or that failed and told the user about it, says so with this cause. The runner itself knows only a cancel of the whole run.
    private static CommandOutcomeKind GetKind(Exception? cause) => cause switch
    {
        OperationCanceledException => CommandOutcomeKind.Cancelled,
        ReportedFailureException => CommandOutcomeKind.Failed,
        _ => CommandOutcomeKind.Unavailable
    };

    private static CommandOutcomeKind GetKind(CommandRunOutcome outcome) => outcome switch
    {
        CommandRunOutcome.Completed => CommandOutcomeKind.Done,
        CommandRunOutcome.Canceled => CommandOutcomeKind.Cancelled,
        CommandRunOutcome.Unavailable => CommandOutcomeKind.Unavailable,
        CommandRunOutcome.NotFound => CommandOutcomeKind.NotFound,
        CommandRunOutcome.InvalidArguments => CommandOutcomeKind.InvalidValues,
        _ => CommandOutcomeKind.Failed
    };
}
