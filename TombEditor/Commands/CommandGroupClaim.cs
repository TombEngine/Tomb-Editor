#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombEditor.Commands;

/// <summary>
/// The legacy commands that a command group declares: every command of some types of <see cref="CommandType"/>, plus single commands of other types, minus single commands.
/// </summary>
/// <remarks>
/// A group is not tied to one type. The commands of a lane often cut across the types (Delete and SelectAll are typed Edit and belong with the objects; AddPortal is typed Geometry and belongs with the
/// rooms), so a group says what it holds by types and by names. Two groups must not claim one id: the catalog refuses it when the host is built.
/// </remarks>
/// <param name="Types">The types whose commands are claimed.</param>
/// <param name="IncludeIds">The names of single commands that are claimed whatever their type.</param>
/// <param name="ExcludeIds">The names of single commands that are not claimed, although their type is.</param>
public sealed record CommandGroupClaim(IReadOnlyCollection<CommandType> Types, IReadOnlyCollection<string> IncludeIds, IReadOnlyCollection<string> ExcludeIds)
{
    /// <summary>Makes a claim of every command of some types.</summary>
    /// <param name="types">The types.</param>
    /// <returns>The claim.</returns>
    public static CommandGroupClaim OfTypes(params CommandType[] types)
        => new(types, [], []);

    /// <summary>Adds single commands to the claim.</summary>
    /// <param name="ids">The names of the legacy commands.</param>
    /// <returns>The new claim.</returns>
    public CommandGroupClaim Including(params string[] ids)
        => this with { IncludeIds = [.. IncludeIds, .. ids] };

    /// <summary>Takes single commands out of the claim.</summary>
    /// <param name="ids">The names of the legacy commands.</param>
    /// <returns>The new claim.</returns>
    public CommandGroupClaim Excluding(params string[] ids)
        => this with { ExcludeIds = [.. ExcludeIds, .. ids] };

    /// <summary>
    /// Finds the commands of the legacy table that the claim holds, in the order of the table.
    /// </summary>
    /// <returns>The names of the commands.</returns>
    /// <exception cref="InvalidOperationException">An included or an excluded name is not a command of the table (a typo that would otherwise claim nothing).</exception>
    public IReadOnlyList<string> Resolve()
    {
        HashSet<string> names = [.. CommandHandler.Commands.Select(static command => command.Name)];

        foreach (string id in IncludeIds.Concat(ExcludeIds))
        {
            if (!names.Contains(id))
                throw new InvalidOperationException($"The command group names '{id}', which is not a command of the legacy table. The names are case sensitive.");
        }

        return [.. CommandHandler.Commands
            .Where(command => (Types.Contains(command.Type) || IncludeIds.Contains(command.Name)) && !ExcludeIds.Contains(command.Name))
            .Select(static command => command.Name)];
    }
}
