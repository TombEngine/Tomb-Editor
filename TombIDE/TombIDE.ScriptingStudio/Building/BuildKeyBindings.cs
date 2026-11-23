using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// The default key of the Build command: F9, as in WinForms.
/// </summary>
internal sealed class BuildKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.BuildRun, KeyScope.Global, new KeyStroke(KeyCode.F9, KeyModifiers.None));
	}
}
