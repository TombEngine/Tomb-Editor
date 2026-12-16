using System.Collections.Generic;
using Nickelony.Toolkit.KeyBindings;

namespace TombLib.Workbench.Keys;

/// <summary>
/// Declares the key bindings of one slice or module.
/// </summary>
/// <remarks>
/// The key binding catalog is fixed when <see cref="WorkbenchKeyBindings"/> is created, so every contributor declares its bindings
/// up front, also for the commands of modules that are activated later.
/// </remarks>
public interface IKeyBindingContributor
{
    /// <summary>Creates the key bindings of the slice.</summary>
    /// <param name="primary">The modifier that stands for Control on this platform, for the shortcuts that follow it.</param>
    /// <returns>The declarations.</returns>
    IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary);
}
