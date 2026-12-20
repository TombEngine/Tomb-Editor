using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombIDE.Core.LevelManager;

namespace TombIDE.Agent;

/// <summary>The arguments of a command that acts on one level.</summary>
/// <param name="Level">The level.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record LevelArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>levels.create</c>.</summary>
/// <param name="Name">The name of the level.</param>
/// <param name="DataFileName">The name of the data file.</param>
/// <param name="AddToScript">Whether the level is registered in the scripts.</param>
/// <param name="AmbientSoundId">The ambient sound of the level.</param>
/// <param name="Horizon">Whether the level has a horizon.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record CreateLevelArguments(
	[property: Description("The name of the level. The characters that a path or a script cannot have are removed; the folder of the level is named after it in the levels folder and must be missing or empty.")] string Name,
	[property: Description("The name of the compiled level file, without its extension: letters, digits and underscores; other characters become underscores, as on the New Level page. Empty for the name with its spaces replaced by underscores.")] string? DataFileName = null,
	[property: Description("True to register the level in the scripts of the engine (its script entry and its string), as the Generate script option of the New Level page. True by default.")] bool AddToScript = true,
	[property: Description("The number of the ambient sound or track of the level, for its script entry: 0 or more. Empty for the default of the engine (project.get names it).")] int? AmbientSoundId = null,
	[property: Description("True when the level has a horizon, for its script entry; ignored by an engine without the option. False by default.")] bool Horizon = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>levels.import</c>.</summary>
/// <param name="Prj2File">The <c>.prj2</c> file.</param>
/// <param name="Mode">How the level is imported.</param>
/// <param name="Name">The name of the level.</param>
/// <param name="DataFileName">The name of the data file.</param>
/// <param name="SelectedFiles">The files to copy for <see cref="LevelImportMode.CopySelectedFiles"/>.</param>
/// <param name="UpdateGameSettings">Whether the game settings of the files are set for <see cref="LevelImportMode.KeepInPlace"/>.</param>
/// <param name="AddToScript">Whether the level is registered in the scripts.</param>
/// <param name="AmbientSoundId">The ambient sound of the level.</param>
/// <param name="Horizon">Whether the level has a horizon.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ImportLevelArguments(
	[property: Description("The full path of the .prj2 file of the level to import.")] string Prj2File,
	[property: Description("How the level is imported: CopySpecifiedFile copies the .prj2 file into a new folder of the levels folder, CopySelectedFiles copies the files that selectedFiles names from the folder of the .prj2 file, KeepInPlace lists the folder of the .prj2 file where it is. CopySpecifiedFile by default.")] LevelImportMode Mode = LevelImportMode.CopySpecifiedFile,
	[property: Description("The name of the level. Empty for the name of the .prj2 file.")] string? Name = null,
	[property: Description("The name of the compiled level file, without its extension: letters, digits and underscores; other characters become underscores. Empty for the name with its spaces replaced by underscores.")] string? DataFileName = null,
	[property: Description("For CopySelectedFiles: the names of the .prj2 files to copy, in the folder of prj2File.")] string[]? SelectedFiles = null,
	[property: Description("For KeepInPlace: true to set the game settings of the .prj2 files of the folder to those of the project (the copy modes always do it). False by default.")] bool UpdateGameSettings = false,
	[property: Description("True to register the level in the scripts of the engine. True by default.")] bool AddToScript = true,
	[property: Description("The number of the ambient sound or track of the level, for its script entry: 0 or more. Empty for the default of the engine.")] int? AmbientSoundId = null,
	[property: Description("True when the level has a horizon, for its script entry. False by default.")] bool Horizon = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>levels.addScript</c>.</summary>
/// <param name="Level">The level.</param>
/// <param name="DataFileName">The name of the data file.</param>
/// <param name="AmbientSoundId">The ambient sound of the level.</param>
/// <param name="Horizon">Whether the level has a horizon.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record AddLevelScriptArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description("The name of the compiled level file that the script entry names, without its extension: letters, digits and underscores; other characters become underscores. Empty for the name of the level with its spaces replaced by underscores.")] string? DataFileName = null,
	[property: Description("The number of the ambient sound or track of the level: 0 or more. Empty for the default of the engine.")] int? AmbientSoundId = null,
	[property: Description("True when the level has a horizon; ignored by an engine without the option. False by default.")] bool Horizon = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>A level of a project.</summary>
