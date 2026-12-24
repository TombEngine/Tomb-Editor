using System.Collections.Generic;
using System.ComponentModel;
using TombIDE.Core.Projects;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>projects.getImportPlan</c>.</summary>
/// <param name="Path">The game folder or its program.</param>
internal sealed record ImportPlanArguments(
	[property: Description(ProjectSetupCommands.GameArgument)] string Path);

/// <summary>The arguments of <c>projects.import</c>.</summary>
/// <param name="Path">The game folder or its program.</param>
/// <param name="Name">The name of the project, or <see langword="null"/> for the suggested one.</param>
/// <param name="Engine">The id of the engine, or <see langword="null"/> for the detected one.</param>
/// <param name="LevelsFolder">The levels folder, or <see langword="null"/> for the found or suggested one.</param>
/// <param name="ScriptFolder">The script folder, or <see langword="null"/> for the found one.</param>
/// <param name="BackupLevels">Whether the level files are backed up first.</param>
internal sealed record ImportProjectArguments(
	[property: Description(ProjectSetupCommands.GameArgument)] string Path,
	[property: Description("The name of the project; the project file is named after it. Empty for the name of the folder.")] string? Name = null,
	[property: Description("The id of the engine, one of engines of projects.getImportPlan. Empty for the detected engine; it must be given when the files leave several.")] string? Engine = null,
	[property: Description("The full path of the levels folder; it is made when it does not exist. It must not hold the project folder. Empty for levelsFolder of projects.getImportPlan.")] string? LevelsFolder = null,
	[property: Description("The full path of the script folder, which must exist, for an engine whose script folder can be chosen (canChooseScriptFolder). Empty for the one that was found. Refused for an engine with a fixed script folder.")] string? ScriptFolder = null,
	[property: Description("True to copy the .prj2 files of the levels folder into a backup folder beside it before their game settings are changed. True by default, as on the Import Project page.")] bool BackupLevels = true);

/// <summary>The answer of <c>projects.getImportPlan</c>.</summary>
/// <param name="Folder">The project folder.</param>
/// <param name="ExistingProjectFile">The project file that the folder has already.</param>
/// <param name="CanImport">Whether the folder can be imported.</param>
/// <param name="SuggestedName">The suggested name.</param>
/// <param name="Engines">The engines that the files leave.</param>
/// <param name="LevelsFolder">The levels folder.</param>
/// <param name="CreatesLevelsFolder">Whether the levels folder is made.</param>
/// <param name="ScriptFolder">The script folder.</param>
/// <param name="CanChooseScriptFolder">Whether the script folder can be chosen.</param>
/// <param name="Prj2FileCount">The number of level files.</param>
/// <param name="BackupFolder">The folder of a backup.</param>
/// <param name="Issues">What the detection did not find.</param>
internal sealed record ImportPlanResult(
	[property: Description("The full path of the project folder: the folder of the launcher, or the one that holds the Engine folder.")] string Folder,
	[property: Description("The full path of the .trproj file that the folder has already, or nothing. Such a folder is a project: open it with projects.open instead of importing it.")] string? ExistingProjectFile,
	[property: Description("Whether projects.import can import the folder: it is no project yet and an engine was found in it.")] bool CanImport,
	[property: Description("The name that the project gets when projects.import names none.")] string SuggestedName,
	[property: Description("The ids of the engines that the files of the folder leave: one when the engine was detected, several when projects.import must name it, none when no engine was found.")] IReadOnlyList<string> Engines,
	[property: Description("The full path of the levels folder that is used when projects.import names none.")] string LevelsFolder,
	[property: Description("Whether that folder does not exist yet and is made.")] bool CreatesLevelsFolder,
	[property: Description("The full path of the script folder that was found, or nothing; projects.import then needs one when it can be chosen.")] string? ScriptFolder,
	[property: Description("Whether the script folder can be chosen for this engine.")] bool CanChooseScriptFolder,
	[property: Description("The number of .prj2 files below the levels folder, backups left out. An import changes the game settings of each to those of the project.")] int Prj2FileCount,
	[property: Description("The full path of the folder that a backup of the .prj2 files is made in, or nothing when there is none to back up.")] string? BackupFolder,
	[property: Description("What was not found or could not be read in the folder (such as EngineNotFound, EngineAmbiguous or LevelsFolderNotFound).")] IReadOnlyList<string> Issues);

/// <summary>The answer of <c>projects.import</c>.</summary>
/// <param name="Project">The project.</param>
/// <param name="BackupFolder">The folder of the backup.</param>
/// <param name="Prj2FilesUpdated">How many level files were changed.</param>
/// <param name="Failures">The level files that were not changed.</param>
/// <param name="Repairs">The level files whose level was repaired.</param>
internal sealed record ImportProjectAnswer(
	[property: Description("The imported project, open and in front, as project.get reads it.")] ProjectInfo Project,
	[property: Description("The full path of the folder with the backup of the .prj2 files, or nothing when none was made.")] string? BackupFolder,
	[property: Description("The number of .prj2 files whose game settings were changed.")] int Prj2FilesUpdated,
	[property: Description("The .prj2 files that could not be changed, each with the reason; the import went on without them.")] IReadOnlyList<string> Failures,
	[property: Description("The .prj2 files of an older Tomb Editor whose level was changed when it was read, each with what was changed and where. Tell the user: the files are written, so Tomb Editor does not say it again.")] IReadOnlyList<string> Repairs);

/// <summary>The arguments of <c>project.setFolder</c>.</summary>
/// <param name="Kind">Which folder.</param>
/// <param name="Folder">The new folder.</param>
/// <param name="AllowLevelsToLeave">Whether levels may leave the list.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record SetProjectFolderArguments(
	[property: Description("Which folder changes: Script (only for an engine whose script folder can be chosen), Levels or Plugins (only for an engine with plugins).")] ProjectFolderKind Kind,
	[property: Description("The full path of the new folder, which must exist. A script folder must have the main script of the engine and the file of the default language; a levels folder must not hold the project folder.")] string Folder,
	[property: Description("For Levels: true to let the levels inside the old levels folder leave the list of the project; their files stay. False by default: a change that would drop levels is refused and names them.")] bool AllowLevelsToLeave = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>project.setFolder</c>.</summary>
/// <param name="Project">The project after the change.</param>
/// <param name="OldFolder">The folder before.</param>
/// <param name="LevelsThatLeft">The levels that left the list.</param>
internal sealed record SetProjectFolderResult(
	[property: Description("The project after the change, as project.get reads it.")] ProjectInfo Project,
	[property: Description("The full path of the folder that the project had before; nothing in it was moved or changed.")] string OldFolder,
	[property: Description("The names of the levels that left the list of the project; levels.import lists one again with the mode KeepInPlace.")] IReadOnlyList<string> LevelsThatLeft);
