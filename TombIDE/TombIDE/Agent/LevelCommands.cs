using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the levels of a project: list them, create a level from the template of the engine, import a level from a <c>.prj2</c> file, rename, move and delete a level,
/// choose the <c>.prj2</c> file that a level opens, and read, add and remove the script entry of a level.
/// </summary>
/// <remarks>
/// They do what the New Level and Import Level pages and the Level Manager do, through the same services, and refuse what the Level Manager refuses (a change while the levels are built). A
/// changed level is in the list of the Level Manager before the command answers, as after the pages. The level files and the project file are written at once and have no undo step; the script entry is one change of
/// the Scripting Studio, which the studio can undo in an open document.
/// </remarks>
internal sealed class LevelCommands(ShellViewModel shell, ILevelCreator creator, ILevelImporter importer, ILevelList levels, ILevelRenamer renamer, Localizer text) : ICommandContributor
{
	/// <summary>The description of the argument that names a level, the same for every command.</summary>
	public const string LevelArgument = "The level: its name as levels.list lists it (the case does not count), or the full path of its folder.";

	private const string Category = "Levels";

	private readonly LevelSteps _steps = new(creator, importer, levels, renamer);

	/// <inheritdoc/>
	public string Contributor => "agent.levels";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectArguments, LevelListResult>(AgentCommandIds.ListLevels, CommandKind.Query, ListAsync)
			.WithTitle("List Levels")
			.WithCategory(Category)
			.WithDescription("Lists the levels of a project in the order of its list: the name, the folder, the .prj2 file that the level opens and builds, the .prj2 files of the folder, and whether the level can be used. A new folder with a .prj2 file in the levels folder joins the list when the Level Manager reads the levels folder: when the project opens and when the list is refreshed.");

		yield return CommandDescriptor
			.Create<CreateLevelArguments, LevelChangeResult>(AgentCommandIds.CreateLevel, CommandKind.Action, CreateAsync)
			.WithTitle("Create Level")
			.WithCategory(Category)
			.WithDescription("Creates a level as the New Level page does: a folder of the levels folder named after the level, a .prj2 file from the template of the engine (with the game settings of the project), and the entry of the project file; with addToScript, the script entry and the string of the level are added too. A failed creation removes what it made.");

		yield return CommandDescriptor
			.Create<ImportLevelArguments, LevelChangeResult>(AgentCommandIds.ImportLevel, CommandKind.Action, ImportAsync)
			.WithTitle("Import Level")
			.WithCategory(Category)
			.WithDescription("Imports a level from a .prj2 file as the Import Level page does: copied into a new folder of the levels folder, or listed where it is (mode). The game settings of the copied files are set to those of the project. With addToScript, the script entry and the string of the level are added too.");

		yield return CommandDescriptor
			.Create<RenameLevelArguments, LevelRenameAnswer>(AgentCommandIds.RenameLevel, CommandKind.Action, RenameAsync)
			.WithTitle("Rename Level")
			.WithCategory(Category)
			.WithDescription("Renames a level as the Rename Level dialog does: its name in the project, its folder when asked (only inside the levels folder), and its script entry and string through the Scripting Studio when asked and the scripts have them. The .prj2 files and the compiled level keep their names. Without the two options, what the dialog switches on is done.");

		yield return CommandDescriptor
			.Create<MoveLevelArguments, LevelListResult>(AgentCommandIds.MoveLevel, CommandKind.Action, MoveAsync)
			.WithTitle("Move Level")
			.WithCategory(Category)
			.WithDescription("Moves a level to another position of the list of the project, as a drag in the Level Manager does, and writes the project file. Answers the list in its new order.");

		yield return CommandDescriptor
			.Create<SetLevelStartupFileArguments, LevelStartupFileResult>(AgentCommandIds.SetLevelStartupFile, CommandKind.Action, SetStartupFileAsync)
			.WithTitle("Set Level Startup File")
			.WithCategory(Category)
			.WithDescription("Chooses the .prj2 file that a level opens and builds, as the file choice of the level details of the Level Manager does: a .prj2 file of the folder of the level, or none, and the level then opens the one written last. levels.list reads the choice (startupFile and mainFile) and levels.build builds that file. The choice is written to the project file at once.");