/// <param name="Index">The position in the list.</param>
/// <param name="Name">The name.</param>
/// <param name="Folder">The folder.</param>
/// <param name="MainFile">The <c>.prj2</c> file that the level opens.</param>
/// <param name="StartupFile">The chosen <c>.prj2</c> file.</param>
/// <param name="Files">The <c>.prj2</c> files of the folder.</param>
/// <param name="Health">Whether the level can be used.</param>
/// <param name="IsListed">Whether the project file lists it.</param>
/// <param name="IsExternal">Whether its folder is outside of the levels folder.</param>
/// <param name="LastWriteUtc">When its main file was written last.</param>
internal sealed record LevelInfo(
	[property: Description("The position of the level in the list of the project, from 0; the game plays them in this order where the scripts say so.")] int Index,
	[property: Description("The name of the level, which names it in the other commands.")] string Name,
	[property: Description("The full path of the folder of the level.")] string Folder,
	[property: Description("The full path of the .prj2 file that the level opens and builds (the chosen one, or else the one written last), or nothing when there is none.")] string? MainFile,
	[property: Description("The name of the .prj2 file that the user chose for the level, or nothing when the level opens the one written last.")] string? StartupFile,
	[property: Description("The names of the .prj2 files of the folder, without the backups of the level editor.")] IReadOnlyList<string> Files,
	[property: Description("Whether the level can be used: Ok, FolderMissing, NoLevelFile or StartupFileMissing.")] string Health,
	[property: Description("Whether the project file lists the level; a level that is not listed was found in the levels folder.")] bool IsListed,
	[property: Description("Whether the folder of the level is outside of the levels folder of the project.")] bool IsExternal,
	[property: Description("When the main .prj2 file was written last, in UTC, or nothing.")] DateTime? LastWriteUtc);

/// <summary>The answer of <c>levels.list</c>.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="LevelsFolder">The levels folder.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
/// <param name="Levels">The levels.</param>
internal sealed record LevelListResult(
	[property: Description("The full path of the .trproj file of the project.")] string ProjectFile,
	[property: Description("The full path of the levels folder.")] string LevelsFolder,
	[property: Description("The fingerprint of the project file; it changes when a level is added, removed, renamed or moved.")] string Fingerprint,
	[property: Description("The levels, in the order of the list of the project.")] IReadOnlyList<LevelInfo> Levels);

/// <summary>What the scripts hold about a level: the answer of <c>levels.getScript</c> and <c>levels.addScript</c>.</summary>
/// <param name="Level">The name of the level.</param>
/// <param name="Target">How the engine registers a level.</param>
/// <param name="ScriptEntryDefined">Whether the script entry is there.</param>
/// <param name="StringDefined">Whether the string is there.</param>
/// <param name="CanChangeScripts">Whether the project has a Scripting Studio.</param>
internal sealed record LevelScriptResult(
	[property: Description("The name of the level.")] string Level,
	[property: Description("How the engine registers a level in its scripts: ClassicScript (a section of Script.txt and a string of the language file), LuaFile (a Lua file of the level) or GameflowFile (an entry of gameflow.json5).")] string Target,
	[property: Description("Whether the scripts have the entry of the level.")] bool ScriptEntryDefined,
	[property: Description("Whether the language file has the name of the level (for an engine whose levels have one).")] bool StringDefined,
	[property: Description("Whether the project has a Scripting Studio that reads and writes its scripts; without it nothing is known and nothing is written.")] bool CanChangeScripts);

/// <summary>The answer of <c>levels.create</c> and <c>levels.import</c>.</summary>
/// <param name="Level">The new level.</param>
/// <param name="Script">What the scripts hold about it.</param>
/// <param name="ScriptProblem">Why it was not registered.</param>
/// <param name="GameSettingsFailures">The files whose game settings were not set.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record LevelChangeResult(
	[property: Description("The new level, as levels.list lists it.")] LevelInfo Level,
	[property: Description("What the scripts hold about the level after the command.")] LevelScriptResult Script,
	[property: Description("Why the level was not registered in the scripts when that was asked for, or nothing.")] string? ScriptProblem,
	[property: Description("The .prj2 files whose game settings could not be set to those of the project, with the reason; the level is there anyway.")] IReadOnlyList<string> GameSettingsFailures,
	[property: Description("The fingerprint of the project file after the change.")] string Fingerprint);
