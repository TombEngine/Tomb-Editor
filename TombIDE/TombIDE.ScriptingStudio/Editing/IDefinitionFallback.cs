using System.Threading.Tasks;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// What Go to Definition falls back to where the language has no definition at the caret: the Script Catalog gives the entry of a ClassicScript command, which is
/// no definition in a file but has a description (F12 on a command opened its description in WinForms).
/// </summary>
/// <remarks>
/// A slice that has such a place registers one of these; the command of the editor asks every one in turn, so a composition without the slice still has Go to
/// Definition for the languages that serve definitions, Lua among them.
/// </remarks>
internal interface IDefinitionFallback
{
	/// <summary>
	/// Tells whether the fallback can answer for the active document, so the command is not offered for a language that nothing serves.
	/// </summary>
	/// <param name="view">The active editor.</param>
	/// <returns><see langword="true"/> when <see cref="GoToAsync"/> has something to show for the document of the editor.</returns>
	bool CanServe(ScriptEditorView view);

	/// <summary>
	/// Shows what stands for the definition at the caret.
	/// </summary>
	/// <param name="view">The active editor.</param>
	/// <returns><see langword="true"/> when something was shown.</returns>
	Task<bool> GoToAsync(ScriptEditorView view);
}
