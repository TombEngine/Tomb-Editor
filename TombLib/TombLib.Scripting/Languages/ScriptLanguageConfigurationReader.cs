using Nickelony.CodeKit.Editor.Languages;
using System;
using System.Collections.Concurrent;
using System.IO;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Reads the <c>language-configuration.json</c> that a language names in its assets: comments, brackets, auto-closing
/// pairs, indentation rules, on-enter rules, folding and the word pattern, in the format of Visual Studio Code.
/// </summary>
/// <remarks>
/// <para>
/// A missing or invalid file never stops an editor: the result carries the default configuration (no comments, no
/// pairs, no indentation rules) and the reason, so the host can log it. A language that names no file at all
/// (<see cref="ScriptLanguageAssets.None"/>, plain text) gets the default configuration and no reason. Comment syntax, brackets and
/// indentation come from this file only; a language has no separate comment-syntax type.
/// </para>
/// <para>
/// A file is parsed once and shared: the parse (JSON and regular expressions) is not free, and a session that restores many tabs of
/// one language would pay it for each. An entry is read again when the file changed (its write time and size), so a configuration
/// that a developer edits takes effect in the next editor. A file that cannot be used is not cached.
/// </para>
/// </remarks>
public static class ScriptLanguageConfigurationReader
{
	private static readonly ConcurrentDictionary<string, CachedConfiguration> s_cache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Reads the language configuration of a language.
	/// </summary>
	/// <param name="assets">The assets of the language.</param>
	/// <param name="resources">Resolves the configuration file of the assets to a path.</param>
	/// <returns>The configuration, or the default one and the reason when the file cannot be used.</returns>
	public static ScriptLanguageConfigurationResult Read(ScriptLanguageAssets assets, IScriptResourceLocator resources)
	{
		if (assets.ResolveLanguageConfiguration(resources) is not { } path)
			return new(LanguageConfiguration.Default, null);

		return ReadFile(path);
	}

	/// <summary>
	/// Reads a language configuration file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The configuration, or the default one and the reason when the file cannot be used.</returns>
	public static ScriptLanguageConfigurationResult ReadFile(string path)
	{
		FileInfo file = new(path);

		if (!file.Exists)
			return Fail($"The language configuration '{path}' does not exist.");

		try
		{
			if (s_cache.TryGetValue(path, out CachedConfiguration? cached) && cached.WriteTime == file.LastWriteTimeUtc && cached.Length == file.Length)
				return new(cached.Configuration, null);

			LanguageConfigurationReadResult read = LanguageConfigurationParser.Read(File.ReadAllText(path));

			// A file that a user edits is an expected failure, which the parser returns as an issue; it is not cached.
			if (!read.Succeeded)
				return Fail($"The language configuration '{path}' is not valid: {read.Issue.Message}");

			s_cache[path] = new CachedConfiguration(read.Configuration, file.LastWriteTimeUtc, file.Length);

			return new(read.Configuration, null);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return Fail($"The language configuration '{path}' cannot be read: {exception.Message}");
		}
	}

	private static ScriptLanguageConfigurationResult Fail(string issue)
		=> new(LanguageConfiguration.Default, issue);

	private sealed record CachedConfiguration(LanguageConfiguration Configuration, DateTime WriteTime, long Length);
}
