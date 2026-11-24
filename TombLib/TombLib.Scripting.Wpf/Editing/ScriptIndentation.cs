using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Editing;

/// <summary>
/// The indentation of one editor: whether the Tab key inserts spaces or a tab, how wide a level is, where that choice comes from, and the
/// commands that detect it from the text or convert the text to it.
/// </summary>
/// <remarks>
/// <para>
/// The style and the size live in the options of the editor (<see cref="TextEditorOptions.ConvertTabsToSpaces"/> and
/// <see cref="TextEditorOptions.IndentationSize"/>), so the width of a tab character, the Tab key, Enter, paste re-indentation and the
/// formatter of the language all read the same two values. A view is seeded when it opens (<see cref="Seed"/>): the <c>.editorconfig</c> of the
/// file wins where it sets the style or the size, then what the text shows, then the settings of the editor. A choice of the user
/// (<see cref="Use"/>, a conversion) ends the seed: it is kept until the user chooses again.
/// </para>
/// <para>
/// A conversion rewrites only the leading whitespace of the lines that change, in one undo step, and leaves the lines that begin inside a
/// multi-line string alone (the whitespace there is the text of the string).
/// </para>
/// </remarks>
public sealed class ScriptIndentation
{
	/// <summary>
	/// The widest level that the editor accepts.
	/// </summary>
	public const int MaxSize = 8;

	private readonly TextEditor _editor;
	private readonly CodeEditor _codeEditor;
	private readonly Func<IReadOnlySet<int>?> _literalLines;

	private IndentationDetection _detection;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptIndentation"/> class.
	/// </summary>
	/// <param name="editor">The editor whose options hold the indentation.</param>
	/// <param name="literalLines">
	/// Gives the one-based numbers of the lines that begin inside a string, or <see langword="null"/> while the grammar has not read the
	/// whole text; a conversion leaves those lines as they are.
	/// </param>
	public ScriptIndentation(TextEditor editor, Func<IReadOnlySet<int>?> literalLines)
	{
		_editor = editor;
		_codeEditor = editor.GetCodeEditor();
		_literalLines = literalLines;
	}

	/// <summary>
	/// Occurs when the style, the size or the source changed, or when a conversion changed the text.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets a value indicating whether the Tab key inserts spaces; otherwise it inserts a tab character.
	/// </summary>
	public bool InsertSpaces => _editor.Options.ConvertTabsToSpaces;

	/// <summary>
	/// Gets the number of columns of one level: the spaces that one indent inserts, or the width of a tab.
	/// </summary>
	public int Size => _editor.Options.IndentationSize;

	/// <summary>
	/// Gets where the indentation of the editor comes from.
	/// </summary>
	public ScriptIndentationSource Source { get; private set; }

	/// <summary>
	/// Gets what the text showed when it was last detected, or <see langword="null"/> before the first detection.
	/// </summary>
	public IndentationDetection? Detection { get; private set; }

