using Nickelony.CodeKit.Editor.Languages;
using System;
using System.IO;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Reads the <c>language-configuration.json</c> that a language names in its assets: comments, brackets, auto-closing
/// pairs, indentation rules, on-enter rules, folding and the word pattern, in the format of Visual Studio Code.
/// </summary>
/// <remarks>
/// A missing or invalid file never stops an editor: the result carries the default configuration (no comments, no
/// pairs, no indentation rules) and the reason, so the host can log it. Comment syntax, brackets and indentation come from this
/// file only; a language has no separate comment-syntax type.
/// </remarks>
public static class ScriptLanguageConfigurationReader
{
	/// <summary>
	/// Reads the language configuration of a language.
	/// </summary>
	/// <param name="assets">The assets of the language.</param>
	/// <param name="resources">Resolves the configuration file of the assets to a path.</param>
	/// <returns>The configuration, or the default one and the reason when the file cannot be used.</returns>
	public static ScriptLanguageConfigurationResult Read(ScriptLanguageAssets assets, IScriptResourceLocator resources)
		=> ReadFile(assets.LanguageConfiguration.Resolve(resources));

	/// <summary>
	/// Reads a language configuration file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The configuration, or the default one and the reason when the file cannot be used.</returns>
	public static ScriptLanguageConfigurationResult ReadFile(string path)
	{
		if (!File.Exists(path))
			return Fail($"The language configuration '{path}' does not exist.");

		try
		{
			return new(LanguageConfigurationParser.Parse(File.ReadAllText(path)), null);
		}
		catch (FormatException exception)
		{
			return Fail($"The language configuration '{path}' is not valid: {exception.Message}");
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return Fail($"The language configuration '{path}' cannot be read: {exception.Message}");
		}
	}

	private static ScriptLanguageConfigurationResult Fail(string issue)
		=> new(LanguageConfiguration.Default, issue);
}
