using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Rendering;
using Nickelony.CodeKit.Editor.Brackets;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.Wpf.Brackets;
using Nickelony.CodeKit.Editor.Wpf.CharacterMarks;
using Nickelony.CodeKit.Editor.Wpf.Indentation;
using System;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// What an editor draws over the text for the reader of code: the guides at each level of the indentation, the brackets coloured by nesting depth with the pair at the
/// caret highlighted, and the boxes that name an invisible character, a no-break space or a bidirectional control.
/// </summary>
/// <remarks>
/// <para>
/// The colours are the keys of the editor theme (<c>IndentationGuideRenderer*</c>, <c>BracketPairColorizer*</c>, <c>CharacterMarkRenderer*</c>), which the text view resolves, so
/// a switch of the theme repaints them. The bracket pairs and the strings and comments that hold brackets of their own come from the language configuration of the
/// language, which <see cref="ApplyConfiguration"/> replaces when a file is renamed to another language.
/// </para>
/// <para>
/// The guides and the marks exist only while their setting is on (the renderers are added to and removed from the text view); the bracket colorizer stays and is switched.
/// It runs after the other line transformers of the text view, so its colours win over theirs: <see cref="MoveBracketsToEnd"/> puts it last again after a feature added
/// a transformer.
/// </para>
/// </remarks>
internal sealed class AdornmentsFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly BracketPairColorizer _brackets;

	private IndentationGuideRenderer? _guides;
	private CharacterMarkRenderer? _marks;
	private LanguageConfiguration _configuration;
	private ScriptEditorSettings _settings;
	private bool _hasNestedBrackets;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="AdornmentsFeature"/> class.
	/// </summary>
	/// <param name="editor">The editor to draw over.</param>
	/// <param name="configuration">The language configuration whose brackets and comments the adornments follow.</param>
	/// <param name="settings">The settings that say which adornments are drawn.</param>
	/// <param name="hasNestedBrackets">Whether the brackets of the language nest in its code, so colouring them by depth helps (<see cref="TombLib.Scripting.Languages.IScriptLanguage.HasNestedBrackets"/>).</param>
	public AdornmentsFeature(TextEditor editor, LanguageConfiguration configuration, ScriptEditorSettings settings, bool hasNestedBrackets)
	{
		_editor = editor;
		_configuration = configuration;
		_settings = settings;
		_hasNestedBrackets = hasNestedBrackets;
		_brackets = new BracketPairColorizer(editor.TextArea);

		ApplyConfiguration(configuration, hasNestedBrackets);
		Apply(settings);
	}

	/// <summary>
	/// Gets a value indicating whether the guides are drawn.
	/// </summary>
	public bool HasGuides => _guides is not null;

	/// <summary>
	/// Gets a value indicating whether the boxes of the invisible characters are drawn.
	/// </summary>
	public bool HasCharacterMarks => _marks is not null;

	/// <summary>
	/// Gets the colorizer of the brackets, for the tests.
	/// </summary>
	internal BracketPairColorizer Brackets => _brackets;

	/// <summary>
	/// Draws what the settings ask for and removes the rest.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Apply(ScriptEditorSettings settings)
	{
		_settings = settings;

		_brackets.IsPairColoringEnabled = settings.BracketPairColorization && _hasNestedBrackets;
		_brackets.IsMatchHighlightEnabled = settings.BracketPairHighlight;

		if (settings.IndentationGuides && _guides is null)
		{
			_guides = new IndentationGuideRenderer(_editor.TextArea);

			_editor.TextArea.TextView.BackgroundRenderers.Add(_guides);
		}
		else if (!settings.IndentationGuides && _guides is not null)
		{
			RemoveGuides();
		}

		if (settings.CharacterMarks && _marks is null)
			_marks = new CharacterMarkRenderer(_editor.TextArea) { Comments = _configuration.Comments };
		else if (!settings.CharacterMarks && _marks is not null)
			RemoveMarks();
	}

	/// <summary>
	/// Follows another language: its brackets, and the strings and comments that hold brackets of their own.
	/// </summary>
	/// <param name="configuration">The language configuration of the new language.</param>
	/// <param name="hasNestedBrackets">Whether the brackets of the new language nest in its code.</param>
	public void ApplyConfiguration(LanguageConfiguration configuration, bool hasNestedBrackets)
	{
		_configuration = configuration;
		_hasNestedBrackets = hasNestedBrackets;
		_brackets.IsPairColoringEnabled = _settings.BracketPairColorization && hasNestedBrackets;

		// A language that lists no brackets still has the round, square and curly ones.
		_brackets.Comments = configuration.Comments;
		_brackets.Pairs = configuration.Brackets.Count > 0 ? configuration.Brackets : BracketOperations.StandardPairs;

		if (_marks is not null)
			_marks.Comments = configuration.Comments;
	}

	/// <summary>
	/// Runs the bracket colorizer after the other transformers of the text view, so its colours win over theirs.
	/// </summary>
	public void MoveBracketsToEnd()
	{
		var transformers = _editor.TextArea.TextView.LineTransformers;

		if (transformers.Remove(_brackets))
			transformers.Add(_brackets);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		RemoveGuides();
		RemoveMarks();

		_brackets.Dispose();
	}

	private void RemoveGuides()
	{
		if (_guides is null)
			return;

		_editor.TextArea.TextView.BackgroundRenderers.Remove(_guides);
		_guides.Dispose();
		_guides = null;
	}

	private void RemoveMarks()
	{
		_marks?.Dispose();
		_marks = null;
	}
}
