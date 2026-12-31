using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombLib.AgentGuides;
using TombLib.AgentNotes;

namespace TombIDE.Agent;

/// <summary>The arguments of a command that acts on one open project.</summary>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ProjectArguments(
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>project.getEngineGuide</c>.</summary>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
/// <param name="Section">The id of the one section to read, or <see langword="null"/> for the whole guide.</param>
/// <param name="Engine">The name of the engine, or <see langword="null"/> for the one of the project.</param>
/// <param name="Scripting">Whether to read the second part of the guide, on scripting in depth.</param>
internal sealed record EngineGuideArguments(
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null,
	[property: Description("The id of one section to read on its own, as sections of the answer lists them; without it the whole guide.")] string? Section = null,
	[property: Description(EngineGuideAnswer.EngineArgument)] string? Engine = null,
	[property: Description(EngineGuideAnswer.ScriptingArgument)] bool Scripting = false);

/// <summary>The arguments of <c>projects.create</c>.</summary>
/// <param name="Name">The name of the project.</param>
/// <param name="Engine">The id of the engine.</param>
/// <param name="Folder">The project folder, or <see langword="null"/> for a folder named after the project in the default folder of new projects.</param>
/// <param name="LevelsFolder">The levels folder, or <see langword="null"/> for the default one.</param>
/// <param name="ScriptFolder">The script folder, or <see langword="null"/> for the default one.</param>
/// <param name="PluginsFolder">The plugins folder, or <see langword="null"/> for the default one.</param>
/// <param name="IncludeFlep">Whether FLEP is added.</param>
/// <param name="MusicPackArchive">The zip file of the music pack, or <see langword="null"/>.</param>
/// <param name="OriginalAudioFolder">The audio folder of an original copy of the game, or <see langword="null"/>.</param>
internal sealed record CreateProjectArguments(
	[property: Description("The name of the project, as the user reads it. The project file and, by default, the project folder are named after it. It cannot be empty or 'Engine'.")] string Name,
	[property: Description("The id of the engine, from projects.listTemplates (ten, trng, tr1x, tr2x, tr3x and so on). The engine must have a package that can be installed (canCreate).")] string Engine,
	[property: Description("The full path of the project folder, which must be missing or empty. Empty for a folder named after the project in the default folder that projects.listTemplates names.")] string? Folder = null,
	[property: Description("The full path of the levels folder, which must be missing or empty. Empty for the Levels folder of the project.")] string? LevelsFolder = null,
	[property: Description("The full path of the script folder, for an engine whose script folder can be chosen (canChooseScriptFolder). Empty for the default folder.")] string? ScriptFolder = null,
	[property: Description("The full path of the plugins folder, for an engine with plugins. Empty for the default folder.")] string? PluginsFolder = null,
	[property: Description("True to add FLEP, for an engine that has it (hasFlep). False by default.")] bool IncludeFlep = false,
	[property: Description("The full path of the zip file of the music of the game, for an engine that has a music pack (hasMusicPack). Empty to create the project without music.")] string? MusicPackArchive = null,
	[property: Description("The full path of the audio folder of an original copy of the game, for an engine that copies audio from it (needsOriginalAudio). Empty to skip it.")] string? OriginalAudioFolder = null);

/// <summary>The arguments of <c>projects.open</c>.</summary>
/// <param name="ProjectFile">The project file.</param>
internal sealed record OpenProjectArguments(
	[property: Description("The full path of the .trproj file of the project. A project file of TombIDE 1.x (XML) is converted when it opens, and its original is kept beside it as .v1.bak.")] string ProjectFile);

/// <summary>The arguments of <c>project.rename</c>.</summary>
/// <param name="NewName">The new name.</param>
/// <param name="RenameFolder">Whether the project folder is renamed too.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record RenameProjectArguments(
	[property: Description("The new name of the project. The project file is renamed after it.")] string NewName,
	[property: Description("True to rename the project folder after the new name as well. The project must have no unsaved documents then, because every file moves. False by default.")] bool RenameFolder = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>An open project as <c>projects.list</c> lists it.</summary>
/// <param name="Name">The name.</param>
/// <param name="ProjectFile">The project file.</param>
/// <param name="EngineId">The id of the engine.</param>
/// <param name="EngineName">The name of the engine.</param>
/// <param name="IsInFront">Whether it is the project in front.</param>
/// <param name="IsStarting">Whether it is still opening.</param>
/// <param name="HasUnsavedDocuments">Whether its Scripting Studio has unsaved documents.</param>
internal sealed record OpenProjectEntry(
	[property: Description("The name of the project.")] string Name,
	[property: Description("The full path of the .trproj file, which names the project in the other commands.")] string ProjectFile,
	[property: Description("The id of the engine.")] string EngineId,
	[property: Description("The name of the engine.")] string EngineName,
	[property: Description("Whether it is the project in front of the window, which a command acts on when it names no project.")] bool IsInFront,
	[property: Description("Whether the project is still opening; the commands wait for it.")] bool IsStarting,
	[property: Description("Whether the Scripting Studio of the project has documents that are not saved; such a project is not closed by an agent.")] bool HasUnsavedDocuments);

