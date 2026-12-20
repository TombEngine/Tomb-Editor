using Nickelony.Toolkit.Commands;
using NLog;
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
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the levels of a project: list them, create a level from the template of the engine, import a level from a <c>.prj2</c> file, and read and add the script entry of a
/// level.
/// </summary>
/// <remarks>
/// They do what the New Level and Import Level pages do, through the same services, and refuse what the Level Manager refuses (a change while the levels are built). A new level is in the
/// list of the Level Manager before the command answers, as after the pages. The level files and the project file are written at once and have no undo step; the script entry is one change of
/// the Scripting Studio, which the studio can undo in an open document.
/// </remarks>
internal sealed class LevelCommands(ShellViewModel shell, ILevelCreator creator, ILevelImporter importer) : ICommandContributor
{
	/// <summary>The description of the argument that names a level, the same for every command.</summary>
	public const string LevelArgument = "The level: its name as levels.list lists it (the case does not count), or the full path of its folder.";

	private const string Category = "Levels";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.levels";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectArguments, LevelListResult>(AgentCommandIds.ListLevels, CommandKind.Query, ListAsync)
			.WithTitle("List Levels")
			.WithCategory(Category)
			.WithDescription("Lists the levels of a project in the order of its list: the name, the folder, the .prj2 file that the level opens and builds, the .prj2 files of the folder, and whether the level can be used. A level folder of the levels folder with a .trlvl file joins the list.");

		yield return CommandDescriptor
			.Create<CreateLevelArguments, LevelChangeResult>(AgentCommandIds.CreateLevel, CommandKind.Action, CreateAsync)
			.WithTitle("Create Level")
			.WithCategory(Category)
			.WithDescription("Creates a level as the New Level page does: a folder of the levels folder named after the level, a .prj2 file from the template of the engine (with the game settings of the project), and the entry of the project file; with addToScript, the script entry and the string of the level are added too. A failed creation removes what it made. Open the .prj2 file in Tomb Editor to build the rooms.");

