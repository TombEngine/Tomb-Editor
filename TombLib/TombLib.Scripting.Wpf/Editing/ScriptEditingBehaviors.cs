using ICSharpCode.AvalonEdit;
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
using System;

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
/// Nothing here knows which language it serves: a language with no comment syntax toggles nothing, and a language with no
/// pairs closes nothing. The editor never subclasses per language.
/// </para>
/// </remarks>
public sealed class ScriptEditingBehaviors : IDisposable
{
	// A WPF mouse wheel reports 120 for one notch, which is what the zoom subscription counts steps in.
	private const double WheelNotch = 120.0;

	private readonly TextEditor _editor;
	private readonly CodeEditor _codeEditor;
	private readonly AutoClosingService _autoClosing = new();
	private readonly LineCommentService _lineComments = new();
	private readonly BlockCommentService _blockComments = new();
	private readonly DocumentFormatterService _formatter = new();
	private readonly PasteReindentSubscription _pasteReindent;
	private readonly WheelZoomSubscription _zoom;

	private LanguageConfiguration _configuration = LanguageConfiguration.Default;
	private AutoClosingOptions _autoClosingOptions = AutoClosingOptions.Default;
	private IIndentationPolicy _indentationPolicy = new LanguageConfiguration().CreateIndentationPolicy();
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

		_editor.TextArea.TextEntering += HandleTextEntering;
		_editor.PreviewKeyDown += HandlePreviewKeyDown;

		Apply(configuration);
	}

	/// <summary>
	/// Occurs when Ctrl and the mouse wheel changed the font size of the editor.
	/// </summary>
	public event EventHandler? Zoomed
	{
		add => _zoom.FontSizeChanged += value;
		remove => _zoom.FontSizeChanged -= value;
	}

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
	/// Replaces the language configuration: the comment syntax, the auto-closing pairs, the indentation rules and the
	/// on-enter rules.
	/// </summary>
	/// <param name="configuration">The configuration to follow from now on.</param>
	public void Apply(LanguageConfiguration configuration)
	{
		_configuration = configuration;
		_autoClosingOptions = configuration.CreateAutoClosingOptions();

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
	/// Comments out the selected lines, or removes the line comment when every one of them has it.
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
	/// Removes the whitespace at the end of every line of the document in one undo step.
	/// </summary>
	public void TrimTrailingWhitespace()
		=> _formatter.FormatDocument(_codeEditor, TrimTrailingWhitespaceFormatter.Instance);

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_editor.TextArea.TextEntering -= HandleTextEntering;
		_editor.PreviewKeyDown -= HandlePreviewKeyDown;

		_pasteReindent.Dispose();
		_zoom.Dispose();
	}

	private void HandleTextEntering(object? sender, System.Windows.Input.TextCompositionEventArgs e)
		=> _autoClosing.ApplyTextEntering(_editor, e, _autoClosingOptions);

	private void HandlePreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
		=> _autoClosing.TryDeletePair(_editor, e, _autoClosingOptions);
}
