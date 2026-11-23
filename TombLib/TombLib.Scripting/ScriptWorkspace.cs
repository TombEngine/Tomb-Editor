using System;
using System.Linq;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting;

/// <summary>
/// Describes the folders and the engine profile of one open project, as the scripting libraries see it.
/// </summary>
/// <remarks>
/// A workspace carries no game version and no reference to the project model of the host. The host builds it
/// from its project and picks the engine profile.
/// </remarks>
/// <param name="ProjectRoot">The project root folder, which also holds the state folder.</param>
/// <param name="ScriptFolder">The folder that holds the script files; it can lie outside the project root or equal it.</param>
/// <param name="EngineFolder">The engine folder that builders write their output to.</param>
/// <param name="Profile">The engine profile of the project.</param>
/// <param name="Resources">The locator of the content files that ship with the application.</param>
public sealed record ScriptWorkspace(
	string ProjectRoot,
	string ScriptFolder,
	string EngineFolder,
	ScriptEngineProfile Profile,
	IScriptResourceLocator Resources)
{
	/// <summary>
	/// Gets the folder that holds the plugin scripts and libraries of the engine, or <see langword="null"/> when the project has none.
	/// </summary>
	/// <remarks>
	/// Only engines with plugins use it (TRNG: the compiler reads the plugin scripts from it). The host reads it from its project model.
	/// </remarks>
	public string? PluginsFolder { get; init; }

	/// <summary>
	/// Gets the full path of the engine executable, or <see langword="null"/> when the project has none.
	/// </summary>
	/// <remarks>
	/// Builders that gate on the engine version read it (the GameFlow builder for TR3). The host reads it from its project model.
	/// </remarks>
	public string? EngineExecutable { get; init; }

	/// <summary>
	/// Gets the version of the engine of the project, or <see langword="null"/> when it is not known.
	/// </summary>
	/// <remarks>
	/// A language module may hand it to the options of its binding (the TRX removed-keyword rules depend on it); it is a number, never the identity of the engine.
	/// The host reads it from its project model.
	/// </remarks>
	public Version? EngineVersion { get; init; }

	/// <summary>
	/// Gets the full path of the main script file of the engine (<c>Script.txt</c>, <c>Gameflow.lua</c>, <c>gameflow.json5</c>), or <see langword="null"/> when the engine has none.
	/// </summary>
	/// <remarks>
	/// The engine script integrations edit it when a level is registered. The host reads it from its project model.
	/// </remarks>
	public string? MainScriptFile { get; init; }

	/// <summary>
	/// Gets the full path of the language file of the default game language (<c>English.txt</c>, <c>Strings.lua</c>), or <see langword="null"/> when the engine has none.
	/// </summary>
	/// <remarks>
	/// The engine script integrations add the level names to it. The host reads it from its project model.
	/// </remarks>
	public string? DefaultLanguageFile { get; init; }

	/// <summary>
	/// Gets the full path of the folder that a language binding is rooted at.
	/// </summary>
	/// <param name="binding">The language binding.</param>
	/// <returns>The script folder combined with <see cref="LanguageBinding.RootFolder"/>.</returns>
	/// <exception cref="ArgumentException">The root folder of <paramref name="binding"/> is rooted or has a <c>..</c> segment.</exception>
	public string GetBindingRoot(LanguageBinding binding)
		=> BindingRoot.GetFullPath(ScriptFolder, binding.RootFolder);

	/// <summary>
	/// Gets the full path of the folder that the first binding of a language is rooted at.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <returns>The root of the first binding of <paramref name="language"/>; <see cref="ScriptFolder"/> when the profile has none.</returns>
	/// <exception cref="ArgumentException">The root folder of the binding is rooted or has a <c>..</c> segment.</exception>
	public string GetBindingRoot(ScriptLanguageId language)
	{
		LanguageBinding? binding = Profile.Languages.FirstOrDefault(candidate => candidate.Language == language);

		return binding is null ? ScriptFolder : GetBindingRoot(binding);
	}
}
