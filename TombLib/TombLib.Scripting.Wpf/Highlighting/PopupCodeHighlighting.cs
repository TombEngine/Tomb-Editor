using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.TextMate;
using Nickelony.CodeKit.TextMate.Wpf;
using System;
using System.Windows;
using TextMateSharp.Grammars;

namespace TombLib.Scripting.Wpf.Highlighting;

/// <summary>
/// Colours the fenced code of the Markdown in a popup (the hover, the signature help and the documentation of a completion item) with the highlighter of the editor: the TextMate
/// grammar of the language that the fence names, and the colour theme of the editor.
/// </summary>
/// <remarks>
/// <para>
/// The renderer asks the callback for every code block before it resolves the language itself. A fence that names a language of the application (the language of the editor, or another
/// one that the application knows) is coloured by that grammar, and an untagged fence is code of the document, as in VS Code. A fence that names a language nobody knows, and an indented
/// block, are left to the renderer, which colours what its own definitions know.
/// </para>
/// <para>
/// The tokenizer of a session runs on a thread of its own, so a session lives as long as the editor of the code block is loaded: it starts when the popup shows the block and stops when the
/// popup goes.
/// </para>
/// </remarks>
/// <param name="resolveGrammar">Gives the grammar file of the language a fence names (empty for an untagged fence), or <see langword="null"/> when there is none.</param>
/// <param name="tokenTheme">Gives the colours of the scopes, at the time a block is shown.</param>
/// <param name="logger">Receives the reason that a grammar was not used.</param>
internal sealed class PopupCodeHighlighting(Func<string, string?> resolveGrammar, Func<TextMateTokenTheme> tokenTheme, ILogger logger)
{
	/// <summary>
	/// Colours a code block, as the callback of the renderer.
	/// </summary>
	/// <param name="editor">The editor of the code block, whose text is set.</param>
	/// <param name="language">The first word of the info string of the fence, empty for an untagged fence, or <see langword="null"/> for an indented block.</param>
	/// <returns><see langword="true"/> when the block is coloured here and the renderer leaves it alone.</returns>
	public bool Install(TextEditor editor, string? language)
	{
		if (language is null || resolveGrammar(language.Trim()) is not { } path || ScriptGrammarCache.TryGet(path, logger) is not { } grammar)
			return false;

		TextMateHighlightingSession? session = null;

		editor.Loaded += (_, _) => session ??= StartSession(editor, grammar);

		editor.Unloaded += (_, _) =>
		{
			session?.Dispose();
			session = null;
		};

		return true;
	}

	private TextMateHighlightingSession StartSession(TextEditor editor, IGrammar grammar)
		=> TextMateHighlightingSession.Start(editor.TextArea.TextView, grammar, tokenTheme(), logger);
}
