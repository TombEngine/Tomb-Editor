using Nickelony.CodeKit.Editor.Overview;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The settings of the text editor (plan phase 8, parity inventory section 9; T47b and T47f): what <see cref="ScriptEditorSettings"/> already applies live to every
/// view. One set serves every language of the workspace: the studio has no copy of the options for each language, as VS Code has none, and a user who wants another
/// font for the project writes it to the project file of the settings.
/// </summary>
/// <remarks>
/// The ids are the keys in <c>ScriptingStudioSettings.json</c> and <c>.tide\settings.json</c>; the defaults are the ones of <see cref="ScriptEditorSettings"/>, which the
/// WinForms editors had (Consolas, 16 points, 256 undo steps, live error underlining and the auto closing of brackets on), except the inlay hints and the code lenses, which
/// are off: they show only what a language server sends.
/// </remarks>
public static class EditorSettings
{
	private const string Font = "Editor/Font";
	private const string View = "Editor/View";
	private const string Typing = "Editor/Typing";
	private const string Features = "Editor/Features";
	private const string Indentation = "Editor/Indentation";
	private const string Saving = "Editor/Saving";
	private const string MinimapGroup = "Editor/Minimap";

	// The stored values of the two lists of the minimap: the texts of the files, which the Options window shows through the labels of the string table.
	private static readonly string[] s_minimapSizes = ["proportional", "fill", "fit"];
	private static readonly string[] s_minimapSliders = ["always", "mouseOver"];

	// The scale of the minimap that its options accept (a cell is that many device-independent pixels wide).
	private const double MinimapScaleMinimum = 0.5;
	private const double MinimapScaleMaximum = 3.0;

