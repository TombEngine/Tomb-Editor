using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Controllers.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SignatureHelp;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The signature-help popup of one editor: the signature of the call at the caret with the active parameter first.
/// </summary>
internal sealed class SignatureHelpFeature : IDisposable
{
	private const string Fence = "```";

	private readonly TextEditor _editor;
	private readonly ScriptEditorPresentation _presentation;
	private readonly SignatureHelpPresenter _presenter;
	private readonly SignatureHelpController _controller;

	public SignatureHelpFeature(
		TextEditor editor,
		ISignatureHelpProvider provider,
		DocumentUri documentUri,
		ScriptEditorPresentation presentation,
		ILogger? logger)
	{
		_editor = editor;
		_presentation = presentation;
		_presenter = new SignatureHelpPresenter(editor.TextArea, BuildContent);

		_controller = SignatureHelpControllerFactory.Create(
			editor.TextArea,
			provider,
			_presenter,
			buildRequest: (offset, context) => new SignatureHelpRequest(documentUri, _editor.Text, offset, context),
			logger: logger);
	}

	/// <summary>
	/// Gets a value indicating whether the popup is open.
	/// </summary>
	public bool IsVisible => _presenter.IsOpen;

	/// <summary>
	/// Asks the provider for the signature at the caret and shows it.
	/// </summary>
	/// <returns><see langword="true"/> when a signature was shown.</returns>
	public Task<bool> RequestAsync()
		=> _controller.RequestAsync(_editor.CaretOffset);

	/// <inheritdoc/>
	public void Dispose()
	{
		_controller.Dispose();
		_presenter.Dispose();
	}

	/// <summary>
	/// Builds what the popup shows for an answer: the signature, the active parameter first, and the documentation.
	/// </summary>
	/// <param name="information">The answer of the provider.</param>
	/// <returns>The content.</returns>
	internal UIElement BuildContent(SignatureHelpInformation information)
	{
		SignatureInformation signature = information.ActiveSignature;
		List<string> parts = [$"{Fence}\n{signature.Label}\n{Fence}"];

		// The parameter under the caret leads, because it is what the user types next.
		if (information.ActiveParameterIndex is int index && index < signature.Parameters.Count)
		{
			ParameterInformation parameter = signature.Parameters[index];
			string documentation = parameter.Documentation is { } text ? $": {text.Value}" : string.Empty;

			parts.Add($"**{parameter.Label}**{documentation}");
		}

		if (signature.Documentation is { } summary)
			parts.Add(summary.Value);

		return _presentation.RenderMarkdown(string.Join("\n\n", parts));
	}
}
