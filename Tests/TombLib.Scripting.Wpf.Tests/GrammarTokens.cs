using Nickelony.CodeKit.TextMate.Wpf;
using TextMateSharp.Grammars;
using TextMateSharp.Model;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Tokenizes text with the grammar file that a language ships, the way the editor does, so a test can read the scopes of a token.
/// </summary>
internal static class GrammarTokens
{
	/// <summary>
	/// Gets the full path of the grammar file of a language in the program folder of the test.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <returns>The path of the file.</returns>
	public static string GetPath(IScriptLanguage language)
		=> language.Assets.ResolveGrammar(new ScriptResourceLocator(AppContext.BaseDirectory)) ?? throw new AssertFailedException($"{language.DisplayName} has no grammar.");

	/// <summary>
	/// Reads the grammar file of a language.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <returns>The grammar.</returns>
	public static IGrammar Read(IScriptLanguage language)
		=> TextMateGrammarReader.ReadFile(GetPath(language)).Grammar ?? throw new AssertFailedException($"{language.DisplayName} has no readable grammar.");

	/// <summary>
	/// Tokenizes the lines of a text, carrying the state from one line to the next.
	/// </summary>
	/// <param name="grammar">The grammar.</param>
	/// <param name="text">The text; lines end with a line feed or a carriage return and a line feed.</param>
	/// <returns>The tokenized lines.</returns>
	public static IReadOnlyList<GrammarLine> Tokenize(IGrammar grammar, string text)
	{
		List<GrammarLine> lines = [];
		IStateStack? state = null;

		foreach (string line in text.Split('\n').Select(static line => line.TrimEnd('\r')))
		{
			ITokenizeLineResult result = grammar.TokenizeLine(line, state, TimeSpan.FromSeconds(5));

			lines.Add(new GrammarLine(line, [.. result.Tokens.Select(static token => new Token(token.StartIndex, token.EndIndex, [.. token.Scopes]))]));
			state = result.RuleStack;
		}

		return lines;
	}

	/// <summary>
	/// One token of a tokenized line.
	/// </summary>
	/// <param name="Start">The index of the first character.</param>
	/// <param name="End">The index after the last character.</param>
	/// <param name="Scopes">The scopes of the token, outermost first.</param>
	internal sealed record Token(int Start, int End, IReadOnlyList<string> Scopes);

	/// <summary>
	/// A line of text and its tokens.
	/// </summary>
	/// <param name="Text">The text of the line.</param>
	/// <param name="Tokens">The tokens of the line.</param>
	internal sealed record GrammarLine(string Text, IReadOnlyList<Token> Tokens)
	{
		/// <summary>
		/// Gets the scopes of the character where a piece of text starts.
		/// </summary>
		/// <param name="piece">The text; its first occurrence in the line counts.</param>
		/// <param name="fromEnd">Whether the last occurrence counts instead.</param>
		/// <returns>The scopes of the token that holds the first character of the piece, outermost first.</returns>
		public IReadOnlyList<string> ScopesAt(string piece, bool fromEnd = false)
		{
			int index = fromEnd ? Text.LastIndexOf(piece, StringComparison.Ordinal) : Text.IndexOf(piece, StringComparison.Ordinal);

			if (index < 0)
				throw new AssertFailedException($"The line '{Text}' has no '{piece}'.");

			return Tokens.First(token => token.Start <= index && index < token.End).Scopes;
		}

		/// <summary>
		/// Gets the innermost scope of the character where a piece of text starts.
		/// </summary>
		/// <param name="piece">The text; its first occurrence in the line counts.</param>
		/// <param name="fromEnd">Whether the last occurrence counts instead.</param>
		/// <returns>The innermost scope.</returns>
		public string InnermostAt(string piece, bool fromEnd = false)
			=> ScopesAt(piece, fromEnd)[^1];
	}
}
