using Nickelony.CodeKit.Editor.Wpf.Rendering;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.TextMate;
using Nickelony.CodeKit.Themes;
using System;
using System.Threading;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// Gives the semantic tokens of a language the style of the current colour theme: the <c>semanticTokenColors</c> of the theme first,
/// then, for a language whose token types are its own, the token rules of the theme through the scope that the type takes.
/// </summary>
/// <remarks>
/// <para>
/// A token that the semantic rules of the theme style (Lua: <c>function</c>, <c>variable.readonly</c>, ...) takes that style, through
/// the CodeKit <see cref="ThemeSemanticTokenStyleResolver"/> for the language. Any other token of a language with an
/// <see cref="ISemanticTokenScopeMap"/> (ClassicScript: <c>ngCommand</c>, <c>constant</c>, ...) takes the colour that the token rules of
/// the theme give the scope of its type below the root scope of the grammar, which is how a theme written for VS Code colours it
/// (the scope table of <c>Themes/README.md</c>). A token with neither has no style, so the colours of the grammar show through.
/// </para>
/// <para>
/// Only what a rule of the theme sets for the scope counts. A theme usually opens with a rule that has no scope and sets the default
/// foreground, and the TextMate resolver starts every scope from it, so a scope that no rule styles would come out in that colour and paint
/// over the colour of the grammar. As in VS Code, such a token keeps the colour of the grammar: the style is what differs from what the
/// root scope alone gets (a rule that gives the scope exactly the default style cannot be told from none, and leaves the grammar colour).
/// </para>
/// <para>
/// The theme is assigned on the thread of the editor, and the editor redraws its lines; the resolver answers from the theme it holds
/// when a line is drawn. Without a theme no token has a style.
/// </para>
/// </remarks>
public sealed class ScriptSemanticTokenStyleResolver : ISemanticTokenStyleResolver
{
	private readonly string _languageId;
	private readonly string _rootScope;

	private ISemanticTokenScopeMap? _scopes;
	private State? _state;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptSemanticTokenStyleResolver"/> class.
	/// </summary>
	/// <param name="languageId">The identifier of the language, which the language selectors of the semantic rules of a theme name.</param>
	/// <param name="rootScope">The root scope name of the grammar of the language, for example <c>source.classicscript</c>.</param>
	/// <param name="scopes">The scopes of the token types of the language, or <see langword="null"/> when it has none.</param>
	public ScriptSemanticTokenStyleResolver(string languageId, string rootScope, ISemanticTokenScopeMap? scopes = null)
	{
		_languageId = languageId;
		_rootScope = rootScope;
		_scopes = scopes;
	}

	/// <summary>
	/// Gets or sets the scopes of the token types of the language.
	/// </summary>
	public ISemanticTokenScopeMap? Scopes
	{
		get => Volatile.Read(ref _scopes);
		set => Volatile.Write(ref _scopes, value);
	}

	/// <summary>
	/// Gets or sets the colour theme that styles the tokens; <see langword="null"/> leaves every token without a style. The editor
	/// draws its lines again after the assignment.
	/// </summary>
	public ColorTheme? Theme
	{
		get => Volatile.Read(ref _state)?.Theme;
		set => Volatile.Write(ref _state, value is null ? null : new State(value, _languageId));
	}

	/// <inheritdoc/>
	public TextRunStyle Resolve(SemanticToken token)
	{
		ArgumentNullException.ThrowIfNull(token);

		if (Volatile.Read(ref _state) is not { } state)
			return TextRunStyle.Empty;

		TextRunStyle style = state.Semantic.Resolve(token);

		if (style.HasFormatting)
			return style;

		if (Scopes?.GetScope(token.Type, token.Modifiers) is not { } scope)
			return style;

		TextMateTokenStyle resolved = state.Scopes.Resolve([_rootScope, scope]);
		TextMateTokenStyle baseline = state.Scopes.Resolve([_rootScope]);

		return state.RunStyles.GetOrAdd(
			resolved.Foreground == baseline.Foreground ? null : resolved.Foreground,
			resolved.IsBold && !baseline.IsBold,
			resolved.IsItalic && !baseline.IsItalic,
			resolved.IsUnderline && !baseline.IsUnderline,
			resolved.IsStrikethrough && !baseline.IsStrikethrough);
	}

	private sealed class State(ColorTheme theme, string languageId)
	{
		public ColorTheme Theme { get; } = theme;

		public ThemeSemanticTokenStyleResolver Semantic { get; } = new(theme.SemanticStyles, languageId);

		public TextMateScopeResolver Scopes { get; } = new(theme.TokenTheme);

		// The styles of this theme only: a new theme starts a new cache, so the session does not keep the styles of every theme it tried.
		public TextRunStyleCache RunStyles { get; } = new();
	}
}
