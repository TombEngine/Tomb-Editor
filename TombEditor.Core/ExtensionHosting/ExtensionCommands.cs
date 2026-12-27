using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The commands of the extensions that run, with the ids that the menu, the keys and the command palette know them by.
/// </summary>
/// <param name="running">The extensions that run (<see cref="ExtensionHost.Running"/>), which are read at each question.</param>
public sealed class ExtensionCommands(IEnumerable<RunningExtension> running)
{
    /// <summary>Gets the commands, by extension and in the order in which each extension added its own.</summary>
    public IEnumerable<ExtensionCommandEntry> All
        => running.SelectMany(static extension => extension.Commands.Select(command => new ExtensionCommandEntry(CreateId(extension, command), extension, command)));

    /// <summary>
    /// Tells whether an id is the one of a command of an extension that runs.
    /// </summary>
    /// <param name="commandId">The id.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Contains(string commandId)
        => All.Any(entry => string.Equals(entry.Id, commandId, StringComparison.Ordinal));

    // The user's keys are stored under the id, so it is made of what an extension keeps from one version to the next.
    private static string CreateId(RunningExtension extension, ExtensionCommand command)
        => $"extension.{extension.Manifest.Id}.{command.Name}";
}
