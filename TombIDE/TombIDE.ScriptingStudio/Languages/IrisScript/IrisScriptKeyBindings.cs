using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The default keys of the IrisScript commands, declared up front (the key catalog is fixed when it is first created) although the module activates later.
/// </summary>
internal sealed class IrisScriptKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		// WinForms: Ctrl+F5 for the new file at the caret. F1, which WinForms gave to "type first available ID", is the command palette here, so that command has no
		// default key until the user binds one.
		yield return WorkbenchKeyBinding.Create(IrisScriptCommandIds.NewInclude, KeyScope.Editor, primary.Stroke(KeyCode.F5));
		yield return new WorkbenchKeyBinding(IrisScriptCommandIds.TypeFirstAvailableId, KeyScope.Editor, []);
		yield return new WorkbenchKeyBinding(IrisScriptCommandIds.OpenManual, KeyScope.Global, []);
	}
}
