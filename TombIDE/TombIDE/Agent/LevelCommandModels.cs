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
/// <param name="Repairs">The files whose level was repaired.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record LevelChangeResult(
	[property: Description("The new level, as levels.list lists it.")] LevelInfo Level,
	[property: Description("What the scripts hold about the level after the command.")] LevelScriptResult Script,
	[property: Description("Why the level was not registered in the scripts when that was asked for, or nothing.")] string? ScriptProblem,
	[property: Description("The .prj2 files whose game settings could not be set to those of the project, with the reason and, for a copy, the wads, textures and other files that it does not find from its new folder; the level is there anyway.")] IReadOnlyList<string> GameSettingsFailures,
	[property: Description("The .prj2 files of an older Tomb Editor whose level was changed when it was read, each with what was changed and where. Tell the user: the files are written, so Tomb Editor does not say it again.")] IReadOnlyList<string> Repairs,
	[property: Description("The fingerprint of the project file after the change.")] string Fingerprint);

/// <summary>The arguments of <c>levels.rename</c>.</summary>
/// <param name="Level">The level.</param>
/// <param name="NewName">The new name.</param>
/// <param name="RenameFolder">Whether the folder is renamed with it.</param>
/// <param name="RenameScriptEntries">Whether the script entries are renamed with it.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record RenameLevelArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description("The new name of the level. The characters that a path or a script cannot have are removed; no other level of the project may have the name (the case does not count).")] string NewName,
	[property: Description("True to rename the folder of the level after the name, false to keep it. Empty for what the Rename Level dialog switches on: the folder is renamed when the level is inside the levels folder. True for an external level is refused.")] bool? RenameFolder = null,
	[property: Description("True to rename the script entry and the string of the level with it (the Scripting Studio changes them as one change), false to keep them. Empty for what the dialog switches on: they are renamed when the scripts have every entry that the engine keeps for a level (levels.getScript tells). True when an entry is missing is refused.")] bool? RenameScriptEntries = null,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>levels.move</c>.</summary>
/// <param name="Level">The level.</param>
/// <param name="Index">The new position.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record MoveLevelArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description("The position that the level gets in the list of the project, from 0 (the first) to the number of levels less one (the last); the levels between move by one.")] int Index,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>levels.setStartupFile</c>.</summary>
/// <param name="Level">The level.</param>
/// <param name="File">The <c>.prj2</c> file, or <see langword="null"/> for the one written last.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record SetLevelStartupFileArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description("The .prj2 file that the level opens and levels.build builds: its name as levels.list lists it in files (the case does not count; a backup of the level editor may be named too), or its full path in the folder of the level. Empty for no chosen file: the level then opens the .prj2 file written last, as Latest file of the level details of the Level Manager.")] string? File = null,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>levels.setStartupFile</c>.</summary>
/// <param name="Level">The level after the change.</param>
/// <param name="PreviousStartupFile">The file that the level had chosen before.</param>
/// <param name="Changed">Whether the choice changed.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record LevelStartupFileResult(
	[property: Description("The level after the change, as levels.list lists it: startupFile is the chosen file and mainFile the one that the level opens and builds now.")] LevelInfo Level,
	[property: Description("The name of the .prj2 file that the level had chosen before, or nothing when it opened the one written last.")] string? PreviousStartupFile,
	[property: Description("Whether the choice changed; naming the file that the level has chosen already writes nothing.")] bool Changed,
	[property: Description("The fingerprint of the project file after the command.")] string Fingerprint);

/// <summary>The answer of <c>levels.rename</c>.</summary>
/// <param name="Level">The level after the rename.</param>
/// <param name="OldName">The name before.</param>
/// <param name="FolderRenamed">Whether the folder was renamed.</param>
/// <param name="ScriptEntriesRenamed">Whether the script entries were renamed.</param>
/// <param name="ScriptProblem">Why the script entries were not renamed.</param>
/// <param name="Script">What the scripts hold about the level.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record LevelRenameAnswer(
	[property: Description("The level after the rename, as levels.list lists it.")] LevelInfo Level,
	[property: Description("The name of the level before the rename.")] string OldName,
	[property: Description("Whether the folder of the level was renamed.")] bool FolderRenamed,
	[property: Description("Whether the Scripting Studio renamed the script entry and the string of the level.")] bool ScriptEntriesRenamed,
	[property: Description("Why the script entries were not renamed when that was asked for, or nothing; the level keeps its new name.")] string? ScriptProblem,
	[property: Description("What the scripts hold about the level under its new name after the command.")] LevelScriptResult Script,
	[property: Description("The fingerprint of the project file after the change.")] string Fingerprint);

/// <summary>The answer of <c>levels.delete</c>.</summary>
/// <param name="Level">The name of the level.</param>
/// <param name="Folder">The folder of the level.</param>
/// <param name="FolderRecycled">Whether the folder went to the recycle bin.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record LevelDeleteResult(
	[property: Description("The name of the level that left the list.")] string Level,
	[property: Description("The full path of the folder of the level.")] string Folder,
	[property: Description("Whether the folder was moved into the recycle bin, from where the user can restore it; false for an external level or a missing folder, whose files are never touched.")] bool FolderRecycled,
	[property: Description("The fingerprint of the project file after the change.")] string Fingerprint);

/// <summary>The arguments of <c>levels.removeScript</c>.</summary>
/// <param name="Level">The name of the level.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record RemoveLevelScriptArguments(
	[property: Description("The name of the level as the scripts have it. A level that is no longer in the project is named the same way.")] string Level,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);