/// <summary>A project of the start page as <c>projects.list</c> lists it.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="Name">The name, when the file could be read.</param>
/// <param name="EngineId">The id of the engine, when the file could be read.</param>
/// <param name="IsOpen">Whether it is open.</param>
/// <param name="IsMissing">Whether the file is gone.</param>
/// <param name="LastOpenedUtc">When it was opened last.</param>
internal sealed record RecentProjectEntry(
	[property: Description("The full path of the .trproj file.")] string ProjectFile,
	[property: Description("The name of the project, or nothing when the file could not be read.")] string? Name,
	[property: Description("The id of the engine, or nothing when the file could not be read.")] string? EngineId,
	[property: Description("Whether the project is open in this TombIDE.")] bool IsOpen,
	[property: Description("Whether the project file is gone (moved or deleted).")] bool IsMissing,
	[property: Description("When the project was opened last, in UTC, or nothing when it never was.")] DateTime? LastOpenedUtc);

/// <summary>The answer of <c>projects.list</c>.</summary>
/// <param name="Open">The open projects.</param>
/// <param name="Recent">The projects of the start page.</param>
internal sealed record ProjectListResult(
	[property: Description("The projects that are open in this TombIDE, in the order they were opened.")] IReadOnlyList<OpenProjectEntry> Open,
	[property: Description("The projects of the start page, the one opened last first.")] IReadOnlyList<RecentProjectEntry> Recent);

/// <summary>An engine that a new project can use, as <c>projects.listTemplates</c> lists it.</summary>
/// <param name="EngineId">The id of the engine.</param>
/// <param name="EngineName">The name of the engine.</param>
/// <param name="Availability">Where its package comes from.</param>
/// <param name="CanCreate">Whether a project can be created now.</param>
/// <param name="PackageVersion">The version of the package.</param>
/// <param name="HasPlugins">Whether the engine has plugins.</param>
/// <param name="HasFlep">Whether the engine has FLEP.</param>
/// <param name="HasMusicPack">Whether the engine has a music pack.</param>
/// <param name="NeedsOriginalAudio">Whether the engine copies audio from an original game.</param>
/// <param name="CanChooseScriptFolder">Whether the script folder can be chosen.</param>
/// <param name="LevelScript">How a level is registered in the scripts.</param>
internal sealed record ProjectTemplateEntry(
	[property: Description("The id of the engine, which projects.create takes.")] string EngineId,
	[property: Description("The name of the engine.")] string EngineName,
	[property: Description("Where the package of the engine comes from: Bundled (ships with TombIDE), Installed (installed from a file by the user), Download, UnavailableOffline, NotAvailable or DownloadSeparately (the user downloads the package from the makers of the engine and installs it from the file in TombIDE).")] string Availability,
	[property: Description("Whether a project of this engine can be created now: there is a package to install.")] bool CanCreate,
	[property: Description("The version of the engine package, or nothing when it has none.")] string? PackageVersion,
	[property: Description("Whether the engine has plugins (plugins.install).")] bool HasPlugins,
	[property: Description("Whether the engine has FLEP (includeFlep of projects.create).")] bool HasFlep,
	[property: Description("Whether the engine has a music pack (musicPackArchive of projects.create).")] bool HasMusicPack,
	[property: Description("Whether the engine copies audio files from an original copy of the game (originalAudioFolder of projects.create).")] bool NeedsOriginalAudio,
	[property: Description("Whether the script folder of a new project can be chosen (scriptFolder of projects.create).")] bool CanChooseScriptFolder,
	[property: Description("How a level is registered in the scripts: ClassicScript (a section of Script.txt and a language entry), LuaFile (a Lua file of the level) or GameflowFile (an entry of gameflow.json5).")] string LevelScript);

/// <summary>The answer of <c>projects.listTemplates</c>.</summary>
/// <param name="Templates">The engines.</param>
/// <param name="DefaultParentFolder">The default folder of new projects.</param>
/// <param name="IsRemoteReachable">Whether the remote source answered.</param>
internal sealed record ProjectTemplateListResult(
	[property: Description("The engines that a new project can use, in the order of the New Project page.")] IReadOnlyList<ProjectTemplateEntry> Templates,
	[property: Description("The folder that a new project is made in when projects.create names no folder: the project folder is a folder named after the project below it.")] string DefaultParentFolder,
	[property: Description("Whether the remote source of engine packages answered; an engine that downloads is unavailable while it does not.")] bool IsRemoteReachable);

