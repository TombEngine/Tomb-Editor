using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// What the studio needs from the project model of the host: the contract table of plan section 2.7, one member per row.
/// </summary>
/// <remarks>
/// The old TombIDE implements it over <c>IDE</c> and <c>IGameProject</c>, the new one over a <c>ProjectSession</c>. Only the workspace factory of the studio reads it (plan T25); a later
/// project model implements it again and nothing else changes. Keep the members in step with the table when a phase adds a need. Paths
/// are full paths; a member that can be absent says so.
/// </remarks>
public interface IScriptingStudioProjectSource
{
	/// <summary>
	/// Gets the project root folder, which also holds the state folder (<c>.tide</c>).
	/// </summary>
	string ProjectRoot { get; }

	/// <summary>
	/// Gets the display name of the project.
	/// </summary>
	string DisplayName { get; }

	/// <summary>
	/// Gets the folder that holds the script files; it can lie outside the project root or be the root itself.
	/// </summary>
	string ScriptFolder { get; }

	/// <summary>
	/// Gets the engine folder that the builders write their output to.
	/// </summary>
	string EngineFolder { get; }

	/// <summary>
	/// Gets the full path of the engine executable, or <see langword="null"/> when the project has none.
	/// </summary>
	string? EngineExecutable { get; }

	/// <summary>
	/// Gets the id of the engine of the project, as the host names its engines (<c>ten</c>, <c>trng</c>, <c>tr2x</c>). The studio keeps it for diagnostics and never branches on
	/// it: what an engine means for the scripts is its <see cref="ScriptProfileId"/>.
	/// </summary>
	string EngineId { get; }

	/// <summary>
	/// Gets the id of the script profile that serves the engine (<c>ten</c>, <c>trng</c>, <c>tr4</c>, <c>trx</c>, or <c>plain</c> for an engine without scripts). The host takes it
	/// from its own engine data, so the studio holds no table of engines: a new engine that reuses a profile needs no change in the studio.
	/// </summary>
	string ScriptProfileId { get; }

	/// <summary>
	/// Gets the version of the engine of the project (the TRX engines, whose language rules depend on it), or <see langword="null"/> when it is not known.
	/// </summary>
	Version? EngineVersion { get; }

	/// <summary>
	/// Gets the main script file (<c>Script.txt</c>, <c>Gameflow.lua</c> or <c>gameflow.json5</c>), which opens when no tab is restored.
	/// </summary>
	string? MainScriptFile { get; }

	/// <summary>
	/// Gets the names of the game languages of the project.
	/// </summary>
	IReadOnlyList<string> GameLanguageNames { get; }

	/// <summary>
	/// Gets the default game language file (<c>English.txt</c>, <c>Strings.lua</c>), or <see langword="null"/> when the engine has none.
	/// </summary>
	string? DefaultLanguageFile { get; }

	/// <summary>
	/// Gets the folder that holds the plugins of the engine, or <see langword="null"/> when the engine has no plugins.
	/// </summary>
	string? PluginsFolder { get; }

	/// <summary>
	/// Gets the levels of the project.
	/// </summary>
	IReadOnlyList<ScriptingLevelInfo> Levels { get; }
}