	public static SettingDescriptor<string> FontFamily { get; } = new(
		"editor.fontFamily",
		Font,
		ScriptEditorSettings.Default.FontFamily,
		Text("editor.fontFamily", "Title", "Font family"),
		Text("editor.fontFamily", "Description", "The font of the script editors. A fixed-width font keeps the columns of a script aligned."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Font(),
		static value => string.IsNullOrWhiteSpace(value) ? "The font family cannot be empty." : null);

	public static SettingDescriptor<double> FontSize { get; } = new(
		"editor.fontSize",
		Font,
		ScriptEditorSettings.Default.FontSize,
		Text("editor.fontSize", "Title", "Font size"),
		Text("editor.fontSize", "Description", "The size of the editor text in points (8 to 36). Ctrl and the mouse wheel change it for a moment, and Ctrl+0 resets that."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Range(8.0, 36.0, 1.0),
		static value => value is >= 8.0 and <= 36.0 ? null : "The font size is between 8 and 36.");

	public static SettingDescriptor<int> UndoStackSize { get; } = new(
		"editor.undoStackSize",
		Typing,
		ScriptEditorSettings.Default.UndoStackSize,
		Text("editor.undoStackSize", "Title", "Undo steps"),
		Text("editor.undoStackSize", "Description", "How many steps of one editor Undo can take back (16 to 1,024)."),
		SettingScopes.User,
		new SettingEditorHint.Range(16.0, 1024.0, 16.0),
		static value => value is >= 16 and <= 1024 ? null : "The count of undo steps is between 16 and 1,024.");

	public static SettingDescriptor<bool> WordWrap { get; } = Flag("editor.wordWrap", View, ScriptEditorSettings.Default.WordWrap, "Word wrap", "Continues a long line on the next row of the editor, instead of scrolling sideways.");

	public static SettingDescriptor<bool> LineNumbers { get; } = Flag("editor.lineNumbers", View, ScriptEditorSettings.Default.ShowLineNumbers, "Line numbers", "Shows the line numbers beside the text.");

	public static SettingDescriptor<bool> HighlightCurrentLine { get; } = Flag("editor.highlightCurrentLine", View, ScriptEditorSettings.Default.HighlightCurrentLine, "Highlight the current line", "Gives the line of the caret a background.");

	public static SettingDescriptor<bool> VisualSpaces { get; } = Flag("editor.visualSpaces", View, ScriptEditorSettings.Default.ShowVisualSpaces, "Show spaces", "Draws a dot for each space.");

	public static SettingDescriptor<bool> VisualTabs { get; } = Flag("editor.visualTabs", View, ScriptEditorSettings.Default.ShowVisualTabs, "Show tabs", "Draws an arrow for each tab.");

	public static SettingDescriptor<bool> WheelZoom { get; } = Flag("editor.wheelZoom", View, ScriptEditorSettings.Default.WheelZoom, "Zoom with Ctrl and the mouse wheel", "Ctrl and the mouse wheel change the size of the text of an editor.");

	public static SettingDescriptor<bool> OverviewRuler { get; } = Flag("editor.overviewRuler", View, ScriptEditorSettings.Default.OverviewRuler, "Scroll map", "Shows a strip beside the editor that maps the whole file: the errors and warnings, the matches of Find, the selection, the caret line, the bookmarks and the changed lines. A click or a drag in it scrolls the editor.");

	public static SettingDescriptor<bool> Minimap { get; } = Flag("editor.minimap", View, ScriptEditorSettings.Default.Minimap, "Minimap", "Draws a small picture of the code, in the colors of the syntax, in front of the scroll map. It needs the scroll map.");

	public static SettingDescriptor<bool> MinimapHideWhenNarrow { get; } = Flag("editor.minimap.hideWhenNarrow", MinimapGroup, false, "Hide in a narrow editor", "Hides the minimap when the editor is too narrow to leave it room. Off keeps it always, however narrow the editor is.");

	public static SettingDescriptor<bool> MinimapRenderCharacters { get; } = Flag("editor.minimap.renderCharacters", MinimapGroup, false, "Draw the characters", "Draws the shape of each character in the minimap instead of a block. It does not change the width: a cell is as wide as the scale in both modes. The shapes read clearly from about scale 2.");

	public static SettingDescriptor<string> MinimapSize { get; } = new(
		"editor.minimap.size",
		MinimapGroup,
		s_minimapSizes[0],
		Text("editor.minimap.size", "Title", "Size"),
		Text("editor.minimap.size", "Description", "How much of its height the minimap uses. Proportional keeps the size of every line, so a long file shows a window that scrolls with the editor. Fill and Fit show the whole file by drawing every n-th line of a long one; Fill also spaces out the lines of a short one."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Choice(s_minimapSizes, Labels("editor.minimap.size", s_minimapSizes, "Proportional", "Fill", "Fit")),
		static value => s_minimapSizes.Contains(value, StringComparer.Ordinal) ? null : "The size of the minimap is proportional, fill or fit.");

	public static SettingDescriptor<string> MinimapSlider { get; } = new(
		"editor.minimap.slider",
		MinimapGroup,
		s_minimapSliders[0],
		Text("editor.minimap.slider", "Title", "Show the slider"),
		Text("editor.minimap.slider", "Description", "When the minimap draws the slider that marks the part of the file the editor shows: always, or only while the pointer is over the minimap."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Choice(s_minimapSliders, Labels("editor.minimap.slider", s_minimapSliders, "Always", "Only while the pointer is over it")),
		static value => s_minimapSliders.Contains(value, StringComparer.Ordinal) ? null : "The slider of the minimap is always or mouseOver.");

	public static SettingDescriptor<double> MinimapScale { get; } = new(
		"editor.minimap.scale",
		MinimapGroup,
		1.0,
		Text("editor.minimap.scale", "Title", "Scale"),
		Text("editor.minimap.scale", "Description", "How wide a cell of the minimap is, in device-independent pixels (0.5 to 3, in steps of 0.25), the same with blocks and with characters. The minimap is as many times wider (its width is the number of columns times the scale) and, with the Proportional size, as many times taller for the same lines. The shapes of characters read clearly from about scale 2."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Range(MinimapScaleMinimum, MinimapScaleMaximum, 0.25),
		static value => value is >= MinimapScaleMinimum and <= MinimapScaleMaximum ? null : "The scale of the minimap is between 0.5 and 3.");

	public static SettingDescriptor<bool> IndentationGuides { get; } = Flag("editor.indentationGuides", View, ScriptEditorSettings.Default.IndentationGuides, "Indentation guides", "Draws a vertical line at each level of the indentation, and marks the line of the block that the caret is in.");

	public static SettingDescriptor<bool> BracketPairColorization { get; } = Flag("editor.bracketPairColorization", View, ScriptEditorSettings.Default.BracketPairColorization, "Color the brackets by depth", "Gives each level of nested brackets its own color, and an unmatched bracket the color of an error. A file of more than 200,000 characters gets no colors.");

	public static SettingDescriptor<bool> BracketPairHighlight { get; } = Flag("editor.bracketPairHighlight", View, ScriptEditorSettings.Default.BracketPairHighlight, "Highlight the matching bracket", "Marks the bracket next to the caret and its partner. A file of more than 200,000 characters gets no marks.");

	public static SettingDescriptor<bool> CharacterMarks { get; } = Flag("editor.characterMarks", View, ScriptEditorSettings.Default.CharacterMarks, "Show invisible characters", "Draws a box with a short name for a character that cannot be seen (a zero-width space, a no-break space, a text direction control), so it is not mistaken for nothing.");

	public static SettingDescriptor<bool> WordHighlight { get; } = Flag("editor.wordHighlight", View, ScriptEditorSettings.Default.WordHighlight, "Highlight the word at the caret", "Marks the other places of the word that the caret is in. A language that has a language server marks the symbol instead. A file of more than 200,000 characters gets no marks.");

	public static SettingDescriptor<bool> Autocomplete { get; } = Flag("editor.autocomplete", Typing, ScriptEditorSettings.Default.AutocompleteEnabled, "Completion", "Offers a list of completions while you type.");

	public static SettingDescriptor<bool> LiveErrors { get; } = Flag("editor.liveErrors", Typing, ScriptEditorSettings.Default.LiveErrorUnderlining, "Underline errors while typing", "Underlines the errors and warnings of the language in the text as the language service reports them.");

	public static SettingDescriptor<bool> AutoCloseParentheses { get; } = Flag("editor.autoClose.parentheses", Typing, ScriptEditorSettings.Default.AutoCloseParentheses, "Close parentheses", "Types the closing ) when you type (.");

	public static SettingDescriptor<bool> AutoCloseBraces { get; } = Flag("editor.autoClose.braces", Typing, ScriptEditorSettings.Default.AutoCloseBraces, "Close braces", "Types the closing } when you type {.");

	public static SettingDescriptor<bool> AutoCloseBrackets { get; } = Flag("editor.autoClose.brackets", Typing, ScriptEditorSettings.Default.AutoCloseBrackets, "Close brackets", "Types the closing ] when you type [.");

	public static SettingDescriptor<bool> AutoCloseQuotes { get; } = Flag("editor.autoClose.quotes", Typing, ScriptEditorSettings.Default.AutoCloseQuotes, "Close quotes", "Types the closing quote when you type one.");

	public static SettingDescriptor<bool> PasteReindent { get; } = Flag("editor.pasteReindent", Typing, ScriptEditorSettings.Default.PasteReindent, "Reindent pasted text", "Indents pasted lines to the level of the line they land on.");

	public static SettingDescriptor<bool> InsertSpaces { get; } = Flag("editor.insertSpaces", Indentation, ScriptEditorSettings.Default.InsertSpaces, "Indent with spaces", "The Tab key inserts spaces instead of a tab character, for a file whose .editorconfig and text show no style of their own.");

	public static SettingDescriptor<int> TabSize { get; } = new(
		"editor.tabSize",
		Indentation,
		ScriptEditorSettings.Default.TabSize,
		Text("editor.tabSize", "Title", "Tab size"),
		Text("editor.tabSize", "Description", "The columns of one indentation level (1 to 8): the spaces of one indent, or the width of a tab. A file whose .editorconfig or text shows a size takes that one."),
		SettingScopes.UserAndProject,
		new SettingEditorHint.Range(1.0, 8.0, 1.0),
		static value => value is >= 1 and <= 8 ? null : "The tab size is between 1 and 8.");

	public static SettingDescriptor<bool> DetectIndentation { get; } = Flag("editor.detectIndentation", Indentation, ScriptEditorSettings.Default.DetectIndentation, "Detect the indentation of a file", "Reads the style and the size of the indentation from the text of a file when it opens. Without it every file takes the two settings above.");

	/// <summary>
	/// Whether a save of the user removes the whitespace at the end of the lines; the <c>.editorconfig</c> of a file that sets <c>trim_trailing_whitespace</c> wins. Off by
	/// default, as in VS Code. The host of the editor does not read it: the save does (<c>SavePassService</c>).
	/// </summary>
	public static SettingDescriptor<bool> TrimTrailingWhitespaceOnSave { get; } = Flag("editor.trimTrailingWhitespaceOnSave", Saving, false, "Trim trailing whitespace on save", "Removes the spaces and tabs at the end of the lines when you save a file (the line the caret is on keeps its own). An .editorconfig file that sets trim_trailing_whitespace decides for its files.");

	/// <summary>
	/// Whether a save of the user ends the file with a line break; the <c>.editorconfig</c> of a file that sets <c>insert_final_newline</c> wins. Off by default, as in VS Code.
	/// </summary>
	public static SettingDescriptor<bool> InsertFinalNewlineOnSave { get; } = Flag("editor.insertFinalNewlineOnSave", Saving, false, "Insert a final newline on save", "Ends the file with a line break when you save it and it has none. An .editorconfig file that sets insert_final_newline decides for its files.");

	public static SettingDescriptor<int> HoverDelay { get; } = new(
		"editor.hoverDelay",
		Features,
		0,
		Text("editor.hoverDelay", "Title", "Hover delay (milliseconds)"),
		Text("editor.hoverDelay", "Description", "How long the mouse rests on a word before its information shows. 0 uses the delay of the editor."),
		SettingScopes.User,
		new SettingEditorHint.Range(0.0, 5000.0, 50.0),
		static value => value is >= 0 and <= 5000 ? null : "The hover delay is between 0 and 5,000 milliseconds.");

	public static SettingDescriptor<bool> StickyScroll { get; } = Flag("editor.stickyScroll", Features, ScriptEditorSettings.Default.StickyScroll, "Sticky scroll", "Keeps the lines that open the block you are in at the top of the editor while you scroll.");

	public static SettingDescriptor<bool> InlayHints { get; } = Flag("editor.inlayHints", Features, ScriptEditorSettings.Default.InlayHints, "Inlay hints", "Shows the hints that the language server of the language sends (the names of parameters, the types). Only a language that has a server shows any.");

	public static SettingDescriptor<bool> CodeLenses { get; } = Flag("editor.codeLenses", Features, ScriptEditorSettings.Default.CodeLenses, "Code lenses", "Shows the lines above a definition that the language server of the language sends (the count of references). Only a language that has a server shows any.");

	/// <summary>
	/// Gets every editor setting, in the order of the page.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } =
	[
		FontFamily, FontSize,
		WordWrap, LineNumbers, HighlightCurrentLine, VisualSpaces, VisualTabs, WheelZoom, OverviewRuler, Minimap,
		MinimapHideWhenNarrow, MinimapRenderCharacters, MinimapSize, MinimapSlider, MinimapScale,
		IndentationGuides, BracketPairColorization, BracketPairHighlight, CharacterMarks, WordHighlight,
		Autocomplete, LiveErrors, AutoCloseParentheses, AutoCloseBraces, AutoCloseBrackets, AutoCloseQuotes, PasteReindent, UndoStackSize,
		InsertSpaces, TabSize, DetectIndentation, TrimTrailingWhitespaceOnSave, InsertFinalNewlineOnSave,
		HoverDelay, StickyScroll, InlayHints, CodeLenses
	];

	/// <summary>
	/// Makes the settings of an editor from the values that a reader gives, so the editors, and the preview of the Options window with the values that are not applied yet,
	/// read the same way.
	/// </summary>
	/// <param name="read">Gives the value of a setting.</param>
	/// <returns>The settings of an editor.</returns>
	public static ScriptEditorSettings Create(Func<SettingDescriptor, object?> read)
	{
		ArgumentNullException.ThrowIfNull(read);

		int hoverDelay = (int)(read(HoverDelay) ?? 0);

		return ScriptEditorSettings.Default with
		{
			FontFamily = (string)(read(FontFamily) ?? FontFamily.Default),
			FontSize = (double)(read(FontSize) ?? FontSize.Default),
			UndoStackSize = (int)(read(UndoStackSize) ?? UndoStackSize.Default),
			WordWrap = (bool)(read(WordWrap) ?? false),
			ShowLineNumbers = (bool)(read(LineNumbers) ?? true),
			HighlightCurrentLine = (bool)(read(HighlightCurrentLine) ?? true),
			ShowVisualSpaces = (bool)(read(VisualSpaces) ?? false),
			ShowVisualTabs = (bool)(read(VisualTabs) ?? false),
			WheelZoom = (bool)(read(WheelZoom) ?? true),
			OverviewRuler = (bool)(read(OverviewRuler) ?? true),
			Minimap = (bool)(read(Minimap) ?? true),
			MinimapOptions = CreateMinimapOptions(read),
			IndentationGuides = (bool)(read(IndentationGuides) ?? true),
			BracketPairColorization = (bool)(read(BracketPairColorization) ?? true),
			BracketPairHighlight = (bool)(read(BracketPairHighlight) ?? true),
			CharacterMarks = (bool)(read(CharacterMarks) ?? true),
			WordHighlight = (bool)(read(WordHighlight) ?? true),
			AutocompleteEnabled = (bool)(read(Autocomplete) ?? true),
			LiveErrorUnderlining = (bool)(read(LiveErrors) ?? true),
			AutoCloseParentheses = (bool)(read(AutoCloseParentheses) ?? true),
			AutoCloseBraces = (bool)(read(AutoCloseBraces) ?? true),
			AutoCloseBrackets = (bool)(read(AutoCloseBrackets) ?? true),
			AutoCloseQuotes = (bool)(read(AutoCloseQuotes) ?? true),
			PasteReindent = (bool)(read(PasteReindent) ?? true),
			InsertSpaces = (bool)(read(InsertSpaces) ?? false),
			TabSize = (int)(read(TabSize) ?? TabSize.Default),
			DetectIndentation = (bool)(read(DetectIndentation) ?? true),
			HoverDelay = hoverDelay > 0 ? TimeSpan.FromMilliseconds(hoverDelay) : null,
			StickyScroll = (bool)(read(StickyScroll) ?? true),
			InlayHints = (bool)(read(InlayHints) ?? false),
			CodeLenses = (bool)(read(CodeLenses) ?? CodeLenses.Default)
		};
	}

	private static MinimapOptions CreateMinimapOptions(Func<SettingDescriptor, object?> read)
		=> new()
		{
			Visibility = (bool)(read(MinimapHideWhenNarrow) ?? false) ? MinimapVisibilityMode.Automatic : MinimapVisibilityMode.Always,
			RenderCharacters = (bool)(read(MinimapRenderCharacters) ?? false),
			Size = (read(MinimapSize) as string) switch
			{
				"fill" => MinimapSizeMode.Fill,
				"fit" => MinimapSizeMode.Fit,
				_ => MinimapSizeMode.Proportional
			},
			SliderVisibility = read(MinimapSlider) as string == "mouseOver" ? MinimapSliderVisibilityMode.MouseOver : MinimapSliderVisibilityMode.Always,
			Scale = ClampMinimapScale(read(MinimapScale))
		};

	// A stored scale outside 0.5 to 3 (or not a number) must not reach the options, which refuse it; an unusable value gives the default 1.
	internal static double ClampMinimapScale(object? value)
		=> value is double scale && !double.IsNaN(scale) ? Math.Clamp(scale, MinimapScaleMinimum, MinimapScaleMaximum) : 1.0;

	private static SettingDescriptor<bool> Flag(string id, string category, bool defaultValue, string title, string description)
		=> new(id, category, defaultValue, Text(id, "Title", title), Text(id, "Description", description), SettingScopes.UserAndProject);

	// The labels of the entries of a list, in the order of its values; the key of an entry is the id of the setting, "Choice" and the stored value.
	private static IReadOnlyList<LocalizedText> Labels(string id, string[] values, params string[] english)
		=> [.. english.Select((text, index) => Text(id + ".Choice", values[index], text))];

	private static LocalizedText Text(string id, string part, string english)
		=> new($"~TombIDE.Settings.{id}.{part}", english);
}
