using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The default keys of the editing commands of the quality-of-life slice (owner feedback 2), in the editor tier, with the keys of Visual Studio Code.
/// </summary>
/// <remarks>
/// One chord belongs to one command across both tiers, so the keys avoid the core keys (<c>CoreKeyBindings</c>), the palette (Ctrl+Shift+P, Ctrl+P, Ctrl+G,
/// Ctrl+Shift+O, Ctrl+T), the history (Alt+Left, Alt+Right, Ctrl+K Ctrl+Q) and the tabs; <c>KeyCatalogTests</c> composes every declaration and asks the catalog for each command.
/// </remarks>
internal sealed class EditorKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		// Go to the matching bracket is Ctrl+Shift+Backslash in VS Code.
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditGoToBracket, KeyScope.Editor, primary.Stroke(KeyCode.Backslash, KeyModifiers.Shift));

		// Ctrl+Space opens the completion list on request, as in VS Code and in every classic editor of TombIDE (IrisScript, GameFlow and TRX had it).
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditTriggerCompletion, KeyScope.Editor, primary.Stroke(KeyCode.Space));

		// The line commands: copy a line with Shift+Alt+Up and Down, move it with Alt+Up and Down, delete it with Ctrl+Shift+K, start a line with Ctrl+Enter and Ctrl+Shift+Enter.
		// Join, sort, reverse, remove duplicates and change case have no key in VS Code, and are declared so the user can bind one.
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditDuplicateLineUp, KeyScope.Editor, new KeyStroke(KeyCode.Up, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditDuplicateLineDown, KeyScope.Editor, new KeyStroke(KeyCode.Down, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditMoveLineUp, KeyScope.Editor, new KeyStroke(KeyCode.Up, KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditMoveLineDown, KeyScope.Editor, new KeyStroke(KeyCode.Down, KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditDeleteLine, KeyScope.Editor, primary.Stroke(KeyCode.K, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditInsertLineBelow, KeyScope.Editor, primary.Stroke(KeyCode.Enter));
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.EditInsertLineAbove, KeyScope.Editor, primary.Stroke(KeyCode.Enter, KeyModifiers.Shift));

		string[] withoutKey =
		[
			EditorCommandIds.EditJoinLines,
			EditorCommandIds.EditSortLinesAscending,
			EditorCommandIds.EditSortLinesDescending,
			EditorCommandIds.EditReverseLines,
			EditorCommandIds.EditRemoveDuplicateLines,
			EditorCommandIds.EditToggleCase
		];

		foreach (string id in withoutKey)
			yield return new WorkbenchKeyBinding(id, KeyScope.Editor, []);

		// Word wrap is Alt+Z in VS Code; the other toggles of the view have no key and are declared for the user.
		yield return WorkbenchKeyBinding.Create(EditorCommandIds.ViewToggleWordWrap, KeyScope.Editor, new KeyStroke(KeyCode.Z, KeyModifiers.Alt));

		string[] togglesWithoutKey =
		[
			EditorCommandIds.ViewToggleRenderWhitespace,
			EditorCommandIds.ViewToggleIndentationGuides,
			EditorCommandIds.ViewToggleScrollMap,
			EditorCommandIds.ViewToggleMinimap
		];

		foreach (string id in togglesWithoutKey)
			yield return new WorkbenchKeyBinding(id, KeyScope.Global, []);
	}
}
