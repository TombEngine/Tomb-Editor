#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands;

/// <summary>
/// A command contributor that declares commands of the command table (<see cref="CommandHandler"/>): the ids that it claims.
/// </summary>
/// <remarks>
/// A group is a contributor of the host (<see cref="Nickelony.Toolkit.Commands.CommandDescriptor"/> source) that declares the commands of one part of the command table: the interactive id of each of
/// its commands (the id that the menu, the toolbar, the keys and the characterization goldens keep) and the new <c>area.action</c> ids of their cores. Every entry of the table is claimed by
/// exactly one registered group, so the catalog holds every entry once; an entry that no group claims is in no catalog. Register a group with
/// <see cref="CommandGroupServiceCollectionExtensions.AddCommandGroup{TGroup}"/>, which makes one instance serve both interfaces.
/// </remarks>
public interface ICommandGroup
{
    /// <summary>Gets the names of the interactive commands that the group declares; they are ids of the host too.</summary>
    IReadOnlyCollection<string> ClaimedIds { get; }
}
