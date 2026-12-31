using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Extensions;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using TombLib.Extensions;
using ProjectLevel = TombIDE.Core.Projects.ProjectLevel;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Changes the levels of the open projects for extensions, with the steps of the Level Manager.
/// </summary>
/// <param name="opening">Finds the project and knows what it is in the middle of.</param>
/// <param name="steps">Makes the changes.</param>
/// <param name="prompts">Asks the user before a level is deleted.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class ProjectLevels(ProjectOpening opening, LevelSteps steps, IShellPrompts prompts, Localizer text, IUiDispatcher? dispatcher = null) : IProjectLevels
{
	private const string Texts = "TombIDE.Shell.Extensions.Levels.";
	private const string ListTitle = "TombIDE.Shell.Modes.Levels.Title";
	private const string DeleteTitle = "TombIDE.Shell.LevelManager.Delete.Title";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly LevelErrorText _errors = new(text);

	/// <inheritdoc/>
	public Task<LevelOutcome> CreateAsync(ProjectId project, NewLevel level, CancellationToken cancellationToken = default)
		=> ChangeAsync(project, "TombIDE.Shell.LevelManager.New.Title", session => CreateAsync(session, level, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<LevelOutcome> ImportAsync(ProjectId project, LevelImport level, CancellationToken cancellationToken = default)
	{
		// The list can change while the files are copied.
		string[] files = [level.FileName, .. level.MoreFiles];

		if (files.FirstOrDefault(static file => !Path.IsPathFullyQualified(file)) is { } relative)
			throw new ArgumentException("The path " + relative + " is not a full path.", nameof(level));

		return ChangeAsync(project, "TombIDE.Shell.LevelManager.Import.Title", session => ImportAsync(session, level, files, cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<LevelOutcome> RenameAsync(ProjectId project, string folder, LevelRename rename, CancellationToken cancellationToken = default)
		=> ChangeAsync(project, "TombIDE.Shell.Rename.Level.Title", session => WithLevelAsync(session, folder, level => RenameAsync(session, level, rename, cancellationToken)), cancellationToken);

	/// <inheritdoc/>
	public Task<LevelOutcome> MoveAsync(ProjectId project, string folder, int index, CancellationToken cancellationToken = default)
		=> ChangeAsync(project, ListTitle, session => WithLevelAsync(session, folder, level => MoveAsync(session, level, index, cancellationToken)), cancellationToken);

	/// <inheritdoc/>
	public Task<LevelOutcome> ChooseFileAsync(ProjectId project, string folder, string? fileName, CancellationToken cancellationToken = default)
		=> ChangeAsync(project, ListTitle, session => WithLevelAsync(session, folder, level => ChooseFileAsync(session, level, fileName, cancellationToken)), cancellationToken);

	/// <inheritdoc/>
	public Task<LevelOutcome> DeleteAsync(ProjectId project, string folder, CancellationToken cancellationToken = default)
	{
		// The user agreed to what the question said: a folder that comes back meanwhile stays, and another level in the folder is not taken for the one that the question named.
		ProjectLevel? named = null;
		LevelRemovalPlan? asked = null;

		return ChangeAsync(
			project,
			DeleteTitle,
			session => named is { } level && session.Session.Project.IndexOf(level) >= 0
				? DeleteAsync(session, level, asked is { RecyclesFolder: true }, cancellationToken)
				: Task.FromResult(Refuse(RefusalKind.NotPossible, text[LevelErrorText.Key(LevelProblem.NotListed)])),
			cancellationToken,
			session => FindLevel(session, folder) is { } level
				? AskToDeleteAsync(session, named = level, asked = LevelRemovalPlan.For(session.Session.Project, level), cancellationToken)
				: Task.FromResult<(IDisposable?, LevelOutcome?)>((null, RefuseUnknown(folder))));
	}

	/// <inheritdoc/>
	public Task<LevelScriptState?> ReadScriptEntryAsync(ProjectId project, string levelName, CancellationToken cancellationToken = default)
	{
		return dispatcher.RunAsync(ReadAsync, cancellationToken);

		async Task<LevelScriptState?> ReadAsync()
		{
			if (await opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { Studio: not null } session)
				return null;

			try
			{
				return await ReadScriptStateAsync(session, levelName, cancellationToken).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				s_logger.Warn(exception, "The scripts of {0} could not be read for an extension.", session.Name);

				return null;
			}
		}
	}

	/// <inheritdoc/>
	public Task<LevelOutcome> AddScriptEntryAsync(ProjectId project, string folder, LevelScriptEntry entry, CancellationToken cancellationToken = default)
		=> ChangeScriptsAsync(project, session => WithLevelAsync(session, folder, level => AddScriptEntryAsync(session, level, entry, cancellationToken)), cancellationToken);

	/// <inheritdoc/>
	public Task<LevelOutcome> RemoveScriptEntryAsync(ProjectId project, string levelName, CancellationToken cancellationToken = default)
		=> ChangeScriptsAsync(project, session => RemoveScriptEntryAsync(session, levelName, cancellationToken), cancellationToken);

	private Task<LevelOutcome> ChangeAsync(
		ProjectId project,
		string title,
		Func<ProjectSessionViewModel, Task<LevelOutcome>> change,
		CancellationToken cancellationToken,
		Func<ProjectSessionViewModel, Task<(IDisposable? Operation, LevelOutcome? Refused)>>? ask = null)
	{
		return dispatcher.RunAsync(RunAsync, cancellationToken);

		async Task<LevelOutcome> RunAsync()
		{
			(ProjectSessionViewModel? found, ProjectRefusal? refusal) = await opening.FindForChangeAsync(project, cancellationToken).ConfigureAwait(true);

			if (found is not { } session || (refusal ??= opening.FindWriteRefusal(session)) is not null)
				return Refuse(refusal!);

			(IDisposable? begun, LevelOutcome? refused) = ask is null ? (session.BeginOperation(text[title]), null) : await ask(session).ConfigureAwait(true);

			if (begun is null)
				return refused!;

			using IDisposable operation = begun;

			return await change(session).ConfigureAwait(true);
		}
	}

	private Task<LevelOutcome> ChangeScriptsAsync(ProjectId project, Func<ProjectSessionViewModel, Task<LevelOutcome>> change, CancellationToken cancellationToken)
	{
		return dispatcher.RunAsync(RunAsync, cancellationToken);

		async Task<LevelOutcome> RunAsync()
		{
			if (await opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

			// An open window can be the question about the text that would change. A build of the levels goes on.
			if ((opening.GetWindowReason() ?? opening.GetOperationReason(session)) is { } busy)
				return Refuse(RefusalKind.Busy, busy);

			// The scripts are read before they are changed, so two calls that overlap would both find nothing.
			using IDisposable operation = session.BeginOperation(text[Texts + "ScriptEntry"]);

			LevelOutcome outcome;

			try
			{
				outcome = await change(session).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				s_logger.Warn(exception, "The scripts of {0} could not be changed for an extension.", session.Name);

				outcome = Refuse(RefusalKind.Failed, text.Format(Texts + "ScriptsFailed", exception.Message));
			}

			// The scripts are all that was changed, so a warning is about them.
			return outcome with { Scripts = DescribeOutcome(session, outcome.Reason ?? outcome.Warnings.FirstOrDefault(), outcome.Kind == OutcomeKind.Done) };
		}
	}

	private async Task<LevelOutcome> WithLevelAsync(ProjectSessionViewModel session, string folder, Func<ProjectLevel, Task<LevelOutcome>> work)
	{
		return FindLevel(session, folder) is { } level
			? await work(level).ConfigureAwait(true)
			: RefuseUnknown(folder);
	}

	private static ProjectLevel? FindLevel(ProjectSessionViewModel session, string folder)
		=> session.Session.Project.ListLevels().FirstOrDefault(level => FolderPaths.IsSame(level.Directory, folder));

	private LevelOutcome RefuseUnknown(string folder)
		=> Refuse(RefusalKind.NotPossible, text.Format("TombIDE.Shell.Extensions.NoSuchLevel", folder));

	private async Task<LevelOutcome> CreateAsync(ProjectSessionViewModel session, NewLevel level, CancellationToken cancellationToken)
	{
		if (FindEntryRefusal(level.ScriptEntry, level.DataFileName, level.Name, out string dataFileName) is { } refusal)
			return Refuse(refusal);

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		var request = new NewLevelRequest
		{
			Name = level.Name,
			DataFileName = dataFileName,
			GenerateScript = level.ScriptEntry is not null,
			AmbientSoundId = level.ScriptEntry?.AmbientSound ?? section.DefaultAmbientSoundId,
			EnableHorizon = level.ScriptEntry is { HasHorizon: true }
		};

		return await TryAsync(FindNewFolderLeft(session, level.Name), async () =>
		{
			(LevelCreationResult result, ScriptStepResult scripts) = await steps.CreateAsync(session, request, cancellationToken).ConfigureAwait(true);

			return await AnswerAsync(result.Level, [], FollowScripts(session, result.Level.Name, scripts)).ConfigureAwait(true);
		}).ConfigureAwait(true);
	}

	private async Task<LevelOutcome> ImportAsync(ProjectSessionViewModel session, LevelImport level, string[] files, CancellationToken cancellationToken)
	{
		string name = level.Name ?? Path.GetFileNameWithoutExtension(level.FileName);

		if (FindEntryRefusal(level.ScriptEntry, level.DataFileName, name, out string dataFileName) is { } refusal)
			return Refuse(refusal);

		bool changesInPlace = level is { StaysInPlace: true, ChangesFilesInPlace: true };

		if (changesInPlace && Path.GetDirectoryName(level.FileName) is { } folder && await opening.FindEditorRefusalAsync([folder], tree: null, cancellationToken).ConfigureAwait(true) is { } open)
			return Refuse(open);

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		var request = new ImportLevelRequest
		{
			Name = name,
			DataFileName = dataFileName,
			SourcePrj2File = level.FileName,
			Mode = level.StaysInPlace ? LevelImportMode.KeepInPlace : files.Length > 1 ? LevelImportMode.CopySelectedFiles : LevelImportMode.CopySpecifiedFile,
			SelectedFiles = files,
			UpdateGameSettings = changesInPlace,
			GenerateScript = level.ScriptEntry is not null,
			AmbientSoundId = level.ScriptEntry?.AmbientSound ?? section.DefaultAmbientSoundId,
			EnableHorizon = level.ScriptEntry is { HasHorizon: true }
		};

		// The files of the user are written before the project lists the level.
		var written = new WrittenFiles();

		return await TryAsync(level.StaysInPlace ? () => written.Describe(request.Mode, text) : FindNewFolderLeft(session, name), async () =>
		{
			(LevelImportResult result, ScriptStepResult scripts) = await steps.ImportAsync(session, request, written, cancellationToken).ConfigureAwait(true);

			return await AnswerAsync(
				result.Level,
				[
					.. result.Failures.Select(failure => text.Format(Texts + "FileNotUpdated", Path.GetFileName(failure.FilePath), failure.Message)),
					.. result.Repairs.Select(repair => text.Format(Texts + "FileRepaired", Path.GetFileName(repair.FilePath), repair.Message))
				],
				FollowScripts(session, result.Level.Name, scripts)).ConfigureAwait(true);
		}).ConfigureAwait(true);
	}

	private async Task<LevelOutcome> RenameAsync(ProjectSessionViewModel session, ProjectLevel level, LevelRename rename, CancellationToken cancellationToken)
	{
		(LevelRenameChoices choices, _) = await LevelSteps.ReadRenameChoicesAsync(session, level, rename.Name, cancellationToken).ConfigureAwait(true);
		bool renamesFolder = !rename.KeepsFolder && choices.CanRenameFolder;
		bool lacksEntry = !rename.KeepsScriptEntry && (choices.ShowScriptError || choices.ShowLanguageError);

		if (renamesFolder && await opening.FindEditorRefusalAsync([], level.Directory, cancellationToken).ConfigureAwait(true) is { } open)
			return Refuse(open, level);

		var request = new LevelRenameRequest(rename.Name, renamesFolder, !rename.KeepsScriptEntry && choices.CanRenameScript);

		return await TryAsync(renamesFolder ? FindMovedFolder(level, rename.Name) : static () => null, async () =>
		{
			(LevelRenameResult result, ScriptStepResult scripts) = await steps.RenameAsync(session, level, request, cancellationToken).ConfigureAwait(true);

			if (!result.ChangesMade)
				return new LevelOutcome(OutcomeKind.Unchanged) { Level = ProjectCopies.Copy(level) };

			LevelScriptOutcome? followed = lacksEntry && result.OldName != result.NewName
				? DescribeOutcome(session, session.Studio is null ? FindNoStudio(session).Reason : text.Format(Texts + "ScriptsNotRenamed", result.OldName))
				: FollowScripts(session, result.OldName, scripts);

			return await AnswerAsync(result.Level, [], followed).ConfigureAwait(true);
		}, level).ConfigureAwait(true);
	}

	private async Task<LevelOutcome> MoveAsync(ProjectSessionViewModel session, ProjectLevel level, int index, CancellationToken cancellationToken)
	{
		IReadOnlyList<ProjectLevel> all = session.Session.Project.ListLevels();

		if (index < 0 || index >= all.Count)
			return Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "NoSuchPosition", session.Name, index)), level);

		if (session.Session.Project.IndexOf(level) == index)
			return new LevelOutcome(OutcomeKind.Unchanged) { Level = ProjectCopies.Copy(level) };

		return await TryAsync(static () => null, async () =>
		{
			_ = await steps.MoveAsync(session, level, index, cancellationToken).ConfigureAwait(true);

			return await AnswerAsync(level).ConfigureAwait(true);
		}, level).ConfigureAwait(true);
	}

	private async Task<LevelOutcome> ChooseFileAsync(ProjectSessionViewModel session, ProjectLevel level, string? fileName, CancellationToken cancellationToken)
	{
		string? file = fileName is null ? null : LevelFiles.Find(level, fileName);

		if (fileName is not null && file is null)
			return Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(LevelErrorText.Key(LevelProblem.FileNotInLevel), Path.GetFileName(fileName))), level);

		if (string.Equals(level.StartupFile, file, StringComparison.Ordinal))
			return new LevelOutcome(OutcomeKind.Unchanged) { Level = ProjectCopies.Copy(level) };

		return await TryAsync(static () => null, async () =>
		{
			LevelFileChange change = await steps.SetMainFileAsync(session, level, file, cancellationToken).ConfigureAwait(true);

			return await AnswerAsync(change.Level).ConfigureAwait(true);
		}, level).ConfigureAwait(true);
	}

	private async Task<(IDisposable? Operation, LevelOutcome? Refused)> AskToDeleteAsync(ProjectSessionViewModel session, ProjectLevel level, LevelRemovalPlan plan, CancellationToken cancellationToken)
	{
		if (plan.RecyclesFolder && await opening.FindEditorRefusalAsync([], level.Directory, cancellationToken).ConfigureAwait(true) is { } open)
			return (null, Refuse(open, level));

		(IDisposable? operation, ProjectRefusal? refusal) = await opening.AskAsync(
			session, text[DeleteTitle], () => LevelQuestions.ConfirmDeleteAsync(prompts, text, level.Name, plan), text.Format(Texts + "Kept", level.Name)).ConfigureAwait(true);

		return (operation, refusal is null ? null : Refuse(refusal, level));
	}

	private async Task<LevelOutcome> DeleteAsync(ProjectSessionViewModel session, ProjectLevel level, bool mayRecycle, CancellationToken cancellationToken)
	{
		LevelRemovalPlan plan = LevelRemovalPlan.For(session.Session.Project, level);
		bool recycles = mayRecycle && plan.RecyclesFolder;

		// The user can have opened the level while the question was there.
		if (recycles && await opening.FindEditorRefusalAsync([], level.Directory, cancellationToken).ConfigureAwait(true) is { } open)
			return Refuse(open, level);

		Extensions.ProjectLevel before = await Task.Run(() => ProjectCopies.Copy(level), CancellationToken.None).ConfigureAwait(true);

		LevelOutcome outcome = await TryAsync(
			() => IsGone() ? text.Format(Texts + "LeftRecycled", level.Directory) : null,
			async () =>
			{
				LevelRemovalResult removed = await steps.RemoveAsync(session, level, recycles, cancellationToken).ConfigureAwait(true);

				return new LevelOutcome(OutcomeKind.Done) { Level = before, Warnings = DescribeKeptFolder(level, plan), IsRecycled = removed.FolderRecycled };
			},
			level).ConfigureAwait(true);

		return outcome.Kind == OutcomeKind.Refused ? outcome with { IsRecycled = IsGone() } : outcome;

		bool IsGone()
			=> recycles && !Directory.Exists(level.Directory);
	}

	private IReadOnlyList<string> DescribeKeptFolder(ProjectLevel level, LevelRemovalPlan plan)
	{
		string? kept = plan.Folder switch
		{
			LevelFolderFate.Link => text.Format(LevelErrorText.Key(LevelProblem.FolderIsLink), level.Directory),
			LevelFolderFate.Shared => text.Format(LevelErrorText.Key(LevelProblem.FolderShared), plan.OtherLevel ?? string.Empty),
			_ => null
		};

		return kept is null ? [] : plan.ComesBack ? [kept, text[LevelQuestions.ComesBackKey]] : [kept];
	}

	private async Task<LevelOutcome> AddScriptEntryAsync(ProjectSessionViewModel session, ProjectLevel level, LevelScriptEntry entry, CancellationToken cancellationToken)
	{
		if (FindEntryRefusal(entry, entry.DataFileName, level.Name, out string dataFileName) is { } refusal)
			return Refuse(refusal, level);

		LevelScriptSection section = LevelScriptSection.For(session.Session.Project.Engine);
		ScriptRegistration registration = section.Register(level.Name, dataFileName, entry.AmbientSound ?? section.DefaultAmbientSoundId, entry.HasHorizon);
		LevelScriptChange change = await LevelScriptSteps.AddAsync(session, registration, cancellationToken).ConfigureAwait(true);

		return change.Kind switch
		{
			LevelScriptChangeKind.Done => await AnswerAsync(level, change.IsIncomplete ? [text.Format(Texts + "ScriptIncomplete", level.Name)] : []).ConfigureAwait(true),
			LevelScriptChangeKind.NoStudio => Refuse(FindNoStudio(session), level),
			LevelScriptChangeKind.NoPlace => Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "ScriptNoPlace", level.Name)), level),
			_ => change.Before.IsComplete
				? new LevelOutcome(OutcomeKind.Unchanged) { Level = ProjectCopies.Copy(level) }
				: Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "ScriptIncomplete", level.Name)), level)
		};
	}

	private async Task<LevelOutcome> RemoveScriptEntryAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
	{
		LevelScriptChange change = await LevelScriptSteps.RemoveAsync(session, levelName, cancellationToken).ConfigureAwait(true);

		switch (change.Kind)
		{
			case LevelScriptChangeKind.NoStudio:
				return Refuse(FindNoStudio(session));

			case LevelScriptChangeKind.NothingThere:
				return new LevelOutcome(OutcomeKind.Unchanged);

			case LevelScriptChangeKind.NotRemovable:
				return Refuse(RefusalKind.NotPossible, text.Format(Texts + "ScriptNotRemovable", levelName));
		}

		// The scripts are changed: neither a cancellation nor a failure to read them again hides that.
		LevelScriptStatus left = await LevelScriptStatusReader.ReadOrNothingAsync(session.ScriptRequests, levelName, CancellationToken.None).ConfigureAwait(true);

		return new LevelOutcome(OutcomeKind.Done)
		{
			Warnings = left.ScriptEntryDefined || left.StringDefined ? [text.Format(Texts + "ScriptLeft", levelName)] : []
		};
	}

	// What fails says what is left behind, which the services take back as far as they can.
	private async Task<LevelOutcome> TryAsync(Func<string?> findLeft, Func<Task<LevelOutcome>> change, ProjectLevel? level = null)
	{
		try
		{
			return await change().ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (findLeft() is null)
		{
			throw;
		}
		catch (Exception exception) when (exception is LevelOperationException or IOException or UnauthorizedAccessException or ProjectFileException or OperationCanceledException)
		{
			s_logger.Warn(exception, "The levels could not be changed for an extension.");

			string reason = _errors.Describe(exception);
			RefusalKind kind = exception is LevelOperationException { Problem: not (LevelProblem.Failed or LevelProblem.FolderLocked) } ? RefusalKind.NotPossible : RefusalKind.Failed;

			return findLeft() is { } left
				? Refuse(new ProjectRefusal(RefusalKind.Failed, text.Format(Texts + "FailedAndLeft", reason, left)), level)
				: Refuse(new ProjectRefusal(kind, reason), level);
		}
	}

	// Asked before the change, so that a folder that was there is not taken for something that the change left.
	private Func<string?> FindNewFolderLeft(ProjectSessionViewModel session, string name)
	{
		if (LevelNames.ValidateName(name) is not { } cleaned)
			return static () => null;

		string folder = Path.Combine(session.Session.Project.LevelsDirectory, cleaned);

		return IsFilled(folder) ? static () => null : () => IsFilled(folder) ? text.Format(Texts + "LeftFolder", folder) : null;
	}

	private static bool IsFilled(string folder)
		=> Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();

	private Func<string?> FindMovedFolder(ProjectLevel level, string newName)
	{
		if (!Directory.Exists(level.Directory) || LevelNames.ValidateName(newName) is not { } cleaned || Path.GetDirectoryName(level.Directory) is not { } parent)
			return static () => null;

		string folder = Path.Combine(parent, cleaned);

		// A name that differs only in its case goes through a folder with an addition.
		return () => Directory.Exists(level.Directory)
			? null
			: text.Format(Texts + "LeftMoved", Directory.Exists(folder) ? folder : Directory.EnumerateDirectories(parent, cleaned + "_TEMP*").FirstOrDefault() ?? folder);
	}

	private ProjectRefusal? FindEntryRefusal(LevelScriptEntry? entry, string? wanted, string levelName, out string dataFileName)
	{
		DataFileNameChoice choice = LevelNames.ChooseDataFileName(wanted, levelName);

		dataFileName = choice.Name;

		if (choice.Problem is { } problem)
			return new ProjectRefusal(RefusalKind.NotPossible, text.Format(LevelErrorText.Key(problem), choice.Name));

		return entry?.AmbientSound is < 0 and { } sound ? new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "AmbientSound", sound)) : null;
	}

	private async Task<LevelScriptState> ReadScriptStateAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
	{
		LevelScriptStatus status = await LevelScriptSteps.ReadAsync(session, levelName, cancellationToken).ConfigureAwait(true);
		var state = new LevelScriptState(status.ScriptEntryDefined, status.StringDefined) { Kind = KindOf(session) };

		if (!status.ScriptEntryDefined && !status.StringDefined)
		{
			string nothing = text.Format(Texts + "ScriptNothing", levelName);

			return state with { RenameObstacle = nothing, RemovalObstacle = nothing };
		}

		(bool canRename, bool canRemove) = await CheckScriptChangesAsync(session, levelName, cancellationToken).ConfigureAwait(true);
		bool isComplete = LevelRenamePlanner.HasAllEntries(session.Session.Project.Engine, status);

		return state with
		{
			RenameObstacle = isComplete && canRename ? null : text.Format(Texts + (isComplete ? "ScriptNoPlace" : "ScriptIncomplete"), levelName),
			RemovalObstacle = canRemove ? null : text.Format(Texts + "ScriptNotRemovable", levelName)
		};
	}

	// What the scripts have is known even when a change of it cannot be worked out.
	private static async Task<(bool CanRename, bool CanRemove)> CheckScriptChangesAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken)
	{
		try
		{
			return await LevelScriptSteps.CheckChangesAsync(session, levelName, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The scripts of {0} could not be checked for a change.", session.Name);

			return (false, false);
		}
	}

	// What became of the scripts after a change of the project that they follow.
	private LevelScriptOutcome? FollowScripts(ProjectSessionViewModel session, string levelName, ScriptStepResult scripts) => scripts.Kind switch
	{
		ScriptStepKind.NotNeeded => null,
		ScriptStepKind.NoStudio => DescribeOutcome(session, FindNoStudio(session).Reason),
		ScriptStepKind.Failed => DescribeOutcome(session, text.Format(Texts + "ScriptsFailed", scripts.Failure?.Message ?? string.Empty)),
		_ => scripts.ChangedNothing
			? DescribeOutcome(session, text.Format(Texts + "ScriptNoPlace", levelName))
			: DescribeOutcome(session, scripts.IsIncomplete ? text.Format(Texts + "ScriptIncomplete", levelName) : null, isChanged: true)
	};

	private static LevelScriptOutcome DescribeOutcome(ProjectSessionViewModel session, string? reason, bool isChanged = false)
		=> new(isChanged) { Kind = KindOf(session), Reason = reason };

	private static LevelScriptKind KindOf(ProjectSessionViewModel session) => session.Session.Project.Engine.Levels.ScriptTarget switch
	{
		LevelScriptTarget.LuaFile => LevelScriptKind.Lua,
		LevelScriptTarget.GameflowFile => LevelScriptKind.GameFlow,
		_ => LevelScriptKind.Classic
	};

	private ProjectRefusal FindNoStudio(ProjectSessionViewModel session)
		=> new(RefusalKind.NothingOpen, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

	// The folder is read again, which can be on a slow drive.
	private static Task<LevelOutcome> AnswerAsync(ProjectLevel level, IReadOnlyList<string>? warnings = null, LevelScriptOutcome? scripts = null)
	{
		string[] all = [.. warnings ?? [], .. scripts?.Reason is { } reason ? [reason] : Array.Empty<string>()];

		return Task.Run(() => new LevelOutcome(OutcomeKind.Done) { Level = ProjectCopies.Copy(level), Warnings = all, Scripts = scripts }, CancellationToken.None);
	}

	private static LevelOutcome Refuse(ProjectRefusal refusal, ProjectLevel? level = null)
		=> refusal.On(new LevelOutcome(OutcomeKind.Refused) { Level = level is null ? null : ProjectCopies.Copy(level) });

	private static LevelOutcome Refuse(RefusalKind kind, string reason)
		=> Refuse(new ProjectRefusal(kind, reason));
}
