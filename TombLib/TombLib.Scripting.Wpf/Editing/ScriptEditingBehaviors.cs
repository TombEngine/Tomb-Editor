using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Editing;
using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.AutoClosing;
using Nickelony.CodeKit.Editor.Brackets;
using Nickelony.CodeKit.Editor.Comments;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.LineEditing;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.AutoClosing;
using Nickelony.CodeKit.Editor.Wpf.Indentation;
using Nickelony.CodeKit.Editor.Wpf.Zoom;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Windows.Input;

namespace TombLib.Scripting.Wpf.Editing;

/// <summary>
/// The language-configuration behaviours of one editor: line editing, comments, auto-closing pairs, indentation, paste
/// re-indentation and wheel zoom, all taken from the <see cref="LanguageConfiguration"/> of the language (its
/// <c>language-configuration.json</c>).
/// </summary>
/// <remarks>
/// <para>
/// The class installs the typing behaviours on the editor (auto-closing on text entry and on Backspace, the indentation
/// strategy that Enter uses, paste re-indentation, wheel zoom) and offers the commands the studio binds to menus and keys.
/// Every command is a method with no arguments, so a command catalog binds it directly. The configuration can be replaced at
/// run time (<see cref="Apply"/>), for example when a file is renamed to another language.
/// </para>
/// <para>
/// Nothing here knows which language it serves: a language with no comment syntax comments nothing, and a language with no
/// pairs closes nothing. The editor never subclasses per language.
/// </para>
/// </remarks>
public sealed class ScriptEditingBehaviors : IDisposable
{
	// A WPF mouse wheel reports 120 for one notch, which is what the zoom subscription counts steps in.
	private const double WheelNotch = 120.0;

	private const ModifierKeys ColumnSelectionModifiers = ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt;

	private static readonly (Key Key, RoutedCommand Command)[] s_columnSelection =
	[
		(Key.Up, RectangleSelection.BoxSelectUpByLine),
		(Key.Down, RectangleSelection.BoxSelectDownByLine),
		(Key.Left, RectangleSelection.BoxSelectLeftByCharacter),
		(Key.Right, RectangleSelection.BoxSelectRightByCharacter)
	];

	private readonly TextEditor _editor;
	private readonly CodeEditor _codeEditor;
	private readonly AutoClosingService _autoClosing = new();
	private readonly LineCommentService _lineComments = new();
	private readonly BlockCommentService _blockComments = new();
	private readonly DocumentFormatterService _formatter = new();
	private readonly PasteReindentSubscription _pasteReindent;
	private readonly WheelZoomSubscription _zoom;
	private readonly KeyBinding[] _columnSelectionKeys;

	private LanguageConfiguration _configuration;
	private AutoClosingOptions _autoClosingOptions;
	private IIndentationPolicy _indentationPolicy;
	private ScriptAutoClosingSwitches _autoClosingSwitches = new();
	private double _baseFontSize;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEditingBehaviors"/> class and installs the behaviours of
	/// <paramref name="configuration"/> on <paramref name="editor"/>.
	/// </summary>
	/// <param name="editor">The editor to install the behaviours on.</param>
	/// <param name="configuration">The language configuration to apply.</param>
	public ScriptEditingBehaviors(TextEditor editor, LanguageConfiguration configuration)
	{
		_editor = editor;
		_codeEditor = editor.GetCodeEditor();
		_pasteReindent = new PasteReindentSubscription(editor);
		_zoom = new WheelZoomSubscription(editor);
		_baseFontSize = editor.FontSize;
		_columnSelectionKeys = CreateColumnSelectionKeys();

		foreach (KeyBinding binding in _columnSelectionKeys)
			editor.TextArea.InputBindings.Add(binding);

		_zoom.FontSizeChanged += HandleFontSizeChanged;
		_editor.TextArea.TextEntering += HandleTextEntering;
		_editor.PreviewKeyDown += HandlePreviewKeyDown;

		Apply(configuration);
	}

	/// <summary>
	/// The keys of the column selection with the keyboard: Ctrl+Shift+Alt and an arrow key, as in VS Code.
	/// </summary>
	/// <remarks>
	/// AvalonEdit binds its keyboard rectangle selection to Shift+Alt and the arrow keys, which the studio uses for the commands of VS Code on the same chords (Shift+Alt+Up and
	/// Down copy a line, Shift+Alt+Left and Right shrink and expand the selection). The commands of AvalonEdit stay available on the chord that VS Code gives to the column selection.
	/// </remarks>
	internal static IReadOnlyList<KeyGesture> ColumnSelectionGestures { get; } = [.. s_columnSelection.Select(static entry => new KeyGesture(entry.Key, ColumnSelectionModifiers))];

	/// <summary>
	/// Occurs when the zoom level of the editor changed: Ctrl and the mouse wheel, <see cref="ZoomIn"/>, <see cref="ZoomOut"/> or
	/// <see cref="ResetZoom"/>.
	/// </summary>
	public event EventHandler? ZoomChanged;

