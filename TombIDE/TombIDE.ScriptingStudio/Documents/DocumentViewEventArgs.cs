using System;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Describes an editor view of the session and the language binding that serves its file.
/// </summary>
/// <param name="View">The editor view.</param>
/// <param name="Binding">The binding that owns the file of the view, or <see langword="null"/> for a plain-text file.</param>
internal sealed class DocumentViewEventArgs(ScriptEditorView view, ActiveBinding? binding) : EventArgs
{
	/// <summary>
	/// Gets the editor view.
	/// </summary>
	public ScriptEditorView View { get; } = view;

	/// <summary>
	/// Gets the binding that owns the file of the view, or <see langword="null"/> for a plain-text file.
	/// </summary>
	public ActiveBinding? Binding { get; } = binding;
}