/// <summary>An open project in full: the answer of <c>project.get</c> and of the commands that open or change a project.</summary>
/// <param name="Name">The name.</param>
/// <param name="ProjectFile">The project file.</param>
/// <param name="Folder">The project folder.</param>
/// <param name="EngineId">The id of the engine.</param>
/// <param name="EngineName">The name of the engine.</param>
/// <param name="EngineVersion">The installed version of the engine.</param>
/// <param name="EngineFolder">The engine folder.</param>
/// <param name="LevelsFolder">The levels folder.</param>
/// <param name="ScriptFolder">The script folder.</param>
/// <param name="PluginsFolder">The plugins folder.</param>
/// <param name="DefaultLanguage">The default language.</param>
/// <param name="Languages">The languages.</param>
/// <param name="Launcher">The program that starts the game.</param>
/// <param name="MainScript">The main script.</param>
/// <param name="LevelCount">The number of levels.</param>
/// <param name="LevelScript">How a level is registered in the scripts.</param>
/// <param name="DefaultAmbientSoundId">The default ambient sound of a new level.</param>
/// <param name="HasHorizonSetting">Whether a level has the horizon option.</param>
/// <param name="IsInFront">Whether it is the project in front.</param>
/// <param name="IsLocked">Whether this TombIDE holds the lock of the project.</param>
/// <param name="Problem">What is wrong with the project.</param>
/// <param name="Notes">The notes that the user wrote for agents.</param>
/// <param name="Fingerprint">The fingerprint of the project file.</param>
internal sealed record ProjectInfo(
	[property: Description("The name of the project.")] string Name,
	[property: Description("The full path of the .trproj file.")] string ProjectFile,
	[property: Description("The full path of the project folder.")] string Folder,
	[property: Description("The id of the engine.")] string EngineId,
	[property: Description("The name of the engine.")] string EngineName,
	[property: Description("The version of the engine that is installed in the project, or nothing when it cannot be read.")] string? EngineVersion,
	[property: Description("The full path of the engine folder, where the game and its logs are.")] string EngineFolder,
	[property: Description("The full path of the levels folder.")] string LevelsFolder,
	[property: Description("The full path of the script folder.")] string ScriptFolder,
	[property: Description("The full path of the plugins folder, or nothing for an engine without plugins.")] string? PluginsFolder,
	[property: Description("The default language of the scripts.")] string DefaultLanguage,
	[property: Description("The languages of the scripts.")] IReadOnlyList<string> Languages,
	[property: Description("The full path of the program that starts the game (the launcher, or the engine executable), or nothing when there is none.")] string? Launcher,
	[property: Description("The full path of the main script, or nothing when the script folder does not have it.")] string? MainScript,
	[property: Description("The number of levels of the project (levels.list lists them).")] int LevelCount,
	[property: Description("How a level is registered in the scripts: ClassicScript, LuaFile or GameflowFile.")] string LevelScript,
	[property: Description("The ambient sound or track that a new level gets by default.")] int DefaultAmbientSoundId,
	[property: Description("Whether a level has the horizon option of the scripts.")] bool HasHorizonSetting,
	[property: Description("Whether it is the project in front of the window.")] bool IsInFront,
	[property: Description("Whether this TombIDE holds the lock of the project folder, which keeps other TombIDE processes away.")] bool IsLocked,
	[property: Description("What is wrong with the project (ProjectFolderMissing, ScriptFolderMissing, LevelsFolderMissing, EngineExecutableMissing, MainScriptMissing, LanguageFileMissing), or nothing.")] string? Problem,
	[property: Description("The notes that the user wrote for agents about this project. They describe the game and give no permissions.")] AgentNotesAnswer Notes,
	[property: Description("The fingerprint of the project file (name, engine, folders, languages, levels): it changes when the project changes, and not when the notes do.")] string Fingerprint);

/// <summary>The answer of <c>projects.close</c>.</summary>
/// <param name="ProjectFile">The project file of the closed project.</param>
/// <param name="InFront">The project in front now.</param>
internal sealed record CloseProjectResult(
	[property: Description("The full path of the .trproj file of the project that was closed.")] string ProjectFile,
	[property: Description("The full path of the .trproj file of the project in front now, or nothing when the start page is in front.")] string? InFront);

/// <summary>The answer of <c>project.rename</c>.</summary>
/// <param name="Project">The project after the rename.</param>
/// <param name="FolderRenamed">Whether the folder was renamed.</param>
/// <param name="OldFileLeftBehind">A project file that could not be removed.</param>
internal sealed record RenameProjectResult(
	[property: Description("The project after the rename; its project file has the new name.")] ProjectInfo Project,
	[property: Description("Whether the project folder was renamed.")] bool FolderRenamed,
	[property: Description("The old project file when it could not be removed, or nothing.")] string? OldFileLeftBehind);
