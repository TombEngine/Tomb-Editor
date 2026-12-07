using Nickelony.CodeKit.Editor.Overview;
using System;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// The user settings that the editor host owns: what the text looks like, which typing aids are on and which features of the language
/// are drawn. The application changes them at run time through <see cref="ScriptEditorView.ApplySettings"/>, and every one of them
/// takes effect at once, without a new <see cref="ScriptEditorView.Attach"/>.
/// </summary>
/// <remarks>
/// <para>
/// A feature the language does not answer stays off whatever the setting says (the breadcrumbs and the sticky scroll need the
/// document symbols of the language), and an auto-closing switch only narrows the pairs of the language configuration: a language
/// that has no pair for a bracket never gets one from a setting. The labels that the inlay hints and the code lenses draw are off by
/// default (phase 8 of the redesign plan adds their settings page); so are the features that no current language answers (inline
/// completions, linked editing, inline values).
/// </para>
/// <para>
/// The defaults are those of the editors of the old studio. Not in this record, because the studio owns them (phase 8): the colour
/// theme (a <see cref="ScriptEditorView.Theme"/> assignment) and the IrisScript formatting options of the old <c>Tidy_*</c>
/// settings (options of the language). The IrisScript section separators and the Tomb1Main <c>AutoAddCommas</c> are behaviours of
/// one language and belong to its module (phase 6).
/// </para>
/// </remarks>
public sealed record ScriptEditorSettings
{
	/// <summary>
	/// Gets the settings a new editor starts with.
	/// </summary>
	public static ScriptEditorSettings Default { get; } = new();

	/// <summary>
	/// Gets the name of the font family of the text.
	/// </summary>
	public string FontFamily { get; init; } = "Consolas";

	/// <summary>
	/// Gets the size of the font in device-independent units; the zoom of the editor (Ctrl and the wheel) scales it and
	/// <see cref="ScriptEditorView.ResetZoom"/> returns to it.
	/// </summary>
	public double FontSize { get; init; } = 16.0;

	/// <summary>
	/// Gets how many steps the undo history of the editor keeps (the old editors allowed 16 to 1,024).
	/// </summary>
	public int UndoStackSize { get; init; } = 256;

	/// <summary>
	/// Gets a value indicating whether the completion list is offered, as you type and on request; off means that the editor asks the
	/// completion provider nothing.
	/// </summary>
	public bool AutocompleteEnabled { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the diagnostics of the language are underlined while you type; off means that the editor asks
	/// the diagnostics provider nothing, so there are no squiggles, no diagnostic in the hover and no quick fixes of a diagnostic.
	/// </summary>
	public bool LiveErrorUnderlining { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether typing <c>(</c> also types <c>)</c>, for a language whose configuration has that pair.
	/// </summary>
	public bool AutoCloseParentheses { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether typing <c>{</c> also types <c>}</c>, for a language whose configuration has that pair.
	/// </summary>
	public bool AutoCloseBraces { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether typing <c>[</c> also types <c>]</c>, for a language whose configuration has that pair.
	/// </summary>
	public bool AutoCloseBrackets { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether typing a quote also types the closing quote, for a language whose configuration has that pair.
	/// </summary>
	public bool AutoCloseQuotes { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether long lines wrap at the edge of the editor.
	/// </summary>
	public bool WordWrap { get; init; }

	/// <summary>
	/// Gets a value indicating whether the line of the caret is highlighted.
	/// </summary>
	public bool HighlightCurrentLine { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the line numbers are shown.
	/// </summary>
	public bool ShowLineNumbers { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether a space is drawn as a dot.
	/// </summary>
	public bool ShowVisualSpaces { get; init; }

	/// <summary>
	/// Gets a value indicating whether a tab is drawn as an arrow.
	/// </summary>
	public bool ShowVisualTabs { get; init; }

	/// <summary>
	/// Gets a value indicating whether inlay hints (parameter names, types) are asked for and drawn between the characters.
	/// </summary>
	public bool InlayHints { get; init; }

	/// <summary>
	/// Gets a value indicating whether code lenses (reference counts) are asked for and drawn above declarations. On by default.
	/// </summary>
	public bool CodeLenses { get; init; } = true;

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

	/// <summary>
	/// Gets a value indicating whether the Tab key inserts spaces by default; a document whose <c>.editorconfig</c> or text shows another
	/// style takes that one (see <see cref="DetectIndentation"/>). The old editors inserted a tab character.
	/// </summary>
	public bool InsertSpaces { get; init; }

	/// <summary>
	/// Gets the number of columns of one indentation level by default (1 to 8): the spaces of one indent, or the width of a tab.
	/// </summary>
	public int TabSize { get; init; } = 4;

	/// <summary>
	/// Gets a value indicating whether a document that opens takes the indentation its text shows (the style and the size are detected
	/// independently); what the text does not show takes <see cref="InsertSpaces"/> and <see cref="TabSize"/>.
	/// </summary>
	public bool DetectIndentation { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether vertical guides are drawn at each level of the leading whitespace, with the guide of the scope of the
	/// caret marked.
	/// </summary>
	public bool IndentationGuides { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the brackets are coloured by nesting depth and an unmatched one in the error colour.
	/// </summary>
	public bool BracketPairColorization { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the bracket that the caret touches and its partner are highlighted.
	/// </summary>
	public bool BracketPairHighlight { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether invisible characters, no-break spaces and bidirectional controls are drawn as boxes with their short
	/// name.
	/// </summary>
	public bool CharacterMarks { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the other occurrences of the word at the caret are marked when the language answers no document
	/// highlights of its own (a language with a server marks the symbol, not the word).
	/// </summary>
	public bool WordHighlight { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the strip beside the editor shows the whole document with the marks of the diagnostics, the find
	/// matches, the selection, the caret, the bookmarks and the changed lines.
	/// </summary>
	public bool OverviewRuler { get; init; } = true;

	/// <summary>
	/// Gets a value indicating whether the code minimap is drawn in front of the overview ruler. It needs <see cref="OverviewRuler"/>. The default is <see langword="true"/>.
	/// </summary>
	public bool Minimap { get; init; } = true;

	/// <summary>
	/// Gets how the code minimap looks and when it shows: the shape of the characters, the use of the height, the slider and the scale. The default keeps the minimap in a narrow editor
	/// (<see cref="MinimapVisibilityMode.Always"/>) and draws blocks, one pixel for each character.
	/// </summary>
	public MinimapOptions MinimapOptions { get; init; } = new() { Visibility = MinimapVisibilityMode.Always };
}
