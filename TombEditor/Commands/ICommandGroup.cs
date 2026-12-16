#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands;

/// <summary>
/// A command contributor that declares the ids of legacy commands itself, so that <see cref="LegacyCommandContributor"/> leaves them out and each id is declared once.
/// </summary>
/// <remarks>
/// A group is a contributor of the host (<see cref="Nickelony.Toolkit.Commands.CommandDescriptor"/> source) that moved the commands of one part of the legacy table to the suite architecture:
/// it declares the legacy id of each of its commands (the id that the menu, the toolbar, the keys and the characterization goldens keep) and the new <c>area.action</c> ids of their cores. The
/// legacy contributor asks every registered group which ids it holds, so a group never has to be removed from the legacy table and the catalog never holds an id twice. Register a group with
/// <see cref="CommandGroupServiceCollectionExtensions.AddCommandGroup{TGroup}"/>, which makes one instance serve both interfaces.
/// </remarks>
public interface ICommandGroup
{
    /// <summary>Gets the names of the legacy commands that the group declares; they are ids of the host too.</summary>
    IReadOnlyCollection<string> ClaimedIds { get; }
}
