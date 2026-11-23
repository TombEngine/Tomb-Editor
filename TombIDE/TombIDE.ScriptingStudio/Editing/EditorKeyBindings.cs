using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The default keys of the editing commands of the quality-of-life slice (owner feedback 2), in the editor tier, with the keys of Visual Studio Code.
/// </summary>
/// <remarks>
/// One chord belongs to one command across both tiers, so the keys avoid the core keys (<c>CoreKeyBindings</c>), the palette (Ctrl+Shift+P, F1, Ctrl+P, Ctrl+G,
/// Ctrl+Shift+O, Ctrl+T), the history (Alt+Left, Alt+Right, Ctrl+K Ctrl+Q) and the tabs; <c>KeyCatalogTests</c> composes every declaration and asks the catalog for each command.
/// </remarks>
internal sealed class EditorKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		// Go to the matching bracket is Ctrl+Shift+Backslash in VS Code.
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditGoToBracket, KeyScope.Editor, primary.Stroke(KeyCode.Backslash, KeyModifiers.Shift));
	}
}
