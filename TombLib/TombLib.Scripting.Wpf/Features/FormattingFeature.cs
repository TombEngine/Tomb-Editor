using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Formatting;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The formatting of one editor: the whole document, the selection, and the lines that the language formats as the user types.
/// </summary>
internal sealed class FormattingFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly DocumentUri _documentUri;
	private readonly IFormattingProvider? _provider;
	private readonly IRangeFormattingProvider? _rangeProvider;
	private readonly FormattingService _service = new();
	private readonly IDisposable? _onTypeFormatting;

	public FormattingFeature(
		TextEditor editor,
		DocumentUri documentUri,
		IFormattingProvider? provider,
		IRangeFormattingProvider? rangeProvider,
		IOnTypeFormattingProvider? onTypeProvider,
		ILogger? logger = null)
	{
		_editor = editor;
		_documentUri = documentUri;
		_provider = provider;
		_rangeProvider = rangeProvider;

		_onTypeFormatting = onTypeProvider is null
			? null
			: _service.AttachOnTypeFormatting(editor, documentUri, onTypeProvider, optionsFactory: CreateOptions, logger);
	}

	/// <summary>
	/// Gets a value indicating whether the language formats a whole document.
	/// </summary>
	public bool CanFormat => _provider is not null;

	/// <summary>
	/// Gets a value indicating whether the language formats a selection.
	/// </summary>
	public bool CanFormatSelection => _rangeProvider is not null;

	/// <summary>
	/// Formats the whole document in one undo step.
	/// </summary>
	/// <returns>What the formatter did.</returns>
	public Task<FormattingOutcome> FormatAsync()
	{
		if (_provider is not { } provider)
			return Task.FromResult(FormattingOutcome.NothingToApply);

		return _service.FormatDocumentAsync(_editor.GetCodeEditor(), provider, _documentUri, CreateOptions());
	}

	/// <summary>
	/// Formats the selected text in one undo step.
	/// </summary>
	/// <returns>What the formatter did; <see cref="FormattingOutcome.NothingToApply"/> when nothing is selected.</returns>
	public Task<FormattingOutcome> FormatSelectionAsync()
	{
		if (_rangeProvider is not { } provider || _editor.SelectionLength == 0)
			return Task.FromResult(FormattingOutcome.NothingToApply);

		TextRange range = new(_editor.SelectionStart, _editor.SelectionLength);

		return _service.FormatRangeAsync(_editor.GetCodeEditor(), provider, _documentUri, range, CreateOptions());
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _onTypeFormatting?.Dispose();

	private FormattingOptions CreateOptions()
		=> new() { TabSize = _editor.Options.IndentationSize, InsertSpaces = _editor.Options.ConvertTabsToSpaces };
}
