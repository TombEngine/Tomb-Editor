using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Build;
using TombIDE.Extensions;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using ProjectLevel = TombIDE.Core.Projects.ProjectLevel;
using StudioBuildOutcome = TombIDE.ScriptingStudio.Hosting.ScriptBuildOutcome;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Builds the levels and the scripts of the open projects for extensions, and tells them of every build.
/// </summary>
internal sealed class ProjectBuilds : IProjectBuilds
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ShellViewModel _shell;
	private readonly OpenStudios _studios;
	private readonly ProjectOpening _opening;
	private readonly ExtensionNotices _notices;
	private readonly Localizer _text;
	private readonly IUiDispatcher? _dispatcher;
	private readonly HashSet<ProjectId> _building = [];

	// The builds of levels that extensions asked for and wait for, and the ends of builds that are not told yet.
	private int _requested;
	private int _untold;
	private TaskCompletionSource _idle = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectBuilds"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="studios">Finds the script editors.</param>
	/// <param name="opening">Knows what a project is in the middle of.</param>
	/// <param name="notices">Tells the extensions of the builds.</param>
	/// <param name="messenger">The messenger of the IDE, which tells of the builds of levels.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public ProjectBuilds(ShellViewModel shell, OpenStudios studios, ProjectOpening opening, ExtensionNotices notices, IMessenger messenger, Localizer text, IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_studios = studios;
		_opening = opening;
		_notices = notices;
		_text = text;
		_dispatcher = dispatcher;

		messenger.Register<ProjectBuilds, LevelsBuiltMessage>(this, static (builds, message) => builds.Tell(message));
		messenger.Register<ProjectBuilds, BuildStateChangedMessage>(this, static (builds, message) => builds.Follow(message));
		shell.AddEndingWork(WaitForCanceledBuildsAsync);
		studios.Follow(Attach);
	}

	/// <inheritdoc/>
	public event Func<LevelBuildNotice, Task>? LevelBuildEnded;

	/// <inheritdoc/>
	public event Func<ScriptBuildNotice, Task>? ScriptBuildEnded;

	/// <inheritdoc/>
	public async Task<LevelBuildOutcome> BuildLevelsAsync(ProjectId project, IReadOnlyList<string>? folders = null, CancellationToken cancellationToken = default)
	{
		string[]? chosen = folders is null ? null : [.. folders];

		try
		{
			return await _dispatcher.RunAsync(() => BuildLevelsOnUiThreadAsync(project, chosen, cancellationToken), cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			return new LevelBuildOutcome(BuildEnd.Cancelled) { Skipped = chosen ?? [] };
		}
	}

	/// <inheritdoc/>
	public async Task<Extensions.ScriptBuildOutcome> BuildScriptAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		try
		{
			return await _dispatcher.RunAsync(() => BuildScriptOnUiThreadAsync(project, cancellationToken), cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			return new Extensions.ScriptBuildOutcome(BuildEnd.Cancelled);
		}
	}

	private async Task<LevelBuildOutcome> BuildLevelsOnUiThreadAsync(ProjectId project, string[]? folders, CancellationToken cancellationToken)
	{
		if (_shell.Find(project) is not { } session)
			return RefuseLevels(RefusalKind.NothingOpen, _text["TombIDE.Shell.Extensions.NotOpen"]);

		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		cancellationToken.ThrowIfCancellationRequested();

		if (FindLevelRefusal(session) is { } refusal)
			return refusal;

		if (session.GetPage(ShellPageIds.Levels) is not LevelManagerPageViewModel page)
			return RefuseLevels(RefusalKind.NothingOpen, _text["TombIDE.Shell.Extensions.NotOpen"]);

		string[] all = [.. session.Session.Project.ListLevels().Select(static level => level.Directory)];

		if (folders?.FirstOrDefault(folder => !all.Contains(folder, StringComparer.OrdinalIgnoreCase)) is { } unknown)
			return RefuseLevels(RefusalKind.NotPossible, _text.Format("TombIDE.Shell.Extensions.NoSuchLevel", unknown));

		string[] asked = folders is null ? all : [.. all.Where(folder => folders.Contains(folder, StringComparer.OrdinalIgnoreCase))];

		await page.List.ReloadFromAsync(session.Session.Project).ConfigureAwait(true);

		if (cancellationToken.IsCancellationRequested)
			return new LevelBuildOutcome(BuildEnd.Cancelled) { Skipped = asked };

		// The user can have closed the project while the list was read.
		if (FindLevelRefusal(session) is { } laterRefusal)
			return laterRefusal;

		BuildResult result;

		_requested++;

		try
		{
			result = await page.Build.BuildLevelsAsync(folders ?? all, cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			_requested--;
		}

		return result.Outcome == BuildOutcome.NothingToBuild
			? RefuseLevels(RefusalKind.NotPossible, _text.Format("TombIDE.Shell.Extensions.NoLevels", session.Name))
			: Copy(session.Session.Project.ListLevels(), asked, result);
	}

	private LevelBuildOutcome? FindLevelRefusal(ProjectSessionViewModel session)
	{
		if (!_shell.Sessions.Contains(session))
			return RefuseLevels(RefusalKind.NothingOpen, _text["TombIDE.Shell.Extensions.NotOpen"]);

		return _opening.GetOperationReason(session) is { } busy ? RefuseLevels(RefusalKind.Busy, busy) : null;
	}

	private async Task<Extensions.ScriptBuildOutcome> BuildScriptOnUiThreadAsync(ProjectId project, CancellationToken cancellationToken)
	{
		if (_shell.Find(project) is not { } session)
			return RefuseScript(RefusalKind.NothingOpen, _text["TombIDE.Shell.Extensions.NotOpen"]);

		if (await _studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { } studio)
			return RefuseScript(RefusalKind.NothingOpen, _text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		if (_opening.GetOperationReason(session) is { } busy)
			return RefuseScript(RefusalKind.Busy, busy);

		ScriptBuildReport report = await studio.BuildScriptAsync(cancellationToken).ConfigureAwait(true);

		return report.Outcome switch
		{
			StudioBuildOutcome.NoBuilder => RefuseScript(RefusalKind.NotPossible, _text.Format("TombIDE.Shell.Extensions.NoScriptBuild", session.Name)),
			StudioBuildOutcome.NotRun => new Extensions.ScriptBuildOutcome(BuildEnd.Cancelled),
			_ => Copy(report)
		};
	}

	private void Attach(ProjectId project, IStudioAccess studio)
		=> studio.ScriptBuilt += (_, e) => TellLater(() => _notices.Raise(ScriptBuildEnded, new ScriptBuildNotice(project, Copy(e.Report)) { IsAfterSave = e.IsAfterSave }));

	private void Tell(LevelsBuiltMessage message)
	{
		var project = new ProjectId(message.Session.Id);
		LevelBuildOutcome outcome = Copy(message.Request.Levels, [.. message.Request.Levels.Select(static level => level.Directory)], message.Result);

		TellLater(() => _notices.Raise(LevelBuildEnded, new LevelBuildNotice(project, outcome)));
	}

	// A build that no extension asked for or hears of holds nothing up.
	private bool IsIdle => _untold == 0 && (_building.Count == 0 || (_requested == 0 && LevelBuildEnded is null));

	private void Follow(BuildStateChangedMessage message)
	{
		var project = new ProjectId(message.Session.Id);

		_ = message.IsBuilding ? _building.Add(project) : _building.Remove(project);
		TellIdle();
	}

	private void TellIdle()
	{
		if (IsIdle)
			_ = _idle.TrySetResult();
	}

	// The close of a project cancels its build and does not wait for Tomb Editor to end. The extensions hear of the build while they still run, unless Tomb Editor hangs.
	private async Task WaitForCanceledBuildsAsync()
	{
		if (IsIdle)
			return;

		_idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		try
		{
			await _idle.Task.WaitAsync(ExtensionProgram.EndingLimit).ConfigureAwait(true);
		}
		catch (TimeoutException)
		{
			s_logger.Warn("TombIDE ends although a build has not.");
		}
	}

	// TombIDE is still in the middle of its own work when it tells of a build.
	private void TellLater(Action raise)
	{
		if (_dispatcher is null)
		{
			raise();
			return;
		}

		_untold++;
		_dispatcher.PostNotice(() =>
		{
			raise();

			_untold--;
			TellIdle();
		});
	}

	private LevelBuildOutcome Copy(IReadOnlyList<ProjectLevel> levels, IReadOnlyList<string> asked, BuildResult result)
	{
		ProjectLevelBuild[] built = [.. result.Levels.Where(static level => level.Status is LevelBuildStatus.Succeeded or LevelBuildStatus.Failed).Select(level => new ProjectLevelBuild(FindFolder(levels, level.Prj2Path), level.Status == LevelBuildStatus.Succeeded ? BuildEnd.Done : BuildEnd.Failed)
		{
			FileName = level.OutputPath,
			Reason = level.Status == LevelBuildStatus.Failed ? level.Message ?? level.Reason : null,
			Warnings = level.Warnings
		})];

		LevelBuildOutcome outcome = result.Outcome switch
		{
			BuildOutcome.Succeeded => new LevelBuildOutcome(BuildEnd.Done),
			BuildOutcome.LevelsFailed => new LevelBuildOutcome(BuildEnd.Failed) { Reason = _text["TombIDE.Shell.LevelManager.Build.NotBuilt"] },
			BuildOutcome.Canceled => new LevelBuildOutcome(BuildEnd.Cancelled),
			_ => new LevelBuildOutcome(BuildEnd.Failed) { Reason = result.Message is { Length: > 0 } message ? message : _text["TombIDE.Shell.Extensions.BuildNotRun"] }
		};

		return outcome with
		{
			Levels = built,
			Skipped = [.. asked.Except(built.Select(static level => level.Folder), StringComparer.OrdinalIgnoreCase)],
			Failure = ToFailure(result.Outcome)
		};
	}

	private static LevelBuildFailure? ToFailure(BuildOutcome outcome) => outcome switch
	{
		BuildOutcome.Succeeded or BuildOutcome.Canceled or BuildOutcome.NothingToBuild => null,
		BuildOutcome.LevelsFailed => LevelBuildFailure.LevelNotBuilt,
		BuildOutcome.EditorUnavailable or BuildOutcome.StartupFailed => LevelBuildFailure.NotStarted,
		BuildOutcome.Crashed => LevelBuildFailure.Crashed,
		_ => LevelBuildFailure.Error
	};

	private static string FindFolder(IReadOnlyList<ProjectLevel> levels, string file)
		=> levels.FirstOrDefault(level => string.Equals(level.Directory, Path.GetDirectoryName(file), StringComparison.OrdinalIgnoreCase))?.Directory ?? Path.GetDirectoryName(file) ?? file;

	private Extensions.ScriptBuildOutcome Copy(ScriptBuildReport report)
	{
		bool isSuccess = report.Outcome == StudioBuildOutcome.Succeeded;

		return new Extensions.ScriptBuildOutcome(isSuccess ? BuildEnd.Done : BuildEnd.Failed)
		{
			Reason = isSuccess ? null : _text["TombIDE.Shell.Extensions.ScriptBuildFailed"],
			Problems = [.. report.Problems.Select(ScriptCopies.Copy)],
			Duration = report.Duration
		};
	}

	private static LevelBuildOutcome RefuseLevels(RefusalKind kind, string reason)
		=> new(BuildEnd.Refused) { Refusal = kind, Reason = reason };

	private static Extensions.ScriptBuildOutcome RefuseScript(RefusalKind kind, string reason)
		=> new(BuildEnd.Refused) { Refusal = kind, Reason = reason };
}
