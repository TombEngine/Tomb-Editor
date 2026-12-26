using Nickelony.CodeKit.Editor.Languages;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The language configuration of a language and the reason it is the default one, when the file could not be used.
/// </summary>
/// <param name="Configuration">
/// The configuration the editor applies: the one read from the file, or <see cref="LanguageConfiguration.Default"/> when
/// the file is missing or invalid.
/// </param>
/// <param name="Issue">
/// Why the file was not used (it is missing, unreadable or not a valid language configuration), or <see langword="null"/>
/// when <paramref name="Configuration"/> was read from the file.
/// </param>
public sealed record ScriptLanguageConfigurationResult(LanguageConfiguration Configuration, string? Issue)
{
	/// <summary>
	/// Gets a value indicating whether the configuration was read from the file.
	/// </summary>
	public bool IsLoaded => Issue is null;
}
