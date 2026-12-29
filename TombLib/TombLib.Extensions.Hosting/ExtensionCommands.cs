using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The commands of the extensions that run, with the ids that the menu, the keys and the command palette know them by.
/// </summary>
/// <param name="running">The extensions that run (<see cref="ExtensionHost.Running"/>), which are read at each question.</param>
public sealed class ExtensionCommands(IEnumerable<RunningExtension> running)
{
    private const string Prefix = "extension.";

    /// <summary>Gets the commands, by extension and in the order in which each extension added its own.</summary>
    public IEnumerable<ExtensionCommandEntry> All
        => running.SelectMany(static extension => extension.Commands.Select(command => new ExtensionCommandEntry(CreateId(extension, command), extension, command)));

    /// <summary>
    /// Finds a command by its id.
    /// </summary>
    /// <param name="commandId">The id, in any case.</param>
    /// <returns>The command, or <see langword="null"/> when no extension that runs has it.</returns>
    public ExtensionCommandEntry? Find(string commandId)
        => All.FirstOrDefault(entry => string.Equals(entry.Id, commandId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Tells whether an id has the form of the ones of the commands of extensions.
    /// </summary>
    /// <param name="commandId">The id.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    public static bool IsExtensionCommand(string commandId)
        => commandId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    // The user's keys are stored under the id, so it is made of what an extension keeps from one version to the next. The case of an id does not count, so it cannot be a part of it.
    private static string CreateId(RunningExtension extension, ExtensionCommand command)
        => $"{Prefix}{extension.Manifest.Id}.{command.Name}".ToLowerInvariant();
}
