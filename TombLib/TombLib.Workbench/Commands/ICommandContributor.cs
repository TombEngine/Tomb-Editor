using System.Collections.Generic;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

/// <summary>
/// Supplies the commands of one slice or module to the <see cref="CommandHost"/>.
/// </summary>
/// <remarks>
/// A contributor is registered in the service collection and the host registers its commands when it is created. A command id
/// is <c>area.action</c> (T4), and the contributor name is the id of the slice that owns the commands, so a later removal
/// takes away exactly that batch.
/// </remarks>
public interface ICommandContributor
{
    /// <summary>Gets the id of the slice that owns the commands, such as <c>file</c> or <c>classicScript</c>.</summary>
    string Contributor { get; }

    /// <summary>Creates the commands of the slice.</summary>
    /// <returns>The descriptors to register.</returns>
    IEnumerable<CommandDescriptor> CreateCommands();
}
