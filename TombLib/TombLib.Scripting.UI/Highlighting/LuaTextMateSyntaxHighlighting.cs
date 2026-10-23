using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using Nickelony.IDEKit.AvalonEdit.TextMate;
using Nickelony.IDEKit.TextMate;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using TextMateSharp.Grammars;
using TextMateSharp.Model;
using TextMateSharp.Registry;

namespace TombLib.Scripting.UI.Highlighting;

/// <summary>
/// Installs TextMate-based syntax highlighting on a Lua <see cref="TextEditor"/>.
/// </summary>
public static class LuaTextMateSyntaxHighlighting
{
	private static readonly Lazy<IGrammar?> GrammarState = new(LoadGrammarState);
	private static readonly TextMateTokenTheme DefaultTheme = LuaBuiltInTextMateThemeDefaults.CreateDefaultTextMateTheme();

	/// <summary>
	/// Tries to install the default TextMate highlighting on the given editor.
	/// </summary>
	/// <param name="editor">The editor to install highlighting on.</param>
	/// <param name="installation">The installation created when the install succeeds.</param>
	/// <returns><c>true</c> when the installation succeeded; otherwise, <c>false</c>.</returns>
	public static bool TryInstall(TextEditor editor, [NotNullWhen(true)] out LuaTextMateInstallation? installation)
		=> TryInstall(editor, DefaultTheme, out installation);

	/// <summary>
	/// Tries to install the given TextMate theme highlighting on the given editor.
	/// </summary>
	/// <param name="editor">The editor to install highlighting on.</param>
	/// <param name="theme">The token theme to apply.</param>
	/// <param name="installation">The installation created when the install succeeds.</param>
	/// <returns><c>true</c> when the installation succeeded; otherwise, <c>false</c>.</returns>
	public static bool TryInstall(TextEditor editor, TextMateTokenTheme theme, [NotNullWhen(true)] out LuaTextMateInstallation? installation)
	{
		installation = null;

		if (editor?.Document is null)
			return false;

		IGrammar? grammar = GrammarState.Value;

		if (grammar is null)
			return false;

		// The session starts the tokenizer after its colorizer listens, and installs the colorizer below the other line transformers.
		installation = new LuaTextMateInstallation(TextMateHighlightingSession.Start(editor.TextArea.TextView, grammar, theme ?? DefaultTheme));
		return true;
	}

	/// <summary>
	/// Loads the fallback highlighting definition used when the grammar is unavailable.
	/// </summary>
	/// <returns>The fallback highlighting definition, or <c>null</c> when it cannot be loaded.</returns>
	public static IHighlightingDefinition? LoadFallbackHighlighting()
		=> LuaFallbackHighlightingLoader.Load();

	private static IGrammar? LoadGrammarState()
	{
		string grammarFilePath = Path.Combine(AppContext.BaseDirectory, "Configs", "TextEditors", "Grammars", "Lua", "lua.tmLanguage.json");

		if (!File.Exists(grammarFilePath))
			return null;

		var registry = new Registry(new RegistryOptions(ThemeName.DarkPlus));
		return registry.LoadGrammarFromPathSync(grammarFilePath, 0, new Dictionary<string, int>());
	}
}

/// <summary>
/// Owns the resources of an installed TextMate highlighting session.
/// </summary>
public sealed class LuaTextMateInstallation : IDisposable
{
	private readonly TextMateHighlightingSession _session;

	internal LuaTextMateInstallation(TextMateHighlightingSession session)
		=> _session = session;

	/// <summary>
	/// Gets the TextMate model backing the highlighting.
	/// </summary>
	public TMModel Model => _session.Model;

	/// <summary>
	/// Disposes the highlighting session, which removes its colorizer from the editor.
	/// </summary>
	public void Dispose()
		=> _session.Dispose();
}