	/// <summary>
	/// Gets the language configuration the behaviours currently follow.
	/// </summary>
	public LanguageConfiguration Configuration => _configuration;

	/// <summary>
	/// Gets or sets a value indicating whether pasted lines are indented to the line they are pasted into.
	/// </summary>
	public bool IsPasteReindentEnabled
	{
		get => _pasteReindent.IsEnabled;
		set => _pasteReindent.IsEnabled = value;
	}

	/// <summary>
	/// Gets or sets a value indicating whether Ctrl and the mouse wheel change the font size; when it is off the wheel scrolls
	/// and <see cref="ZoomIn"/> and <see cref="ZoomOut"/> still zoom.
	/// </summary>
	public bool IsWheelZoomEnabled
	{
		get => _zoom.IsEnabled;
		set => _zoom.IsEnabled = value;
	}

	/// <summary>
	/// Gets or sets which kinds of pair the editor closes. A switch only narrows the pairs of the language configuration: a pair
	/// the configuration lacks stays absent.
	/// </summary>
	public ScriptAutoClosingSwitches AutoClosing
	{
		get => _autoClosingSwitches;
		set
		{
			_autoClosingSwitches = value;

			UpdateAutoClosingOptions();
		}
	}

	/// <summary>
	/// Gets the font size that a zoom of <c>100</c> percent stands for; the zoom scales it and <see cref="ResetZoom"/> returns to it.
	/// </summary>
	public double BaseFontSize => _baseFontSize;

	/// <summary>
	/// Gets the zoom of the editor as a percentage of <see cref="BaseFontSize"/>.
	/// </summary>
	public int ZoomLevel
		=> _baseFontSize > 0.0 ? (int)Math.Round(_editor.FontSize / _baseFontSize * 100.0) : 100;

	/// <summary>
	/// Replaces the language configuration: the comment syntax, the auto-closing pairs, the indentation rules and the
	/// on-enter rules.
	/// </summary>
	/// <param name="configuration">The configuration to follow from now on.</param>
	[MemberNotNull(nameof(_configuration), nameof(_autoClosingOptions), nameof(_indentationPolicy))]
	public void Apply(LanguageConfiguration configuration)
	{
		_configuration = configuration;
		_autoClosingOptions = CreateAutoClosingOptions(configuration, _autoClosingSwitches);

		IIndentationPolicy policy = configuration.CreateIndentationPolicy();

		// Enter continues a comment in a language that has comments; a language without them has nothing to continue.
		if (configuration.Comments != default)
			policy = new CommentContinuationPolicy(policy, configuration.Comments);

		// A paste, and a line that a command starts, take the indentation from the same policy as Enter.
		_indentationPolicy = policy;
		_pasteReindent.IndentationPolicy = policy;
		_editor.TextArea.IndentationStrategy = new PolicyIndentationStrategy(_editor.Options, policy);
	}

	/// <summary>
	/// Gives the editor a font size and makes it the size that a zoom of <c>100</c> percent stands for. An editor that is zoomed keeps its
	/// zoom level, so the text stays a step larger or smaller when the user changes the font size in the settings.
	/// </summary>
	/// <param name="fontSize">The new base font size.</param>
	public void SetBaseFontSize(double fontSize)
	{
		double zoom = _baseFontSize > 0.0 ? _editor.FontSize / _baseFontSize : 1.0;

		_baseFontSize = fontSize;
		_editor.FontSize = fontSize * zoom;
	}

	/// <summary>
	/// Puts a line comment at the indentation of each selected line (the caret line when nothing is selected). A line that is
	/// commented already is commented again, a line of whitespace only is left alone, and the lines keep their own indentation, as the
	/// "Comment out" command of the old studio did.
	/// </summary>
	public void CommentLines()
	{
		_lineComments.ApplyEdit(
			editor: _codeEditor,
			commentSyntax: _configuration.Comments,
			action: LineCommentActionKind.Comment,
			placement: LineCommentPlacementMode.AtLineIndentation);
	}

	/// <summary>
	/// Removes one line comment from each selected line that starts with it, after its indentation; any other line is left alone, as
	/// the "Uncomment" command of the old studio did.
	/// </summary>
	public void UncommentLines()
	{
		_lineComments.ApplyEdit(
			editor: _codeEditor,
			commentSyntax: _configuration.Comments,
			action: LineCommentActionKind.Uncomment,
			placement: LineCommentPlacementMode.AtLineIndentation);
	}

	/// <summary>
	/// Comments out the selected lines at their smallest common indentation, or removes the line comment when every one of them has it.
	/// </summary>
	public void ToggleLineComment()
	{
		_lineComments.ApplyEdit(
			editor: _codeEditor,
			commentSyntax: _configuration.Comments,
			action: LineCommentActionKind.Toggle,
			placement: LineCommentPlacementMode.AtMinimumIndentation);
	}

	/// <summary>
	/// Wraps the selection in a block comment, or removes the block comment around it.
	/// </summary>
	public void ToggleBlockComment()
		=> _blockComments.ApplyEdit(_codeEditor, _configuration.Comments);

