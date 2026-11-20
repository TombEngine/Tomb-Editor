using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Hover;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombLib.Scripting.UI.Diagnostics;
using TombLib.Scripting.UI.Hover;
using TombLib.Scripting.UI.Navigation;

namespace TombLib.Scripting.UI.Bases;

public abstract partial class TextEditorBase
{
	#region Language seam

	/// <summary>
	/// The name of the untitled document URI that a document with no file path yet carries in language requests.
	/// </summary>
	private const string UnsavedDocumentName = "untitled";

	/// <summary>
	/// Gets the URI this editor's document carries in language requests: the URI of its file path, or an untitled URI while it has none.
	/// </summary>
	public DocumentUri LanguageDocumentUri => GetLanguageDocumentUri(FilePath);

	/// <summary>
	/// Gets the URI a document with the given file path carries in language requests.
	/// </summary>
	/// <param name="filePath">The file path of the document, or <see langword="null"/> or blank when it has none.</param>
	/// <returns>The <c>file</c> URI of the full path, or the untitled URI when <paramref name="filePath"/> is blank.</returns>
	public static DocumentUri GetLanguageDocumentUri(string? filePath)
		=> string.IsNullOrWhiteSpace(filePath)
			? DocumentUri.Untitled(UnsavedDocumentName)
			: DocumentUri.FromLocalPath(Path.GetFullPath(filePath));

	/// <summary>
	/// Initializes definition navigation for the language.
	/// </summary>
	/// <param name="tryNavigateAsync">The callback used to resolve and navigate to a definition.</param>
	protected void InitializeDefinitionNavigation(Func<int, CancellationToken, Task<bool>> tryNavigateAsync)
	{
		EnsureNotDisposed();
		TextDefinitionTriggerController triggerController = new(this, GetOffsetFromPoint, tryNavigateAsync);

		_definitionTriggerController?.Dispose();
		_definitionTriggerController = triggerController;
	}

	/// <summary>
	/// Initializes hover tooltips for the language.
	/// </summary>
	/// <param name="buildDecision">Builds the hover decision for a hovered offset.</param>
	/// <param name="requestHoverAsync">Requests the hover content for a hovered offset.</param>
	protected void InitializeHover(
		Func<int, HoverDecision> buildDecision,
		Func<int, CancellationToken, Task<HoverInformation?>> requestHoverAsync)
	{
		EnsureNotDisposed();
		HoverController hoverController = HoverControllerFactory.Create(this, buildDecision, requestHoverAsync);

		_hoverController?.Dispose();
		_hoverController = hoverController;
	}

	/// <summary>
	/// Initializes hover tooltips for the language over a hover provider.
	/// </summary>
	/// <param name="buildDecision">Builds the hover decision for a hovered offset.</param>
	/// <param name="hoverProvider">The provider that answers a hover request.</param>
	protected void InitializeHover(Func<int, HoverDecision> buildDecision, IHoverProvider hoverProvider)
	{
		EnsureNotDisposed();
		HoverController hoverController = HoverControllerFactory.Create(this, buildDecision, hoverProvider);

		_hoverController?.Dispose();
		_hoverController = hoverController;
	}

	/// <summary>
	/// Gets whether hover tooltips may fall back to diagnostic tooltips for this language.
	/// </summary>
	protected virtual bool CanShowDiagnosticFallback => false;

	/// <summary>
	/// Builds the standard hover decision that always requests hover for the hovered offset.
	/// </summary>
	protected HoverDecision BuildStandardHoverDecision(int hoveredOffset)
	{
		TryGetDiagnosticInfo(hoveredOffset, out Diagnostic? diagnosticInfo);

		return new HoverDecision
		{
			ShouldRequestHover = true,
			RequestOffset = hoveredOffset,
			CanShowHoverContent = true,
			CanShowDiagnosticFallback = CanShowDiagnosticFallback,
			Diagnostic = diagnosticInfo,
		};
	}

	/// <summary>
	/// Initializes background error detection for the language.
	/// </summary>
	/// <param name="diagnosticsProvider">The provider used to source diagnostics (optional).</param>
	protected void InitializeDiagnostics(IDiagnosticsProvider? diagnosticsProvider = null)
	{
		EnsureNotDisposed();
		TextDiagnosticsCoordinator diagnosticsCoordinator = new(this, diagnosticsProvider);

		_diagnosticsCoordinator?.Dispose();
		_diagnosticsCoordinator = diagnosticsCoordinator;
	}

