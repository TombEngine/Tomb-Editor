using System.Collections.Generic;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

/// <summary>
/// Supplies the commands of one slice or module to the <see cref="CommandHost"/>.
/// </summary>
/// <remarks>
/// <para>
/// A contributor is registered in the service collection and the host registers its commands when it is created. A command id
/// is <c>area.action</c> (T4), and the contributor name is the id of the slice that owns the commands, so a later removal
/// takes away exactly that batch.
/// </para>
/// <para>
/// The lifetime rule: the host resolves every contributor inside its own singleton factory, so a contributor is a singleton for
/// the life of the application (the palette, the commands of the workbench itself) and its constructor must not take the host, the
/// runner or a service that depends on them, because that would recurse into the factory that is resolving it. It receives an
/// <see cref="ICommandStateNotifier"/> in <see cref="CreateCommands"/> for what it needs from the host (the availability of its
/// commands changed), and a service that does depend on the host (the palette host, for <c>PaletteCommands</c>) is taken as a lazy
/// accessor and read when a command runs.
/// </para>
/// <para>
/// A slice that lives for one opened project is never a contributor (a scoped service captured by a singleton): it calls
/// <see cref="CommandHost.Register(string, IEnumerable{CommandDescriptor})"/> when its scope starts and disposes the handle with the
/// scope. The key binding catalog is fixed when the key bindings are created, so such a slice declares the default keys of every
/// command it can contribute up front through an <see cref="Keys.IKeyBindingContributor"/>, which is a singleton like this one.
/// </para>
/// </remarks>
public interface ICommandContributor
{
    /// <summary>Gets the id of the slice that owns the commands, such as <c>file</c> or <c>classicScript</c>.</summary>
    string Contributor { get; }

    /// <summary>Creates the commands of the slice.</summary>
    /// <param name="state">Tells the surfaces that the state of a command changed. The contributor may keep it.</param>
    /// <returns>The descriptors to register.</returns>
    IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state);
}
