using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using ICSharpCode.AvalonEdit.CodeCompletion;
using Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Completion;
using Nickelony.IDEKit.Core.Comments;
using Nickelony.IDEKit.Core.Scanning;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Highlighting;
	using TombLib.Scripting.UI.Bases;
	using TombLib.Scripting.UI.Completion;
	using TombLib.Scripting.UI.Editors;
	using TombLib.Scripting.UI.Resources;

namespace TombLib.Scripting.TRX;

/// <summary>
/// The TRX (Tomb Raider X) gameflow script editor.
/// </summary>
public sealed partial class TRXEditor : TextEditorBase, INameBasedObjectNavigator
{
	/// <inheritdoc/>
	public override string DefaultFileExtension => ".json5";

	// One-shot pending marker set while the user's Enter is being entered inside a bracket pair.
	// Direct document edits no longer re-enter the language handlers, so only this intent flag is needed.
	private bool _pendingBracketAutospacing;

	private readonly TRXLanguageServices _languageServices;
	private readonly TRXCompletionSessionCoordinator _completionCoordinator;

	/// <summary>
	/// Initializes a new instance of the <see cref="TRXEditor"/> class.
	/// </summary>
	/// <param name="engineVersion">The engine version the editor targets.</param>
	/// <param name="languageServices">The language services used by the editor.</param>
	public TRXEditor(Version engineVersion, TRXLanguageServices languageServices) : base(engineVersion)
	{
		ArgumentNullException.ThrowIfNull(languageServices);

		_languageServices = languageServices;
		_completionCoordinator = languageServices.CreateCompletionCoordinator();

		InitializeDefinitionNavigation(TryNavigateDefinition);
		InitializeHover(BuildStandardHoverDecision, _languageServices.HoverProvider);

		InitializeDiagnostics(_languageServices.CreateErrorDetector(EngineVersion));

		CommentSyntax = new CommentSyntax("//", null, StringLiteralStyles.DoubleQuoted);
	}

	// Event handlers

	/// <inheritdoc/>
	protected override void OnLanguageTextEntering(TextCompositionEventArgs e)
	{
		if (TryHandleCtrlSpaceCompletion(
			e,
			() => _ = CompletionController.RequestAsync(cancellationToken => _completionCoordinator.GetCtrlSpaceDirectiveAsync(
				LanguageDocumentId,
				Document,
				CaretOffset,
				CompletionController.WindowPresenter.IsWindowOpen,
				cancellationToken))))
		{
			return;
		}

		if (e.Text == "\n" && CaretOffset > 0 && CaretOffset < Document.TextLength)
		{
			char? prevChar = GetPreviousChar();
			char? nextChar = GetNextChar();

			if (prevChar.HasValue && nextChar.HasValue)
			{
				char prev = prevChar.Value;
				char next = nextChar.Value;

				if ((prev == '{' && next == '}') || (prev == '[' && next == ']'))
					_pendingBracketAutospacing = true;
			}
		}
	}

	/// <inheritdoc/>
	protected override void OnLanguageTextEntered(TextCompositionEventArgs e)
	{
		if (IntelliSenseEnabled && CompletionEnabled)
		{
			string inputText = e.Text;
			_ = CompletionController.RequestAsync(cancellationToken => _completionCoordinator.GetTextEnteredDirectiveAsync(
				LanguageDocumentId,
				Document,
				CaretOffset,
				inputText,
				CompletionController.WindowPresenter.IsWindowOpen,
				cancellationToken));
		}

		HandleBracketAutospacing();
	}

	/// <inheritdoc/>
	protected override ICompletionData CreateCompletionData(CompletionItem item)
		=> new CompletionData(item, TRXCompletionIconProvider.GetImage);

	// Text manipulation helpers

	private char? GetPreviousChar()
		=> CaretOffset > 0 ? Document.GetCharAt(CaretOffset - 1) : null;

	private char? GetNextChar()
		=> CaretOffset < Document.TextLength ? Document.GetCharAt(CaretOffset) : null;

	private void HandleBracketAutospacing()
	{
		if (!_pendingBracketAutospacing)
			return;

		_pendingBracketAutospacing = false;
		InsertText(CaretOffset, Environment.NewLine + GetIndentationUnit());
	}

	private string GetIndentationUnit()
	{
		if (!Options.ConvertTabsToSpaces)
			return "\t";

		int indentationSize = Options.IndentationSize > 0 ? Options.IndentationSize : 4;
		return new string(' ', indentationSize);
	}

	// Public methods

	/// <inheritdoc/>
	public override void UpdateSettings(TombLib.Scripting.UI.Bases.ConfigurationBase configuration)
	{
		EnsureNotDisposed();

		if (configuration is not TRXEditorConfiguration config)
			return;

		SyntaxHighlighting = new SyntaxHighlighting(config.ColorScheme, _languageServices.SchemaService);

		Background = ScriptingColorParser.CreateBrush(config.ColorScheme.Background, ScriptingColorParser.DefaultBackgroundColor);
		Foreground = ScriptingColorParser.CreateBrush(config.ColorScheme.Foreground, ScriptingColorParser.DefaultForegroundColor);

		BracesClosingString = config.AutoAddCommas ? "}," : "}";
		BracketsClosingString = config.AutoAddCommas ? "]," : "]";

		base.UpdateSettings(configuration);
	}

	private Task<bool> TryNavigateDefinition(int offset, CancellationToken cancellationToken)
		=> TryGoToDefinitionAsync(_languageServices.DefinitionProvider, _languageServices.HoverProvider, offset, cancellationToken);

	/// <inheritdoc/>
	public void GoToObject(string objectName, DefinitionDiscriminator? identifyingObject = null)
		=> _ = GoToDefinitionAsync(_languageServices.DefinitionProvider, objectName, identifyingObject);
}
