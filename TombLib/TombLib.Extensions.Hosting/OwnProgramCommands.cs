using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The commands as one extension runs them, so that the program knows whose work a command does (<see cref="ExtensionRuns.CommandCaller"/>).
/// </summary>
/// <param name="commands">Runs the commands.</param>
/// <param name="runs">Keeps the extension in mind during a run.</param>
/// <param name="extensionId">The id of the extension.</param>
internal sealed class OwnProgramCommands(IProgramCommands commands, ExtensionRuns runs, string extensionId) : IProgramCommands
{
    /// <inheritdoc />
    public IReadOnlyList<ProgramCommand> GetAll()
        => commands.GetAll();

    /// <inheritdoc />
    public Task<CommandOutcome> RunAsync(string id, IReadOnlyDictionary<string, object>? values = null, CancellationToken cancellationToken = default)
        => runs.RunProgramCommandAsync(extensionId, () => commands.RunAsync(id, values, cancellationToken));
}