		yield return CommandDescriptor
			.Create<LevelArguments, LevelDeleteResult>(AgentCommandIds.DeleteLevel, CommandKind.Action, DeleteAsync)
			.WithTitle("Delete Level")
			.WithCategory(Category)
			.WithDescription("Deletes a level as Delete Level of the Level Manager does: it leaves the list of the project, and the folder of a level inside the levels folder goes to the recycle bin, where the user can restore it. The files of an external level are never touched, and nor are those of a level whose folder is a link, is in one, or has another level of the list in it: such a level only leaves the list. If its folder is in the levels folder, it comes back when the user refreshes the list or opens the project again. The script entries stay: remove them with levels.removeScript, before or after.");

		yield return CommandDescriptor
			.Create<LevelArguments, LevelScriptResult>(AgentCommandIds.GetLevelScript, CommandKind.Query, GetScriptAsync)
			.WithTitle("Get Level Script")
			.WithCategory(Category)
			.WithDescription("Tells whether the scripts of a project have the entry of a level and its string (the name in the language file), as the Scripting Studio reads them, open documents included. The engine decides what the entry is: a section of Script.txt, a Lua file of the level, or an entry of gameflow.json5.");

		yield return CommandDescriptor
			.Create<AddLevelScriptArguments, LevelScriptResult>(AgentCommandIds.AddLevelScript, CommandKind.Action, AddScriptAsync)
			.WithTitle("Add Level Script")
			.WithCategory(Category)
			.WithDescription("Adds the script entry and the string of a level of the project, as Generate script of the New Level page does, for a level that has neither (levels.getScript tells). The Scripting Studio writes them as one change; an open document shows it unsaved, a closed file is written. A level that has either already is refused: change its entry in the script instead.");

