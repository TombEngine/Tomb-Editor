using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.TextMate;
using Nickelony.Toolkit.ColorSpaces;
using System.Windows.Media;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Theming.Wpf;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Reads the color that a theme gives a token: the TextMate rules for the scopes of a grammar token, and the semantic token styles
/// of the host for a semantic token.
/// </summary>
internal static class ThemeProbe
{
	/// <summary>
	/// The color and the traits that a token gets.
	/// </summary>
	/// <param name="Color">The foreground as <c>#RRGGBB</c>, or <see langword="null"/> when no rule styles the token.</param>
	/// <param name="IsBold">Whether the text is bold.</param>
	/// <param name="IsItalic">Whether the text is italic.</param>
	public sealed record Look(string? Color, bool IsBold, bool IsItalic)
	{
		public override string ToString()
			=> $"{Color ?? "none"}{(IsBold ? " bold" : string.Empty)}{(IsItalic ? " italic" : string.Empty)}";
	}

	private static readonly Lazy<Bundled> s_bundled = new(ReadBundled);

	/// <summary>
	/// Gets the bundled themes of the application, in the order of the catalog (the built-in themes of the window are not among them).
	/// </summary>
	public static IReadOnlyList<ThemeCatalogEntry> Themes => s_bundled.Value.Entries;

	/// <summary>
	/// Gets every theme that the application ships, the DarkUI themes of the window and the bundled files, each with its code theme.
	/// </summary>
	public static IReadOnlyList<ShippedTheme> ShippedThemes => s_bundled.Value.Shipped;

	/// <summary>
	/// Gets the files of the bundled folder that could not be read.
	/// </summary>
	public static IReadOnlyList<ThemeFileIssue> Issues => s_bundled.Value.Issues;

	public static ColorTheme GetTheme(string id)
		=> s_bundled.Value.Themes.TryGetValue(id, out ColorTheme? theme) ? theme : throw new AssertFailedException($"The theme '{id}' is not bundled.");

	/// <summary>
	/// Gets the color of the editor's plain text.
	/// </summary>
	public static string GetForeground(ColorTheme theme)
		=> theme.EditorColors.TryGetValue("EditorSurfaceForeground", out ArgbColor color) ? Hex(color) : throw new AssertFailedException($"{theme.Name} has no foreground.");

	public static string GetBackground(ColorTheme theme)
		=> theme.EditorColors.TryGetValue("EditorSurfaceBackground", out ArgbColor color) ? Hex(color) : throw new AssertFailedException($"{theme.Name} has no background.");

	/// <summary>
	/// Gets what the token rules of the theme give the scopes of a grammar token.
	/// </summary>
	public static Look Scopes(ColorTheme theme, IReadOnlyList<string> scopes)
		=> Convert(new TextMateScopeResolver(theme.TokenTheme).Resolve(scopes));

	/// <summary>
	/// Gets what the token rules of the theme give the token that holds the first character of a piece of text.
	/// </summary>
	public static Look At(ColorTheme theme, GrammarTokens.GrammarLine line, string piece, bool fromEnd = false)
		=> Scopes(theme, line.ScopesAt(piece, fromEnd));

	/// <summary>
	/// Gets what the plain text of a language looks like in a theme: the scopes that no rule of the theme matches.
	/// </summary>
	public static Look Plain(ColorTheme theme, IScriptLanguage language)
		=> Scopes(theme, [RootScope(language), "text.plain.nomatch"]);

	/// <summary>
	/// Gets the style of a semantic token as the editor host resolves it.
	/// </summary>
	public static Look Semantic(IScriptLanguage language, ColorTheme theme, string type, params string[] modifiers)
	{
		ScriptSemanticTokenStyleResolver resolver = new(language.Id.Value, RootScope(language), language.SemanticTokenScopes) { Theme = theme };

		return Convert(resolver.Resolve(new SemanticToken(new TextRange(0, 1), type, modifiers)));
	}

	private static string RootScope(IScriptLanguage language)
		=> language.Assets.GrammarScopeName ?? throw new AssertFailedException($"{language.DisplayName} has no grammar.");

	public static string Hex(ArgbColor color)
		=> color.ToHex(includeAlpha: false);

	// The catalog is read once and the service is disposed at once: it owns the contributor slot of the theme manager while it lives, and these tests apply no theme.
	private static Bundled ReadBundled()
	{
		using var service = new AppThemeService(new AppThemeOptions(ThemeSelectionStore.InMemory(), Path.Combine(Path.GetTempPath(), "tomb-theme-probe-" + Guid.NewGuid().ToString("N"))));

		ThemeCatalogEntry[] entries = [.. service.Catalog.Entries.Where(static entry => entry.Source == ThemeSource.Bundled)];
		ShippedTheme[] shipped = [.. service.Catalog.Entries.Where(static entry => entry.Source != ThemeSource.User).Select(entry => new ShippedTheme(entry.Id, entry.Label, entry.Source, service.GetCodeTheme(entry)!))];

		return new Bundled(entries, service.Catalog.Issues, entries.ToDictionary(static entry => entry.Id, entry => service.GetCodeTheme(entry)!, StringComparer.OrdinalIgnoreCase), shipped);
	}

	/// <summary>
	/// A theme that the application ships.
	/// </summary>
	/// <param name="Id">The id of the theme in the catalog.</param>
	/// <param name="Name">The label of the theme.</param>
	/// <param name="Source">Whether the window has the theme built in or bundles it as a file.</param>
	/// <param name="Theme">The code theme: the token rules and the semantic styles.</param>
	public sealed record ShippedTheme(string Id, string Name, ThemeSource Source, ColorTheme Theme);

	private sealed record Bundled(IReadOnlyList<ThemeCatalogEntry> Entries, IReadOnlyList<ThemeFileIssue> Issues, Dictionary<string, ColorTheme> Themes, IReadOnlyList<ShippedTheme> Shipped);

	private static Look Convert(TokenStyle style)
		=> new(style.Foreground is { } color ? Hex(color) : null, style.IsBold, style.IsItalic);

	private static Look Convert(Nickelony.CodeKit.Editor.Wpf.Rendering.TextRunStyle style)
		=> new(
			style.Foreground is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : null,
			style.IsBold,
			style.IsItalic);
}