	/// <summary>
	/// Seeds the indentation of a document that was just opened.
	/// </summary>
	/// <param name="filePath">The path of the file, whose <c>.editorconfig</c> files are read, or <see langword="null"/> for a document with no file.</param>
	/// <param name="settings">The settings that give the defaults and say whether to detect.</param>
	public void Seed(string? filePath, ScriptEditorSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		int size = Math.Clamp(settings.TabSize, 1, MaxSize);

		if (settings.DetectIndentation)
		{
			_ = DetectCore(settings.InsertSpaces, size);
		}
		else
		{
			Apply(settings.InsertSpaces, size);

			Source = ScriptIndentationSource.Default;
			Detection = null;
		}

		if (filePath is not null && ReadConfiguration(filePath) is { } configured)
		{
			bool insertSpaces = configured.IndentStyle is { } style ? style == IndentStyle.Spaces : InsertSpaces;

			// The editor has one value for the width of a tab and the size of a level. A file that indents with tabs asks for the width of a tab (tab_width) first, and for spaces
			// the size of a level (indent_size) first, as the editors that read .editorconfig do.
			int configuredSize = (insertSpaces ? configured.IndentSize ?? configured.TabWidth : configured.TabWidth ?? configured.IndentSize) ?? Size;

			if (configured.IndentStyle is not null || configured.IndentSize is not null || configured.TabWidth is not null)
			{
				Apply(insertSpaces, Math.Clamp(configuredSize, 1, MaxSize));

				Source = ScriptIndentationSource.EditorConfig;
			}
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Makes the editor indent as given, and leaves the text alone.
	/// </summary>
	/// <param name="insertSpaces"><see langword="true"/> to insert spaces, <see langword="false"/> to insert a tab.</param>
	/// <param name="size">The columns of one level, 1 to <see cref="MaxSize"/>.</param>
	public void Use(bool insertSpaces, int size)
	{
		Apply(insertSpaces, Math.Clamp(size, 1, MaxSize));

		Source = ScriptIndentationSource.Chosen;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Detects the indentation that the text uses and makes the editor follow it.
	/// </summary>
	/// <param name="defaultInsertSpaces">The style to take when the text shows none.</param>
	/// <param name="defaultSize">The size to take when the text shows none.</param>
	/// <returns>What the text showed.</returns>
	public IndentationDetection Detect(bool defaultInsertSpaces, int defaultSize)
	{
		IndentationDetection detection = DetectCore(defaultInsertSpaces, defaultSize);

		Changed?.Invoke(this, EventArgs.Empty);

		return detection;
	}

	/// <summary>
	/// Replaces the leading tabs of every line with spaces, leaving the lines inside a string, and makes the editor insert spaces.
	/// </summary>
	/// <returns><see langword="true"/> when a line changed; <see langword="false"/> when none did, and always for a read-only editor.</returns>
	public bool ConvertToSpaces()
	{
		if (_editor.IsReadOnly)
			return false;

		IndentationConversionPlan plan = _codeEditor.ConvertIndentationToSpaces(CreateConversionOptions(), IndentationCaretMode.VisualColumn);

		return FinishConversion(plan);
	}

	/// <summary>
	/// Replaces the leading groups of spaces that fill a tab stop with tabs, leaving the lines inside a string, and makes the editor insert tabs.
	/// </summary>
	/// <returns><see langword="true"/> when a line changed; <see langword="false"/> when none did, and always for a read-only editor.</returns>
	public bool ConvertToTabs()
	{
		if (_editor.IsReadOnly)
			return false;

		IndentationConversionPlan plan = _codeEditor.ConvertIndentationToTabs(CreateConversionOptions(), IndentationCaretMode.VisualColumn);

		return FinishConversion(plan);
	}

	/// <summary>
	/// Gives this editor the indentation of another editor of the same document.
	/// </summary>
	/// <param name="other">The editor to follow.</param>
	public void Follow(ScriptIndentation other)
	{
		ArgumentNullException.ThrowIfNull(other);

		Apply(other.InsertSpaces, other.Size);

		Source = other.Source;
		Detection = other.Detection;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	private static EditorConfigSettings? ReadConfiguration(string filePath)
	{
		try
		{
			return EditorConfigReader.Read(filePath);
		}
		catch (ArgumentException)
		{
			// A path the reader refuses has no .editorconfig to read.
			return null;
		}
	}

	private IndentationDetection DetectCore(bool defaultInsertSpaces, int defaultSize)
	{
		IndentationDetection detection = _codeEditor.DetectIndentation(defaultInsertSpaces, Math.Clamp(defaultSize, 1, MaxSize));

		Detection = detection;
		Source = detection.InsertSpacesDetected || detection.SizeDetected ? ScriptIndentationSource.Detected : ScriptIndentationSource.Default;

		return detection;
	}

	private bool FinishConversion(IndentationConversionPlan plan)
	{
		Source = ScriptIndentationSource.Chosen;

		Changed?.Invoke(this, EventArgs.Empty);

		return plan.Edits.Count > 0;
	}

	private void Apply(bool insertSpaces, int size)
	{
		_editor.Options.ConvertTabsToSpaces = insertSpaces;
		_editor.Options.IndentationSize = size;
	}

	// A document whose grammar has not read the text yet converts every line, as a document with no grammar does.
	private IndentationConversionOptions CreateConversionOptions()
		=> _literalLines() is { } lines ? new IndentationConversionOptions { LiteralLineNumbers = lines } : IndentationConversionOptions.Default;
}
