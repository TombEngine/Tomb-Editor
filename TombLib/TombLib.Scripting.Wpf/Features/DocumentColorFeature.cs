using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.Wpf.DocumentColors;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The color swatches of one editor: a swatch in front of each color the language finds, and the writing of a picked color back
/// as text through the color presentations of the language.
/// </summary>
internal sealed class DocumentColorFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly DocumentColorController _controller;
	private readonly DocumentColorGenerator _generator;

	public DocumentColorFeature(
		TextEditor editor,
		IDocumentColorProvider provider,
		IColorPresentationProvider? presentations,
		DocumentUri documentUri,
		ILogger? logger)
	{
		_editor = editor;

		// The controller asks the document color provider itself for presentations, so a language that answers them with
		// another object gets the two joined.
		IDocumentColorProvider joined = presentations is null || provider is IColorPresentationProvider
			? provider
			: new JoinedColorProvider(provider, presentations);

		DocumentColorGenerator? generator = null;

		_controller = DocumentColorControllerFactory.Create(
			editor,
			documentUri,
			joined,
			configureGenerator: created =>
			{
				generator = created;
				created.ColorActivated += (_, e) => ColorActivated?.Invoke(this, e.Color);
			},
			logger: logger);

		_generator = generator ?? throw new InvalidOperationException("The factory did not configure the generator.");
	}

	/// <summary>
	/// Occurs when the user clicks the swatch of a color; the application shows its color picker.
	/// </summary>
	public event EventHandler<DocumentColor>? ColorActivated;

	/// <summary>
	/// Gets or sets a value indicating whether the swatches are asked for and drawn.
	/// </summary>
	public bool IsEnabled
	{
		get => _controller.IsEnabled;
		set => _controller.IsEnabled = value;
	}

	/// <summary>
	/// Finds the color at the caret, for the command that changes it from the keyboard.
	/// </summary>
	/// <returns>The color whose text holds the caret, or <see langword="null"/>.</returns>
	public DocumentColor? FindAtCaret()
	{
		int caret = _editor.CaretOffset;

		foreach (DocumentColor color in _generator.Colors)
		{
			if (color.Range.Offset <= caret && caret <= color.Range.EndOffset)
				return color;
		}

		return null;
	}

	/// <summary>
	/// Lists the ways to write a color.
	/// </summary>
	/// <param name="color">The color to write.</param>
	/// <param name="replacement">The color the user picked, or <see langword="null"/> to write the color as it is.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The presentations; empty when the language cannot write the color.</returns>
	public Task<IReadOnlyList<ColorPresentation>> GetPresentationsAsync(
		DocumentColor color,
		RgbColor? replacement = null,
		CancellationToken cancellationToken = default)
		=> _controller.GetPresentationsAsync(color, replacement, cancellationToken);

	/// <summary>
	/// Writes a presentation that <see cref="GetPresentationsAsync"/> returned into the document.
	/// </summary>
	/// <param name="presentation">The presentation to write.</param>
	/// <returns><see langword="true"/> when the text was changed.</returns>
	public bool TryApply(ColorPresentation presentation)
		=> _controller.TryApplyPresentation(presentation);

	/// <inheritdoc/>
	public void Dispose()
		=> _controller.Dispose();

	private sealed class JoinedColorProvider(IDocumentColorProvider colors, IColorPresentationProvider presentations)
		: IDocumentColorProvider, IColorPresentationProvider
	{
		public Task<IReadOnlyList<DocumentColor>?> GetDocumentColorsAsync(DocumentColorRequest request, CancellationToken cancellationToken = default)
			=> colors.GetDocumentColorsAsync(request, cancellationToken);

		public Task<IReadOnlyList<ColorPresentation>> GetColorPresentationsAsync(
			ColorPresentationRequest request,
			CancellationToken cancellationToken = default)
			=> presentations.GetColorPresentationsAsync(request, cancellationToken);
	}
}
