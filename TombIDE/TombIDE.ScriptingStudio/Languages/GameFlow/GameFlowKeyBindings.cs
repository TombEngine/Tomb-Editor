using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Languages.GameFlow;

/// <summary>
/// The commands of the GameFlow module have no default keys; they are declared up front (the key catalog is fixed when it is first created) so the user can bind
/// one.
/// </summary>
internal sealed class GameFlowKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return new WorkbenchKeyBinding(GameFlowCommandIds.OpenManual, KeyScope.Global, []);
		yield return new WorkbenchKeyBinding(GameFlowCommandIds.OpenExtraCommandsManual, KeyScope.Global, []);
	}
}