		yield return CommandDescriptor
			.Create<RemoveLevelScriptArguments, LevelScriptResult>(AgentCommandIds.RemoveLevelScript, CommandKind.Action, RemoveScriptAsync)
			.WithTitle("Remove Level Script")
			.WithCategory(Category)
			.WithDescription("Removes the script entry and the string of a level, the reverse of levels.addScript, for a level of the project or for one that levels.delete removed already. The Scripting Studio changes the scripts as one change; an open document shows it unsaved, a closed file is written. Only what surely belongs to the level is removed: when other code of the script uses the level, or several levels have the name, it stays and the answer or the refusal says so. A string without a script entry stays too, because it can be a text of the engine (an item called like the level). The Lua file of a Tomb Engine level (Levels folder of the scripts) stays; files.delete of the scripting bridge deletes it. The engines number the levels by their order in the script, so check what names a later level by its number (a finish trigger, a level jump).");
	}

	/// <summary>
	/// Finds a level of a project by its name or its folder.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The name of the level or the full path of its folder.</param>
	/// <returns>The level.</returns>
	/// <exception cref="CommandInvalidArgumentsException">No level of the project has that name or folder.</exception>
	public static ProjectLevel FindLevel(Project project, string? level)
	{
		if (string.IsNullOrWhiteSpace(level))
			throw new CommandInvalidArgumentsException("The argument level is empty.");

		string wanted = level.Trim();
		IReadOnlyList<ProjectLevel> levels = project.ListLevels();

		return levels.FirstOrDefault(candidate => string.Equals(candidate.Name, wanted, StringComparison.OrdinalIgnoreCase))
			?? levels.FirstOrDefault(candidate => Path.IsPathFullyQualified(wanted) && FolderPaths.IsSame(candidate.Directory, wanted))
			?? throw new CommandInvalidArgumentsException($"The project '{project.Name}' has no level '{wanted}'. levels.list lists its levels.");
	}

	/// <summary>
	/// Describes a level.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="index">Its position in the list.</param>
	/// <returns>The description.</returns>
	public static LevelInfo Describe(ProjectLevel level, int index)
	{
		string? main = LevelFiles.ResolveMain(level);

		return new LevelInfo(
			index,
			level.Name,
			level.Directory,
			main,
			level.StartupFile,
			Directory.Exists(level.Directory) ? LevelFiles.List(level) : [],
			LevelChecks.Check(level).ToString(),
			level.IsExternal,
			main is null ? null : File.GetLastWriteTimeUtc(main));
	}

	private static LevelInfo DescribeIn(Project project, ProjectLevel level)
	{
		IReadOnlyList<ProjectLevel> levels = project.ListLevels();
		int index = project.IndexOf(level);

		return Describe(index >= 0 ? levels[index] : level, index);
	}

	private async Task<LevelListResult> ListAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = AgentProjects.Find(shell, arguments.Project);
		Project project = session.Session.Project;

		// The list reads every level folder.
		LevelInfo[] levels = await Task.Run(() => project.ListLevels().Select(Describe).ToArray(), cancellationToken).ConfigureAwait(true);

		return new LevelListResult(project.FilePath, project.LevelsDirectory, AgentProjects.Fingerprint(project), levels);
	}

	private async Task<LevelChangeResult> CreateAsync(CreateLevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		// Until the answer the project is busy, as on the page: it is not closed, renamed or built, and no other command changes it.
		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.LevelManager.New.Title"]);

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		var request = new NewLevelRequest
		{
			Name = arguments.Name ?? string.Empty,
			DataFileName = DataFileNameOf(arguments.DataFileName, arguments.Name),
			GenerateScript = arguments.AddToScript,
			AmbientSoundId = AmbientSoundOf(arguments.AmbientSoundId, section),
			EnableHorizon = arguments.Horizon
		};

		LevelCreationResult result;
		ScriptStepResult scripts;

		try
		{
			(result, scripts) = await _steps.CreateAsync(session, request, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not created", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not created: {exception.Message}", exception);
		}

		return await AnswerAsync(session, result.Project, result.Level, scripts, [], []).ConfigureAwait(true);
	}

	private async Task<LevelChangeResult> ImportAsync(ImportLevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.LevelManager.Import.Title"]);

		string source = AgentProjects.RequireFullPath(arguments.Prj2File, "prj2File");
		string name = string.IsNullOrWhiteSpace(arguments.Name) ? Path.GetFileNameWithoutExtension(source) : arguments.Name;
		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		var request = new ImportLevelRequest
		{
			Name = name,
			DataFileName = DataFileNameOf(arguments.DataFileName, name),
			SourcePrj2File = source,
			Mode = arguments.Mode,
			SelectedFiles = [.. (arguments.SelectedFiles ?? []).Select(file => Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, Path.GetFileName(file)))],
			UpdateGameSettings = arguments.UpdateGameSettings,
			GenerateScript = arguments.AddToScript,
			AmbientSoundId = AmbientSoundOf(arguments.AmbientSoundId, section),
			EnableHorizon = arguments.Horizon
		};

		var progress = new Progress<LevelImportProgress>(step => context.Report(step.Total == 0 ? null : (double)step.Processed / step.Total, step.CurrentFile is null ? null : Path.GetFileName(step.CurrentFile)));
		var written = new WrittenFiles(progress);
		LevelImportResult result;
		ScriptStepResult scripts;

		try
		{
			(result, scripts) = await _steps.ImportAsync(session, request, written, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			CommandUnavailableException refused = Refuse("The level was not imported", exception);

			throw written.Describe(request.Mode, text) is { } changed ? new CommandUnavailableException(refused.Message + " " + changed, exception) : refused;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			string changed = written.Describe(request.Mode, text) is { } files ? " " + files : string.Empty;

			throw new CommandUnavailableException($"The level was not imported: {exception.Message}{changed}", exception);
		}
		catch (OperationCanceledException exception) when (written.Describe(request.Mode, text) is not null)
		{
			throw new CommandUnavailableException("The level was not imported: the import was canceled. " + written.Describe(request.Mode, text), exception);
		}

		string[] failures = [.. result.Failures.Select(static failure => Path.GetFileName(failure.FilePath) + ": " + failure.Message)];
		string[] repairs = [.. result.Repairs.Select(static repair => Path.GetFileName(repair.FilePath) + ": " + repair.Message)];

		return await AnswerAsync(session, result.Project, result.Level, scripts, failures, repairs).ConfigureAwait(true);
	}

	// The level is there whatever the scripts do: a studio that cannot register it is said in the answer, as the page tells the user and keeps the level.
	private static async Task<LevelChangeResult> AnswerAsync(ProjectSessionViewModel session, Project project, ProjectLevel level, ScriptStepResult scripts, IReadOnlyList<string> failures, IReadOnlyList<string> repairs)
	{
		string? problem = scripts.Kind switch
		{
			ScriptStepKind.NoStudio => "The project has no Scripting Studio, so the scripts were not changed.",
			ScriptStepKind.Failed => "The scripts were not changed: " + scripts.Failure?.Message,
			_ => null
		};

		LevelScriptResult script = await ReadScriptOrNothingAsync(session, level.Name, CancellationToken.None).ConfigureAwait(true);

		return new LevelChangeResult(DescribeIn(project, level), script, problem, failures, repairs, AgentProjects.Fingerprint(project));
	}

	private async Task<LevelRenameAnswer> RenameAsync(RenameLevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Rename.Level.Title"]);

		Project project = session.Session.Project;
		ProjectLevel level = FindLevel(project, arguments.Level);

		if (LevelNames.ValidateName(arguments.NewName) is null)
			throw new CommandInvalidArgumentsException($"Nothing is left of the name '{arguments.NewName}' once the characters that a path or a script cannot have are removed.");

		// The options of the Rename Level dialog for the name: what it offers is what can be asked for, and what it switches on is what happens by default. A studio that cannot say
		// what the scripts hold leaves the level to be renamed without its entries, as the dialog does.
		(LevelRenameChoices choices, LevelScriptStatus before) = await LevelSteps.ReadRenameChoicesAsync(session, level, arguments.NewName, cancellationToken).ConfigureAwait(true);

		if (arguments.RenameFolder is true && level.IsExternal)
			throw new CommandInvalidArgumentsException($"The folder of the external level '{level.Name}' cannot be renamed. Run the command again with renameFolder false.");

		if (arguments.RenameScriptEntries is true && !choices.CanRenameScript && (choices.ShowScriptError || choices.ShowLanguageError))
			throw new CommandInvalidArgumentsException($"The scripts lack an entry of '{level.Name}' that the engine keeps for a level (entry: {before.ScriptEntryDefined}, string: {before.StringDefined}), so they cannot be renamed with it. Run the command again with renameScriptEntries false.");

		bool renameFolder = (arguments.RenameFolder ?? choices.ShouldRenameFolder) && choices.CanRenameFolder;
		bool renameScript = (arguments.RenameScriptEntries ?? choices.ShouldRenameScript) && choices.CanRenameScript;
		LevelRenameResult result;
		ScriptStepResult scripts;

		try
		{
			(result, scripts) = await _steps.RenameAsync(session, level, new LevelRenameRequest(arguments.NewName, renameFolder, renameScript), cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not renamed", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not renamed: {exception.Message}", exception);
		}

		// The level keeps its new name when the studio fails, as after the dialog; the answer says so instead of a message box.
		string? problem = scripts.Failure is { } failure ? "The script entries were not renamed: " + failure.Message : null;

		LevelScriptResult script = await ReadScriptOrNothingAsync(session, result.Level.Name, CancellationToken.None).ConfigureAwait(true);
		bool folderRenamed = !FolderPaths.IsSame(level.Directory, result.Level.Directory);

		return new LevelRenameAnswer(DescribeIn(result.Project, result.Level), result.OldName, folderRenamed, result.ScriptRenameNeeded && problem is null, problem, script, AgentProjects.Fingerprint(result.Project));
	}

	private async Task<LevelListResult> MoveAsync(MoveLevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Levels.Title"]);

		Project project = session.Session.Project;
		ProjectLevel level = FindLevel(project, arguments.Level);
		int count = project.ListLevels().Count;

		// The list clamps a position outside of it; an agent that names one has counted wrong, so it is told.
		if (arguments.Index < 0 || arguments.Index >= count)
			throw new CommandInvalidArgumentsException($"The index is from 0 to {count - 1}, not {arguments.Index}: the project has {count} levels.");

		Project moved;

		try
		{
			moved = await _steps.MoveAsync(session, level, arguments.Index, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not moved", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not moved: {exception.Message}", exception);
		}

		LevelInfo[] list = await Task.Run(() => moved.ListLevels().Select(Describe).ToArray(), CancellationToken.None).ConfigureAwait(true);

		return new LevelListResult(moved.FilePath, moved.LevelsDirectory, AgentProjects.Fingerprint(moved), list);
	}

	private async Task<LevelStartupFileResult> SetStartupFileAsync(SetLevelStartupFileArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Levels.Title"]);

		Project project = session.Session.Project;
		ProjectLevel level = FindLevel(project, arguments.Level);
		string? fileName = null;

		if (!string.IsNullOrWhiteSpace(arguments.File))
		{
			fileName = LevelFiles.Find(level, arguments.File)
				?? throw new CommandInvalidArgumentsException($"The folder of the level '{level.Name}' has no .prj2 file '{arguments.File.Trim()}'. levels.list lists its files.");
		}

		if (string.Equals(level.StartupFile, fileName, StringComparison.Ordinal))
			return new LevelStartupFileResult(DescribeIn(project, level), level.StartupFile, Changed: false, AgentProjects.Fingerprint(project));

		LevelFileChange change;

		try
		{
			change = await _steps.SetMainFileAsync(session, level, fileName, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The file of the level was not chosen", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The file of the level was not chosen: {exception.Message}", exception);
		}

		return new LevelStartupFileResult(DescribeIn(change.Project, change.Level), level.StartupFile, Changed: true, AgentProjects.Fingerprint(change.Project));
	}

	private async Task<LevelDeleteResult> DeleteAsync(LevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.LevelManager.Delete.Title"]);

		ProjectLevel level = FindLevel(session.Session.Project, arguments.Level);

		// As Delete Level of the Level Manager: only the folder of an internal level that is there, and that is no link and of no other level too, goes to the recycle bin.
		bool recycle = LevelRemovalPlan.For(session.Session.Project, level).RecyclesFolder;
		LevelRemovalResult removed;

		try
		{
			removed = await _steps.RemoveAsync(session, level, recycle, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not deleted", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not deleted: {exception.Message}", exception);
		}

		return new LevelDeleteResult(level.Name, level.Directory, removed.FolderRecycled, AgentProjects.Fingerprint(removed.Project));
	}

	private async Task<LevelScriptResult> GetScriptAsync(LevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		ProjectLevel level = FindLevel(session.Session.Project, arguments.Level);

		return await ReadScriptAsync(session, level.Name, cancellationToken).ConfigureAwait(true);
	}

	private async Task<LevelScriptResult> AddScriptAsync(AddLevelScriptArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session, allowWhileBuilding: true);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Extensions.Levels.ScriptEntry"]);

		ProjectLevel level = FindLevel(session.Session.Project, arguments.Level);

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		ScriptRegistration registration = section.Register(level.Name, DataFileNameOf(arguments.DataFileName, level.Name), AmbientSoundOf(arguments.AmbientSoundId, section), arguments.Horizon);
		LevelScriptChange added = await LevelScriptSteps.AddAsync(session, registration, cancellationToken).ConfigureAwait(true);

		if (added.Kind == LevelScriptChangeKind.NoStudio)
			throw new CommandUnavailableException("The project has no Scripting Studio, which writes the scripts.");

		// What is there is changed in the script itself.
		if (added.Kind == LevelScriptChangeKind.AlreadyThere)
			throw new CommandUnavailableException($"The scripts have the entry or the string of '{level.Name}' already (entry: {added.Before.ScriptEntryDefined}, string: {added.Before.StringDefined}). Change them in the script instead.");

		return await ReadScriptOrNothingAsync(session, level.Name, cancellationToken).ConfigureAwait(true);
	}

	private async Task<LevelScriptResult> RemoveScriptAsync(RemoveLevelScriptArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session, allowWhileBuilding: true);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Extensions.Levels.ScriptEntry"]);

		if (string.IsNullOrWhiteSpace(arguments.Level))
			throw new CommandInvalidArgumentsException("The argument level is empty.");

		// The scripts keep the exact name of the level, which the argument may write in another case; a level that left the project is known by its name alone.
		string wanted = arguments.Level.Trim();
		string name = session.Session.Project.ListLevels().FirstOrDefault(level => string.Equals(level.Name, wanted, StringComparison.OrdinalIgnoreCase))?.Name ?? wanted;

		switch ((await LevelScriptSteps.RemoveAsync(session, name, cancellationToken).ConfigureAwait(true)).Kind)
		{
			case LevelScriptChangeKind.NoStudio:
				throw new CommandUnavailableException("The project has no Scripting Studio, which writes the scripts.");

			case LevelScriptChangeKind.NothingThere:
				throw new CommandUnavailableException($"The scripts have neither an entry nor a string of '{name}'.");

			case LevelScriptChangeKind.NotRemovable:
				throw new CommandUnavailableException($"Nothing was removed: the entry of '{name}' cannot be told apart from the rest of the scripts, because it has only a string, other code uses it, or several levels have the name. Edit the scripts with the scripting bridge of the project.");
		}

		// The scripts are changed: a cancellation that comes now does not hide the answer.
		return await ReadScriptAsync(session, name, CancellationToken.None).ConfigureAwait(true);
	}

	private static Task<LevelScriptResult> ReadScriptAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
		=> ReadScriptAsync(session, levelName, (name, token) => LevelScriptSteps.ReadAsync(session, name, token), cancellationToken);

	// After a change that is made whatever the scripts say, and before a rename, as the dialog reads them: a studio that fails reads as scripts that hold nothing about the level, so a
	// change that was made is never answered as a failure.
	private static Task<LevelScriptResult> ReadScriptOrNothingAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
		=> ReadScriptAsync(session, levelName, (name, token) => LevelScriptStatusReader.ReadOrNothingAsync(session.ScriptRequests, name, token), cancellationToken);

	private static async Task<LevelScriptResult> ReadScriptAsync(ProjectSessionViewModel session, string levelName, Func<string, CancellationToken, Task<LevelScriptStatus>> read, CancellationToken cancellationToken)
	{
		string target = session.Session.Project.Engine.Levels.ScriptTarget.ToString();

		if (session.Studio is null)
			return new LevelScriptResult(levelName, target, ScriptEntryDefined: false, StringDefined: false, CanChangeScripts: false);

		LevelScriptStatus status = await read(levelName, cancellationToken).ConfigureAwait(true);

		return new LevelScriptResult(levelName, target, status.ScriptEntryDefined, status.StringDefined, CanChangeScripts: true);
	}

	// The same name as the pages give: the derived one follows the level name, a given one is cleaned to a variable-style name, and either must be plain text.
	// Without a level name there is nothing to derive from; the creator then refuses the empty name itself.
	private static string DataFileNameOf(string? dataFileName, string? levelName)
	{
		DataFileNameChoice choice = LevelNames.ChooseDataFileName(dataFileName, levelName);

		return choice.Problem switch
		{
			LevelProblem.InvalidDataFileName => throw new CommandInvalidArgumentsException($"The data file name '{choice.Name}' has nothing left once the characters that a script cannot hold are removed."),
			LevelProblem.DataFileNameNotPlainText => throw new CommandInvalidArgumentsException($"The data file name '{choice.Name}' has characters that are not plain English text."),
			_ => choice.Name
		};
	}

	// The page takes only a whole number from 0.
	private static int AmbientSoundOf(int? ambientSoundId, LevelScriptSection section)
	{
		if (ambientSoundId is < 0)
			throw new CommandInvalidArgumentsException($"The argument ambientSoundId is {ambientSoundId}; it must be 0 or more.");

		return ambientSoundId ?? section.DefaultAmbientSoundId;
	}

	private static CommandUnavailableException Refuse(string what, LevelOperationException exception)
		=> new($"{what} ({exception.Problem}{(exception.Detail is { } detail ? ": " + detail : string.Empty)}): {exception.Message}", exception);
}