	/// <summary>
	/// Called synchronously when text is being entered into the editor.
	/// </summary>
	protected virtual void OnLanguageTextEntering(TextCompositionEventArgs e) { }

	/// <summary>
	/// Called synchronously after text has been entered into the editor.
	/// </summary>
	protected virtual void OnLanguageTextEntered(TextCompositionEventArgs e) { }

	/// <summary>
	/// Handles language-specific key input, including definition navigation when initialized.
	/// </summary>
	protected virtual async Task OnLanguageKeyDown(KeyEventArgs e)
	{
		if (!IntelliSenseEnabled || _definitionTriggerController is null)
			return;

		await _definitionTriggerController.TryHandleKeyDownAsync(e, CaretOffset).ConfigureAwait(true);
	}

	/// <summary>
	/// Handles language-specific mouse input for definition navigation when initialized.
	/// </summary>
	protected virtual async Task OnLanguagePreviewMouseLeftButtonDown(MouseButtonEventArgs e)
	{
		if (!IntelliSenseEnabled || _definitionTriggerController is null)
			return;

		await _definitionTriggerController.TryHandlePointerNavigationAsync(e).ConfigureAwait(true);
	}

	/// <summary>
	/// Handles hover tooltips and error tooltips for the language.
	/// </summary>
	protected virtual async Task OnLanguageMouseHover(MouseEventArgs e)
	{
		if (!IntelliSenseEnabled)
			return;

		await HandleMouseHover(e).ConfigureAwait(true);

		if (_hoverController is null)
			return;

		await _hoverController.RequestAsync().ConfigureAwait(true);
	}

	/// <summary>
	/// Handles document changes, including live error re-checking when initialized.
	/// </summary>
	protected virtual void OnLanguageTextChanged(EventArgs e)
	{
		if (_diagnosticsCoordinator is null || !IntelliSenseEnabled || !LiveErrorUnderlining)
			return;

		_diagnosticsCoordinator.RunOnIdle(Text);
	}

	#endregion Language seam

	#region Definition navigation

	/// <summary>
	/// Navigates to the definition of the given object name using the specified provider.
	/// </summary>
	/// <param name="definitionProvider">The provider used to resolve the definition.</param>
	/// <param name="objectName">The name of the object to navigate to.</param>
	/// <param name="identifyingObject">An optional discriminator used to disambiguate the target.</param>
	/// <param name="cancellationToken">A token that can cancel the navigation.</param>
	/// <returns><see langword="true"/> if a definition was found and navigated to; otherwise <see langword="false"/>.</returns>
	protected Task<bool> GoToDefinitionAsync(
		IDefinitionProvider definitionProvider,
		string objectName,
		DefinitionDiscriminator? identifyingObject = null,
		CancellationToken cancellationToken = default)
	{
		EnsureNotDisposed();
		ArgumentNullException.ThrowIfNull(definitionProvider);

		return this.GetCodeEditor().GoToDefinitionBySymbolAsync(
			LanguageDocumentUri,
			definitionProvider.GetDefinitionAsync,
			objectName,
			identifyingObject,
			cancellationToken: cancellationToken);
	}

	/// <summary>
	/// Attempts to navigate to the definition at the given offset using the specified providers.
	/// </summary>
	/// <param name="definitionProvider">The provider used to resolve the definition.</param>
	/// <param name="hoverProvider">The provider used to identify the hovered symbol.</param>
	/// <param name="offset">The document offset to inspect.</param>
	/// <param name="cancellationToken">A token that can cancel the navigation.</param>
	/// <returns><see langword="true"/> if a definition was found and navigated to; otherwise <see langword="false"/>.</returns>
	protected Task<bool> TryGoToDefinitionAsync(
		IDefinitionProvider definitionProvider,
		IHoverProvider hoverProvider,
		int offset,
		CancellationToken cancellationToken = default)
	{
		EnsureNotDisposed();
		ArgumentNullException.ThrowIfNull(definitionProvider);
		ArgumentNullException.ThrowIfNull(hoverProvider);

		return this.GetCodeEditor().GoToDefinitionByHoverAsync(
			LanguageDocumentUri,
			definitionProvider.GetDefinitionAsync,
			hoverProvider.GetHoverAsync,
			offset,
			cancellationToken: cancellationToken);
	}

	#endregion Definition navigation
}
