using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The commands of the extensions that run, with the ids that the menu, the keys and the command palette know them by.
/// </summary>
/// <param name="running">The extensions that run (<see cref="ExtensionHost.Running"/>), which are read at each question.</param>
/// <param name="panels">Has the commands that show the panels of the extensions, or <see langword="null"/> when the program has no panels of extensions.</param>
public sealed class ExtensionCommands(IEnumerable<RunningExtension> running, IPanelCommands? panels = null)
{
    private const string Prefix = "extension.";

    /// <summary>Gets the commands, by extension and in the order in which each extension added its own, with those of its panels at the end.</summary>
    public IEnumerable<ExtensionCommandEntry> All
        => running.SelectMany(extension => extension.Commands
            .Select(command => new ExtensionCommandEntry(GetId(extension.Manifest, command.Name), extension, command))
            .Concat(panels?.GetPanelCommands(extension).Select(command => new ExtensionCommandEntry(GetId(extension.Manifest, command.Name), extension, command) { IsPanel = true }) ?? []));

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

    /// <summary>
    /// Gets the id of a command of an extension in the program.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="commandName">The name of the command inside the extension.</param>
    /// <returns>The id.</returns>
    /// <remarks>The user's keys are stored under the id, so it is made of what an extension keeps from one version to the next. The case of an id does not count, so it cannot be a part of it.</remarks>
    public static string GetId(ExtensionManifest extension, string commandName)
        => $"{Prefix}{extension.Id}.{commandName}".ToLowerInvariant();
}
