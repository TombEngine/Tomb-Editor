using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.LanguageFeatures.Controllers.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The semantic-token coloring of one editor: the tokens that the language publishes for the document, painted over the
/// highlighting of the grammar with the styles that the current theme gives each token type.
/// </summary>
/// <remarks>
/// The controller is built for one style resolver. A theme switch only redraws the text view, because the resolver answers
/// from the current theme each time a line is drawn; another resolver builds the controller again (the session does that).
/// </remarks>
internal sealed class SemanticTokenFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly SemanticTokensController _controller;

	public SemanticTokenFeature(
		TextEditor editor,
		DocumentUri documentUri,
		DocumentIdentityPolicy identityPolicy,
		ISemanticTokensSource source,
		ISemanticTokenStyleResolver styleResolver)
	{
		_editor = editor;

		// A second view of a document colors the tokens that the source published before it opened.
		_controller = SemanticTokensControllerFactory.Create(editor.TextArea, documentUri, identityPolicy, source, styleResolver);
	}

	/// <summary>
	/// Draws the visible lines again, for a theme switch that changed what the resolver answers.
	/// </summary>
	public void Redraw()
		=> _editor.TextArea.TextView.Redraw();

	/// <inheritdoc/>
	public void Dispose()
		=> _controller.Dispose();
}
