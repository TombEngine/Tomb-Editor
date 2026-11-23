using System;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// The user settings that change what an editor does with the features of its language. The application changes them at run
/// time through <see cref="ScriptEditorView.ApplySettings"/>.
/// </summary>
/// <remarks>
/// A feature the language does not answer stays off whatever the setting says (the breadcrumbs and the sticky scroll need the
/// document symbols of the language). The labels that the inlay hints and the code
/// lenses draw are off by default (phase 8 of the redesign plan adds their settings page); so are the features that no
/// current language answers (inline completions, linked editing, inline values).
/// </remarks>
public sealed record ScriptEditorSettings
{
	/// <summary>
	/// Gets the settings a new editor starts with.
	/// </summary>
	public static ScriptEditorSettings Default { get; } = new();

	/// <summary>
	/// Gets a value indicating whether inlay hints (parameter names, types) are asked for and drawn between the characters.
	/// </summary>
	public bool InlayHints { get; init; }

	/// <summary>
	/// Gets a value indicating whether code lenses (reference counts) are asked for and drawn above declarations.
	/// </summary>
	public bool CodeLenses { get; init; }

	/// <summary>
	/// Gets a value indicating whether inline completions are asked for and drawn as faded text after the caret.
	/// </summary>
	public bool InlineCompletions { get; init; }

	/// <summary>
	/// Gets a value indicating whether an edit of a name goes into the occurrences that change with it.
	/// </summary>
	public bool LinkedEditing { get; init; }

	/// <summary>
	/// Gets a value indicating whether the values of a stopped debugger are drawn at the ends of lines.
	/// </summary>
	public bool InlineValues { get; init; }

	/// <summary>
	/// Gets a value indicating whether a swatch is drawn in front of each color that the language finds.
	/// </summary>
	public bool DocumentColors { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether pasted lines are indented to the line they are pasted into.
	/// </summary>
	public bool PasteReindent { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the bar above the editor shows the path of the caret through the symbols of the language
	/// (file, section, command).
	/// </summary>
	public bool Breadcrumbs { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the headers of the scopes around the first visible line (a section, a function) stay pinned
	/// at the top of the view while the text scrolls under them.
	/// </summary>
	public bool StickyScroll { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether Ctrl and the mouse wheel change the font size of the editor; when it is off the wheel scrolls.
	/// </summary>
	public bool WheelZoom { get; init; } = true;

	/// <summary>
	/// Gets how long the pointer rests over a name before its hover shows, or <see langword="null"/> for the library default.
	/// </summary>
	public TimeSpan? HoverDelay { get; init; }
}
