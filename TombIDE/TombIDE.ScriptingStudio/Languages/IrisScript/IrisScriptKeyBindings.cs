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
		// WinForms: Ctrl+F5 for the new file at the caret and F1 for "type first available ID", which TRNG scripters know by heart (owner round 6, F101). F1 belongs to this command alone: the
		// Quick Pick has Ctrl+Shift+P. The editor tier takes the key only while the command can run, so in an editor of another language F1 is left to the control.
		yield return WorkbenchKeyBinding.Create(IrisScriptCommandIds.NewInclude, KeyScope.Editor, primary.Stroke(KeyCode.F5));
		yield return WorkbenchKeyBinding.Create(IrisScriptCommandIds.TypeFirstAvailableId, KeyScope.Editor, new KeyStroke(KeyCode.F1, KeyModifiers.None));
		yield return new WorkbenchKeyBinding(IrisScriptCommandIds.OpenManual, KeyScope.Global, []);
	}
}
