using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombLib.Scripting.GameFlowScript.Completion;
using TombLib.Scripting.GameFlowScript.Highlighting;
using Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Completion;
using Nickelony.IDEKit.Core.Comments;
using Nickelony.IDEKit.Core.Scanning;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
	using TombLib.Scripting.UI.Bases;
	using TombLib.Scripting.UI.Editors;
	using TombLib.Scripting.UI.Resources;

namespace TombLib.Scripting.GameFlowScript;

/// <summary>
/// The GameFlow script editor.
/// </summary>
public sealed partial class GameFlowEditor : TextEditorBase, INameBasedObjectNavigator
{
	private readonly GameFlowLanguageServices _languageServices;
	private readonly GameFlowCompletionSessionCoordinator _completionCoordinator;

	/// <inheritdoc/>
	public override string DefaultFileExtension => ".txt";

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowEditor"/> class.
	/// </summary>
	/// <param name="engineVersion">The engine version the editor targets.</param>
	/// <param name="languageServices">The language services used by the editor.</param>
	public GameFlowEditor(Version engineVersion, GameFlowLanguageServices languageServices) : base(engineVersion)
	{
		ArgumentNullException.ThrowIfNull(languageServices);

		_languageServices = languageServices;
		_completionCoordinator = languageServices.CreateCompletionCoordinator();

		InitializeDefinitionNavigation(TryNavigateDefinition);
		InitializeHover(BuildStandardHoverDecision, _languageServices.HoverProvider);

		CommentSyntax = new CommentSyntax("//", null, StringLiteralStyles.DoubleQuoted | StringLiteralStyles.TripleDoubleQuoted);
	}

	/// <inheritdoc/>
	protected override void OnLanguageTextEntering(TextCompositionEventArgs e)
	{
		TryHandleCtrlSpaceCompletion(
			e,
			() => _ = RequestOpenCompletionAsync());
	}

	/// <inheritdoc/>
	protected override void OnLanguageTextEntered(TextCompositionEventArgs e)
	{
		if (IntelliSenseEnabled && CompletionEnabled)
			_ = RequestOpenCompletionAsync();
	}

	private Task<bool> RequestOpenCompletionAsync()
		=> CompletionController.RequestAsync(cancellationToken => _completionCoordinator.GetOpenDirectiveAsync(
			LanguageDocumentId,
			Document,
			CaretOffset,
			CompletionController.WindowPresenter.IsWindowOpen,
			cancellationToken));

	/// <inheritdoc/>
	public override void UpdateSettings(TombLib.Scripting.UI.Bases.ConfigurationBase configuration)
	{
		EnsureNotDisposed();

		if (configuration is not GameFlowEditorConfiguration config)
			return;

		SyntaxHighlighting = new SyntaxHighlighting(config.ColorScheme);

		Background = ScriptingColorParser.CreateBrush(config.ColorScheme.Background, ScriptingColorParser.DefaultBackgroundColor);
		Foreground = ScriptingColorParser.CreateBrush(config.ColorScheme.Foreground, ScriptingColorParser.DefaultForegroundColor);

		base.UpdateSettings(configuration);
	}

	private Task<bool> TryNavigateDefinition(int offset, CancellationToken cancellationToken)
		=> TryGoToDefinitionAsync(_languageServices.DefinitionProvider, _languageServices.HoverProvider, offset, cancellationToken);

	/// <inheritdoc/>
	public void GoToObject(string objectName, DefinitionDiscriminator? identifyingObject = null)
		=> _ = GoToDefinitionAsync(_languageServices.DefinitionProvider, objectName, identifyingObject);
}
