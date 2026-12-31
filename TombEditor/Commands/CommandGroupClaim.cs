#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands that a command group declares: every command of some types of <see cref="CommandType"/>, plus single commands of other types, minus single commands.
/// </summary>
/// <remarks>
/// A group is not tied to one type. The commands of a group often cut across the types (Delete and SelectAll are typed Edit and belong with the objects), so a group says what it holds by types and by
/// names. AddPortal is typed Geometry and stays with the Geometry group. Two groups must not claim one id: the catalog refuses it when the host is built.
/// </remarks>
/// <param name="Types">The types whose commands are claimed.</param>
/// <param name="IncludeIds">The names of single commands that are claimed whatever their type.</param>
/// <param name="ExcludeIds">The names of single commands that are not claimed, although their type is.</param>
public sealed record CommandGroupClaim(IReadOnlyCollection<CommandType> Types, IReadOnlyCollection<string> IncludeIds, IReadOnlyCollection<string> ExcludeIds)
{
    /// <summary>Gets the claim of no interactive command, for a group that names its commands one by one.</summary>
    public static CommandGroupClaim None { get; } = new([], [], []);

    /// <summary>Makes a claim of every command of some types.</summary>
    /// <param name="types">The types.</param>
    /// <returns>The claim.</returns>
    public static CommandGroupClaim OfTypes(params CommandType[] types)
        => new(types, [], []);

    /// <summary>Adds single commands to the claim.</summary>
    /// <param name="ids">The names of the interactive commands.</param>
    /// <returns>The new claim.</returns>
    public CommandGroupClaim Including(params string[] ids)
        => this with { IncludeIds = [.. IncludeIds, .. ids] };

    /// <summary>Takes single commands out of the claim.</summary>
    /// <param name="ids">The names of the interactive commands.</param>
    /// <returns>The new claim.</returns>
    public CommandGroupClaim Excluding(params string[] ids)
        => this with { ExcludeIds = [.. ExcludeIds, .. ids] };

    /// <summary>
    /// Finds the commands of the command table that the claim holds, in the order of the table.
    /// </summary>
    /// <returns>The commands.</returns>
    /// <exception cref="InvalidOperationException">
    /// An included or an excluded name is not a command of the table (a typo), an included command is claimed by its type already, an excluded command has a type that is not claimed, or a name is both
    /// included and excluded. Each of these claims nothing that the group did not claim anyway, so it is a mistake.
    /// </exception>
    public IReadOnlyList<CommandObj> Resolve()
    {
        Dictionary<string, CommandObj> table = CommandHandler.Commands.ToDictionary(static command => command.Name, StringComparer.Ordinal);

        foreach (string id in IncludeIds.Concat(ExcludeIds))
        {
            if (!table.ContainsKey(id))
                throw new InvalidOperationException($"The command group names '{id}', which is not a command of the command table. The names are case sensitive.");
        }

        foreach (string id in IncludeIds)
        {
            if (Types.Contains(table[id].Type))
                throw new InvalidOperationException($"The command group includes '{id}', but it claims the type {table[id].Type} already.");

            if (ExcludeIds.Contains(id))
                throw new InvalidOperationException($"The command group includes and excludes '{id}'.");
        }

        foreach (string id in ExcludeIds)
        {
            if (!Types.Contains(table[id].Type))
                throw new InvalidOperationException($"The command group excludes '{id}', but it does not claim the type {table[id].Type}.");
        }

        return [.. CommandHandler.Commands.Where(command => (Types.Contains(command.Type) || IncludeIds.Contains(command.Name)) && !ExcludeIds.Contains(command.Name))];
    }
}
