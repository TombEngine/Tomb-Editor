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

		// Close all editors is the chord of VS Code (Ctrl+K Ctrl+W); Ctrl+Shift+W of the classic TombIDE is "close window" in VS Code and Visual Studio (key audit, phase 8).
		yield return Chord(StudioCommandIds.FileCloseAll, KeyScope.Global, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.W));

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
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditFindAll, KeyScope.Editor, new KeyStroke(KeyCode.Enter, KeyModifiers.Alt));

		// Shift+Alt+R reveals the project folder, as in VS Code (owner rule of 2026-11-23: F3 is Find Next). The studio binds it itself: a key of the WPF window that carries Alt never reaches the
		// form of the host (the real exe showed it), so the host key of FormMain serves the other tabs of TombIDE only.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ExplorerOpenProjectFolder, KeyScope.Global, new KeyStroke(KeyCode.R, KeyModifiers.Shift | KeyModifiers.Alt));

		// The language commands (T47b): the keys of Visual Studio Code, which the sample uses too.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditExpandSelection, KeyScope.Editor, new KeyStroke(KeyCode.Right, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditShrinkSelection, KeyScope.Editor, new KeyStroke(KeyCode.Left, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToDefinition, KeyScope.Editor, new KeyStroke(KeyCode.F12, KeyModifiers.None));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToTypeDefinition, KeyScope.Editor, primary.Stroke(KeyCode.F12, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToImplementation, KeyScope.Editor, primary.Stroke(KeyCode.F12));

		// The keys of VS Code for the document commands that WinForms gave no key: format document is Shift+Alt+F, trim trailing whitespace Ctrl+K Ctrl+X, comment and uncomment the
		// lines Ctrl+K Ctrl+C and Ctrl+K Ctrl+U (Visual Studio too).
		yield return Chord(StudioCommandIds.DocumentTrimTrailingWhitespace, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.X));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.DocumentReindent, KeyScope.Editor, new KeyStroke(KeyCode.F, KeyModifiers.Shift | KeyModifiers.Alt));
		yield return Chord(StudioCommandIds.DocumentCommentLines, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.C));
		yield return Chord(StudioCommandIds.DocumentUncommentLines, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.U));

		// A bookmark is Ctrl+K Ctrl+K in Visual Studio; Ctrl+B of the classic TombIDE is "toggle the side bar" in VS Code (key audit, phase 8).
		yield return Chord(StudioCommandIds.EditToggleBookmark, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.K));
		yield return Chord(StudioCommandIds.EditNextBookmark, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.N));
		yield return Chord(StudioCommandIds.EditPreviousBookmark, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.P));
		yield return Chord(StudioCommandIds.EditClearBookmarks, KeyScope.Editor, primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.L));

		// F5 opens the include on the caret line, as in WinForms.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditOpenLink, KeyScope.Editor, new KeyStroke(KeyCode.F5, KeyModifiers.None));

		// Settings are Ctrl+Comma in VS Code and Visual Studio.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.OptionsOpen, KeyScope.Global, primary.Stroke(KeyCode.Comma));

		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomIn, KeyScope.Editor, primary.Stroke(KeyCode.Equals));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomOut, KeyScope.Editor, primary.Stroke(KeyCode.Minus));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewZoomReset, KeyScope.Editor, primary.Stroke(KeyCode.D0));

		// F6 and Shift+F6 cycle the focus through the parts of the window, as Visual Studio Code, Windows Explorer and the browsers do (the key is free in every tier of the catalog;
		// the Classic preset of WinForms keys had none).
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewFocusNextPart, KeyScope.Global, new KeyStroke(KeyCode.F6, KeyModifiers.None));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.ViewFocusPreviousPart, KeyScope.Global, new KeyStroke(KeyCode.F6, KeyModifiers.Shift));

		// The commands that show and hide the panes: the keys of VS Code for the Explorer, the Problems and the Output; the other panes have none, and are declared so the
		// user can bind one.
		foreach (string pane in StudioPaneIds.All)
		{
			KeyStroke? stroke = pane switch
			{
				StudioPaneIds.Explorer => primary.Stroke(KeyCode.E, KeyModifiers.Shift),
				StudioPaneIds.Problems => primary.Stroke(KeyCode.M, KeyModifiers.Shift),
				StudioPaneIds.Output => primary.Stroke(KeyCode.U, KeyModifiers.Shift),
				_ => null
			};

			yield return stroke is { } key
				? WorkbenchKeyBinding.Create(StudioCommandIds.ViewPanePrefix + pane, KeyScope.Global, key)
				: new WorkbenchKeyBinding(StudioCommandIds.ViewPanePrefix + pane, KeyScope.Global, []);
		}
	}

	// A chord of two strokes (Ctrl+K, then another).
	private static WorkbenchKeyBinding Chord(string commandId, KeyScope scope, params KeyStroke[] strokes)
		=> new(commandId, scope, [new KeyChord(strokes)]);
}