		yield return CommandDescriptor
			.Create<ImportLevelArguments, LevelChangeResult>(AgentCommandIds.ImportLevel, CommandKind.Action, ImportAsync)
			.WithTitle("Import Level")
			.WithCategory(Category)
			.WithDescription("Imports a level from a .prj2 file as the Import Level page does: copied into a new folder of the levels folder, or listed where it is (mode). The game settings of the copied files are set to those of the project. With addToScript, the script entry and the string of the level are added too.");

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
			level.IsListed,
			level.IsExternal,
			main is null ? null : File.GetLastWriteTimeUtc(main));
	}

	private static LevelInfo DescribeIn(Project project, ProjectLevel level)
	{
		IReadOnlyList<ProjectLevel> levels = project.ListLevels();
		int index = levels.ToList().FindIndex(candidate => FolderPaths.IsSame(candidate.Directory, level.Directory));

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

		try
		{
			result = await creator.CreateAsync(() => session.Session.Project, request, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not created", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not created: {exception.Message}", exception);
		}

		s_logger.Info("An agent created the level {0} in {1}.", result.Level.Name, session.Name);

		return await FinishAsync(session, result.Project, result.Level, result.Registration, [], cancellationToken).ConfigureAwait(true);
	}

	private async Task<LevelChangeResult> ImportAsync(ImportLevelArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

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

		LevelImportResult result;

		try
		{
			var progress = new Progress<LevelImportProgress>(step => context.Report(step.Total == 0 ? null : (double)step.Processed / step.Total, step.CurrentFile is null ? null : Path.GetFileName(step.CurrentFile)));

			result = await importer.ImportAsync(() => session.Session.Project, request, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (LevelOperationException exception)
		{
			throw Refuse("The level was not imported", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			throw new CommandUnavailableException($"The level was not imported: {exception.Message}", exception);
		}

		s_logger.Info("An agent imported the level {0} into {1}.", result.Level.Name, session.Name);

		string[] failures = [.. result.Failures.Select(static failure => Path.GetFileName(failure.FilePath) + ": " + failure.Message)];

		return await FinishAsync(session, result.Project, result.Level, result.Registration, failures, cancellationToken).ConfigureAwait(true);
	}

	// The level is there whatever the scripts do: a studio that cannot register it is said in the answer, as the page tells the user and keeps the level.
	// The Level Manager lists it before the answer, as after the pages, so that a command that follows (levels.build) finds its row.
	private static async Task<LevelChangeResult> FinishAsync(ProjectSessionViewModel session, Project project, ProjectLevel level, ScriptRegistration? registration, IReadOnlyList<string> failures, CancellationToken cancellationToken)
	{
		if (session.GetPage(ShellPageIds.Levels) is LevelManagerPageViewModel page)
			await page.List.ReloadFromAsync(project, level.Directory).ConfigureAwait(true);

		string? problem = null;

		if (registration is not null)
		{
			if (session.Studio is null)
			{
				problem = "The project has no Scripting Studio, so the scripts were not changed.";
			}
			else
			{
				try
				{
					await session.ScriptRequests.RegisterLevelAsync(registration, cancellationToken).ConfigureAwait(true);
				}
				catch (Exception exception) when (exception is not OperationCanceledException)
				{
					s_logger.Warn(exception, "The scripts of {0} did not take the level {1} of an agent.", session.Name, level.Name);

					problem = "The scripts were not changed: " + exception.Message;
				}
			}
		}

		LevelScriptResult script = await ReadScriptAsync(session, level.Name, cancellationToken).ConfigureAwait(true);

		return new LevelChangeResult(DescribeIn(project, level), script, problem, failures, AgentProjects.Fingerprint(project));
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

		ProjectLevel level = FindLevel(session.Session.Project, arguments.Level);

		if (session.Studio is null)
			throw new CommandUnavailableException("The project has no Scripting Studio, which writes the scripts.");

		LevelScriptResult before = await ReadScriptAsync(session, level.Name, cancellationToken).ConfigureAwait(true);

		// A second entry would be a duplicate that the engine reads twice; what is there is changed in the script itself.
		if (before.ScriptEntryDefined || before.StringDefined)
			throw new CommandUnavailableException($"The scripts have the entry or the string of '{level.Name}' already (entry: {before.ScriptEntryDefined}, string: {before.StringDefined}). Change them in the script instead.");

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		ScriptRegistration registration = section.Register(level.Name, DataFileNameOf(arguments.DataFileName, level.Name), AmbientSoundOf(arguments.AmbientSoundId, section), arguments.Horizon);

		await session.ScriptRequests.RegisterLevelAsync(registration, cancellationToken).ConfigureAwait(true);

		s_logger.Info("An agent added the script entry of the level {0} of {1}.", level.Name, session.Name);

		return await ReadScriptAsync(session, level.Name, cancellationToken).ConfigureAwait(true);
	}

	private static async Task<LevelScriptResult> ReadScriptAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
	{
		string target = session.Session.Project.Engine.Levels.ScriptTarget.ToString();

		if (session.Studio is null)
			return new LevelScriptResult(levelName, target, ScriptEntryDefined: false, StringDefined: false, CanChangeScripts: false);

		LevelScriptStatus status = await session.ScriptRequests.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);

		return new LevelScriptResult(levelName, target, status.ScriptEntryDefined, status.StringDefined, CanChangeScripts: true);
	}

	// The same name as the pages give: the derived one follows the level name, a given one is cleaned to a variable-style name, and either must be plain text.
	// Without a level name there is nothing to derive from; the creator then refuses the empty name itself.
	private static string DataFileNameOf(string? dataFileName, string? levelName)
	{
		string wanted = string.IsNullOrWhiteSpace(dataFileName) ? LevelNames.SuggestDataFileName(LevelNames.ValidateName(levelName) ?? string.Empty) : dataFileName;

		if (wanted.Length == 0)
			return string.Empty;

		string cleaned = LevelNames.ValidateDataFileName(wanted)
			?? throw new CommandInvalidArgumentsException($"The data file name '{wanted}' has nothing left once the characters that a script cannot hold are removed.");

		if (!LevelNames.IsPlainText(cleaned))
			throw new CommandInvalidArgumentsException($"The data file name '{cleaned}' has characters that are not plain English text.");

		return cleaned;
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
