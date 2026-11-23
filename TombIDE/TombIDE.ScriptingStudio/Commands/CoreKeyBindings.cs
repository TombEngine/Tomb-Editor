using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The default keys of the core commands (plan T47f; parity inventory 3a): the keys of the File menu, the Edit menu and the zoom, in the tier that suits each.
/// </summary>
/// <remarks>
/// <para>
/// One chord belongs to one command across both tiers (the workbench builds one catalog and refuses a chord that two commands declare), so the keys here
/// are chosen not to collide with the palette (Ctrl+Shift+P and F1, Ctrl+P, Ctrl+G for go to line, Ctrl+Shift+O, Ctrl+T), the navigation history
/// (Alt+Left, Alt+Right, Ctrl+K Ctrl+Q) and the tabs (Ctrl+Tab, Ctrl+Shift+Tab). The test <c>KeyCatalogTests</c> composes every declaration of the
/// studio with the palette on every platform profile and asks the catalog for every command.
/// </para>
/// <para>
/// The file commands are in the global tier and work from every pane. The editing keys are in the editor tier: they apply while an editor has the keyboard
/// focus (the find bar counts as part of the editor), so a text box elsewhere keeps its own keys. Alt+F4 is left to Windows, and F2, Delete and the other
/// keys that mean different things in different panes are left to the controls until their commands exist (the explorer of phase 7 builds its own with a
/// focus-dispatched command).
/// </para>
/// </remarks>
internal sealed class CoreKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		// The keys of the WinForms menus (Ctrl+N, Ctrl+S, Ctrl+Shift+S, and the editor's own Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+A, Ctrl+F, Ctrl+H).
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileNew, KeyScope.Global, primary.Stroke(KeyCode.N));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileOpen, KeyScope.Global, primary.Stroke(KeyCode.O));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileSave, KeyScope.Global, primary.Stroke(KeyCode.S));
		yield return new WorkbenchKeyBinding(StudioCommandIds.FileSaveAs, KeyScope.Global, []);
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileSaveAll, KeyScope.Global, primary.Stroke(KeyCode.S, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileClose, KeyScope.Global, primary.Stroke(KeyCode.W));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.FileCloseAll, KeyScope.Global, primary.Stroke(KeyCode.W, KeyModifiers.Shift));

		// Exit is Alt+F4, which Windows handles; it is declared without a key so the user can bind one.
		yield return new WorkbenchKeyBinding(StudioCommandIds.FileExit, KeyScope.Global, []);

		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditUndo, KeyScope.Editor, primary.Stroke(KeyCode.Z));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditRedo, KeyScope.Editor, primary.Stroke(KeyCode.Y), primary.Stroke(KeyCode.Z, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditCut, KeyScope.Editor, primary.Stroke(KeyCode.X));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditCopy, KeyScope.Editor, primary.Stroke(KeyCode.C));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditPaste, KeyScope.Editor, primary.Stroke(KeyCode.V));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditSelectAll, KeyScope.Editor, primary.Stroke(KeyCode.A));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditFind, KeyScope.Editor, primary.Stroke(KeyCode.F));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditReplace, KeyScope.Editor, primary.Stroke(KeyCode.H));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditFindNext, KeyScope.Editor, new KeyStroke(KeyCode.F3, KeyModifiers.None));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditFindPrevious, KeyScope.Editor, new KeyStroke(KeyCode.F3, KeyModifiers.Shift));

		// The language commands (T47b): the keys of Visual Studio Code, which the sample uses too.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditExpandSelection, KeyScope.Editor, new KeyStroke(KeyCode.Right, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditShrinkSelection, KeyScope.Editor, new KeyStroke(KeyCode.Left, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToTypeDefinition, KeyScope.Editor, primary.Stroke(KeyCode.F12, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToImplementation, KeyScope.Editor, primary.Stroke(KeyCode.F12));

		// No default key: WinForms had none, and the command is also in the Document menu.
		yield return new WorkbenchKeyBinding(StudioCommandIds.DocumentTrimTrailingWhitespace, KeyScope.Editor, []);
		yield return new WorkbenchKeyBinding(StudioCommandIds.DocumentReindent, KeyScope.Editor, []);

		// Ctrl+B sets a bookmark, as in WinForms; commenting out has no default key there either.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditToggleBookmark, KeyScope.Editor, primary.Stroke(KeyCode.B));
		yield return new WorkbenchKeyBinding(StudioCommandIds.DocumentCommentLines, KeyScope.Editor, []);
		yield return new WorkbenchKeyBinding(StudioCommandIds.DocumentUncommentLines, KeyScope.Editor, []);

		// F5 opens the include on the caret line, as in WinForms.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditOpenLink, KeyScope.Editor, new KeyStroke(KeyCode.F5, KeyModifiers.None));
		yield return new WorkbenchKeyBinding(StudioCommandIds.OptionsOpen, KeyScope.Global, []);

		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomIn, KeyScope.Editor, primary.Stroke(KeyCode.Equals));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomOut, KeyScope.Editor, primary.Stroke(KeyCode.Minus));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomReset, KeyScope.Editor, primary.Stroke(KeyCode.D0));

		// The commands that show and hide the panes have no key, and are declared so the user can bind one.
		foreach (string pane in StudioPaneIds.All)
			yield return new WorkbenchKeyBinding(StudioCommandIds.ViewPanePrefix + pane, KeyScope.Global, []);
	}
}
