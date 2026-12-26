namespace TombIDE.Core.Engines;

/// <summary>
/// Where the scripts of an engine are and which files make them valid.
/// </summary>
public sealed record ScriptLayout
{
	/// <summary>The script folder, relative to the engine folder, when the engine fixes it; otherwise <see langword="null"/>.</summary>
	public string? FixedFolder { get; init; }

	/// <summary>The default name of the script folder in the project folder, for an engine whose script folder the user chooses.</summary>
	public string? DefaultCustomFolder { get; init; }

	/// <summary>Whether the user can choose another script folder.</summary>
	public bool AllowsCustomFolder => FixedFolder is null;

	/// <summary>The main script of the project.</summary>
	public required MainScriptRule MainScript { get; init; }

	/// <summary>The file that holds the strings of the default language.</summary>
	public required LanguageFileRule LanguageFile { get; init; }
}

/// <summary>
/// The main script file of an engine.
/// </summary>
/// <param name="Pattern">The file name, or a pattern with <c>*</c>.</param>
/// <param name="SearchesSubfolders">Whether the file is searched in the folders below the script folder too, and the first match is the main script.</param>
public sealed record MainScriptRule(string Pattern, bool SearchesSubfolders = false);

/// <summary>
/// How the file of the default language is named.
/// </summary>
/// <param name="Kind">How the file is found.</param>
/// <param name="Name">The file name pattern of <see cref="LanguageFileKind.PerLanguage"/> (<c>{0}</c> is the language) or the file name of <see cref="LanguageFileKind.Fixed"/>.</param>
public sealed record LanguageFileRule(LanguageFileKind Kind, string? Name = null);

/// <summary>
/// How the file of the default language is found.
/// </summary>
public enum LanguageFileKind
{
	/// <summary>One file per language, named after the language.</summary>
	PerLanguage,

	/// <summary>One file of a fixed name for the one language.</summary>
	Fixed,

	/// <summary>The main script holds the strings.</summary>
	MainScript
}
