using System;
using System.Collections.Generic;
using System.Linq;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge.Reference;

/// <summary>
/// What an agent reads about one tool of the suite through its bridge, the input of <see cref="AgentCommandReferenceWriter"/>: the tool, the instructions that its bridge
/// sends, the commands that an agent can reach with their recommendations for Auto, and the descriptors of the catalog, which hold the titles, the descriptions and the
/// schemas of the arguments and the answers.
/// </summary>
/// <param name="Tool">The tool.</param>
/// <param name="Instructions">The text that the bridge of the tool sends an agent when it connects.</param>
/// <param name="Permissions">The commands that an agent can reach, in the order the tool lists them, as the tool builds them from its catalog.</param>
/// <param name="Catalog">The descriptors of the catalog of the tool; it holds every command of <paramref name="Permissions"/>, and may hold others.</param>
public sealed record AgentToolReference(AgentTool Tool, string Instructions, AgentPermissionSet Permissions, IReadOnlyList<CommandDescriptor> Catalog)
{
    /// <summary>
    /// Checks that the reference holds every command that the tool lists, so a catalog that was composed for the reference and misses a command group fails instead
    /// of leaving the command out of the reference.
    /// </summary>
    /// <param name="commandIds">The ids that the rule of the tool lists, the ones that only Full control reaches included.</param>
    /// <returns>This reference.</returns>
    /// <exception cref="InvalidOperationException">An id is not a command of <see cref="Permissions"/>.</exception>
    public AgentToolReference RequireEvery(IEnumerable<string> commandIds)
    {
        string[] missing = [.. commandIds.Where(id => Permissions.Find(id) is null)];

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"The catalog of the reference of {Tool.DisplayName} lacks the listed commands {string.Join(", ", missing)}: register the command group that declares them where the reference composes the catalog.");
        }

        return this;
    }

    /// <summary>
    /// Finds the descriptor of a command of the catalog.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The first descriptor with the id, or <see langword="null"/> when the catalog has none.</returns>
    public CommandDescriptor? FindDescriptor(string commandId)
        => Catalog.FirstOrDefault(descriptor => string.Equals(descriptor.Id, commandId, StringComparison.Ordinal));
}