	/// <summary>
	/// Applies a line operation (duplicate, move, join, delete, insert line, sort, change case, ...) to the selected lines.
	/// </summary>
	/// <param name="kind">The operation.</param>
	/// <returns><see langword="true"/> when the operation changed the text.</returns>
	public bool EditLines(LineEditKind kind)
		=> _codeEditor.ApplyLineEdit(kind, indentationPolicy: _indentationPolicy);

	/// <summary>
	/// Moves the caret to the bracket that matches the one at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret moved.</returns>
	public bool MoveToMatchingBracket()
		=> _codeEditor.MoveToMatchingBracket(_configuration.Comments);

	/// <summary>
	/// Makes the font of the editor one step larger. Ctrl and the mouse wheel zoom the same way.
	/// </summary>
	public void ZoomIn()
		=> _zoom.ZoomBy(WheelNotch);

	/// <summary>
	/// Makes the font of the editor one step smaller.
	/// </summary>
	public void ZoomOut()
		=> _zoom.ZoomBy(-WheelNotch);

	/// <summary>
	/// Gives the editor <see cref="BaseFontSize"/> again, undoing every zoom step.
	/// </summary>
	public void ResetZoom()
	{
		if (_editor.FontSize == _baseFontSize)
			return;

		_editor.FontSize = _baseFontSize;

		ZoomChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Removes the whitespace at the end of every line of the document in one undo step.
	/// </summary>
	public void TrimTrailingWhitespace()
		=> _formatter.FormatDocument(_codeEditor, TrimTrailingWhitespaceFormatter.Instance);

	/// <summary>
	/// Applies the pass that a save makes over the text (the final newline and the trim of trailing whitespace) in one undo step. The trim spares the line of the caret and of the
	/// selection, the lines of the carets of other editors of the document, and the lines inside a multi-line string.
	/// </summary>
	/// <param name="options">What the pass changes.</param>
	/// <param name="otherCaretOffsets">The offsets of the carets of the other editors of the document, or <see langword="null"/> for none.</param>
	/// <param name="literalLines">The one-based numbers of the lines that begin inside a string, or <see langword="null"/> when they are not known.</param>
	/// <returns><see langword="true"/> when the text changed.</returns>
	public bool ApplySavePass(SavePassOptions options, IReadOnlyList<int>? otherCaretOffsets = null, IReadOnlySet<int>? literalLines = null)
	{
		// The pass is the library's (SavePassPlanner); the host names the lines that it must spare: the carets of the other editors of the document, and the lines of the strings of the
		// language, whose whitespace is the text of the string. A line that begins inside a string sits behind the end of the line before it, which ends inside the string too (the line that
		// opens the string, whose trailing whitespace is the first characters of the string), so that line is spared as well.
		if (otherCaretOffsets is { Count: > 0 } || literalLines is { Count: > 0 })
		{
			ITextSnapshot snapshot = _codeEditor.CreateSnapshot();

			options = options with
			{
				ExtraCaretLines = otherCaretOffsets is null ? null : otherCaretOffsets.Select(offset => snapshot.GetLineByOffset(Math.Clamp(offset, 0, snapshot.TextLength)).LineNumber).ToHashSet(),
				LiteralLines = literalLines is null ? null : literalLines.SelectMany(static line => new[] { line, line - 1 }).ToHashSet()
			};
		}

		return _codeEditor.ApplySavePass(options, _codeEditor.EditTarget);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		foreach (KeyBinding binding in _columnSelectionKeys)
			_editor.TextArea.InputBindings.Remove(binding);

		_zoom.FontSizeChanged -= HandleFontSizeChanged;
		_editor.TextArea.TextEntering -= HandleTextEntering;
		_editor.PreviewKeyDown -= HandlePreviewKeyDown;

		_pasteReindent.Dispose();
		_zoom.Dispose();
	}

	private static AutoClosingOptions CreateAutoClosingOptions(LanguageConfiguration configuration, ScriptAutoClosingSwitches switches)
	{
		AutoClosingOptions options = configuration.CreateAutoClosingOptions();

		return options with { Pairs = [.. options.Pairs.Where(switches.IsEnabled)] };
	}

	private void UpdateAutoClosingOptions()
		=> _autoClosingOptions = CreateAutoClosingOptions(_configuration, _autoClosingSwitches);

	private static KeyBinding[] CreateColumnSelectionKeys()
		=> [.. s_columnSelection.Select(static entry => new KeyBinding(entry.Command, entry.Key, ColumnSelectionModifiers))];

	private void HandleFontSizeChanged(object? sender, EventArgs e)
		=> ZoomChanged?.Invoke(this, EventArgs.Empty);

	private void HandleTextEntering(object? sender, TextCompositionEventArgs e)
		=> _autoClosing.ApplyTextEntering(_editor, e, _autoClosingOptions);

	private void HandlePreviewKeyDown(object sender, KeyEventArgs e)
		=> _autoClosing.TryDeletePair(_editor, e, _autoClosingOptions);
}
