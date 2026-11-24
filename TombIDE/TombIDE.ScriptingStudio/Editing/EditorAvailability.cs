using System;
using System.Windows;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// Why a command of the editor text cannot run now (owner feedback 2 review): no editor is active, the editor is read-only, or the keyboard focus is in a box of the editor
/// (the find bar, a rename box) whose own keys the stroke belongs to.
/// </summary>
/// <remarks>
/// <para>
/// The keys of the editor tier are dispatched from the whole editor view, find bar included, and a stroke is consumed whenever its command is available. A command of the
/// text (the line commands, Go to Bracket, the indentation commands) is therefore unavailable while the focus is in a control of the view other than the text area, so
/// Ctrl+Enter reaches the find box and Alt+Up and Down its history, as VS Code limits these commands to the focus in the text.
/// </para>
/// <para>
/// Only a focus inside the view counts: a menu, the palette or another pane has the focus while a command is chosen there, and the command then acts on the active editor.
/// A key of the editor tier never arrives from a control outside the editor anyway.
/// </para>
/// </remarks>
/// <param name="documents">The documents whose active editor the commands act on.</param>
/// <param name="localization">The texts of the reasons.</param>
internal sealed class EditorAvailability(DocumentSession documents, ILocalizationService localization)
{
	/// <summary>
	/// Gets or sets how the element that has the keyboard focus is read; the default is the keyboard focus of WPF. A test that cannot take the focus of the system (a window
	/// behind another program never gets it) sets another reader.
	/// </summary>
	internal Func<IInputElement?> FocusedElement { get; set; } = static () => Keyboard.FocusedElement;

	/// <summary>
	/// Gets the reason that no editor is active, or <see langword="null"/> when one is.
	/// </summary>
	/// <returns>The reason, or <see langword="null"/>.</returns>
	public string? NoEditor()
		=> documents.ActiveView is null ? localization["~TombIDE.Edit.NoEditor"] : null;

	/// <summary>
	/// Gets the reason that a command of the text of the active editor cannot run: no editor, or the focus is in a box of the editor.
	/// </summary>
	/// <returns>The reason, or <see langword="null"/> when the command can run.</returns>
	public string? Text()
		=> NoEditor() ?? OutsideText();

	/// <summary>
	/// Gets the reason that a command that changes the text of the active editor cannot run: <see cref="Text"/>, or the editor is read-only.
	/// </summary>
	/// <returns>The reason, or <see langword="null"/> when the command can run.</returns>
	public string? Edit()
		=> NoEditor() ?? ReadOnly() ?? OutsideText();

	/// <summary>
	/// Gets the reason that a conversion that changes the text, and is chosen from a menu, cannot run: no editor, or the editor is read-only.
	/// </summary>
	/// <returns>The reason, or <see langword="null"/> when the conversion can run.</returns>
	public string? Conversion()
		=> NoEditor() ?? ReadOnly();

	private string? ReadOnly()
		=> documents.ActiveView is { Editor.IsReadOnly: true } ? localization["~TombIDE.Edit.ReadOnly"] : null;

	private string? OutsideText()
		=> documents.ActiveView is { } view && IsFocusOutsideText(view) ? localization["~TombIDE.Edit.TextFocus"] : null;

	private bool IsFocusOutsideText(ScriptEditorView view)
		=> FocusedElement() is DependencyObject focused
			&& focused.IsDescendantOf(view)
			&& !focused.IsDescendantOf(view.Editor.TextArea);
}
