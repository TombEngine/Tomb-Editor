using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Extensions;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Makes the release archives of the open projects for extensions, with the steps of the Publish page.
/// </summary>
/// <param name="opening">Finds the project and knows what it is in the middle of.</param>
/// <param name="publisher">Lists the files of an archive.</param>
/// <param name="steps">Writes the archive.</param>
/// <param name="prompts">Asks the user before a file is replaced.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class ProjectPublishing(ProjectOpening opening, IPublishService publisher, PublishSteps steps, IShellPrompts prompts, Localizer text, IUiDispatcher? dispatcher = null) : IProjectPublishing
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public Task<ReleaseContent?> ReadContentAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		return dispatcher.RunAsync(ReadAsync, cancellationToken);

		async Task<ReleaseContent?> ReadAsync()
		{
			if (await opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return null;

			try
			{
				PublishPlan plan = await publisher.PlanAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

				return Copy(session, plan);
			}
			catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The files of an archive of {0} could not be listed for an extension.", session.Name);

				return null;
			}
		}
	}

	/// <inheritdoc/>
	public Task<PublishOutcome> PublishAsync(ProjectId project, Release? release = null, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
	{
		if (release?.FileName is { } fileName && !Path.IsPathFullyQualified(fileName))
			throw new ArgumentException("The path of the archive is not a full path.", nameof(release));

		return dispatcher.RunAsync(() => PublishOnUiThreadAsync(project, release ?? new Release(), progress, cancellationToken), cancellationToken);
	}

	private async Task<PublishOutcome> PublishOnUiThreadAsync(ProjectId project, Release release, IProgress<double>? progress, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel? found, ProjectRefusal? refusal) = await opening.FindForChangeAsync(project, cancellationToken).ConfigureAwait(true);

		if (found is not { } session || refusal is not null)
			return Refuse(refusal!);

		string archive = release.FileName ?? PublishArchivePath.Suggest(publisher, session.Session.Project);

		if (await FindRefusalAsync(session, archive, cancellationToken).ConfigureAwait(true) is { } obstacle)
			return Refuse(obstacle);

		bool replaces = File.Exists(archive);

		if (replaces)
		{
			if ((opening.FindChangeRefusal(session) ?? opening.BringToFront(session)) is { } hidden)
				return Refuse(hidden);

			if (!await steps.ConfirmReplaceAsync(prompts, archive, namesFolder: true).ConfigureAwait(true))
				return Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format("TombIDE.Shell.Extensions.Publish.Kept", archive)));
		}

		// The user can have done something else while the files were listed or before the answer.
		if (opening.FindChangeRefusal(session) is { } later)
			return Refuse(later);

		cancellationToken.ThrowIfCancellationRequested();

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Publish.Title"]);

		// The archive has files that a page may have kept back for a moment, such as the settings of the splash screen.
		await session.FlushPendingWorkAsync().ConfigureAwait(true);

		try
		{
			PublishResult result = await steps.PublishAsync(session, new PublishRequest(archive, release.ReadmeText) { Replaces = replaces }, progress is null ? null : new FractionProgress(progress), cancellationToken).ConfigureAwait(true);

			return new PublishOutcome(OutcomeKind.Done) { FileName = result.ArchivePath, Size = result.ArchiveSize, FileCount = result.FileCount };
		}
		catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
		{
			return Refuse(new ProjectRefusal(RefusalKind.Failed, steps.Describe(exception, archive)));
		}
	}

	private async Task<ProjectRefusal?> FindRefusalAsync(ProjectSessionViewModel session, string archive, CancellationToken cancellationToken)
	{
		if (PublishArchivePath.Check(archive) is { IsValid: false } check)
			return new ProjectRefusal(RefusalKind.NotPossible, steps.Describe(check));

		try
		{
			if (Directory.Exists(archive) || (File.Exists(archive) && File.GetAttributes(archive).HasFlag(FileAttributes.ReadOnly)))
				return new ProjectRefusal(RefusalKind.NotPossible, text.Format("TombIDE.Shell.Extensions.Publish.NotReplaceable", archive));

			PublishPlan plan = await publisher.PlanAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

			return DescribeObstacle(session, plan) is { } obstacle
				? new ProjectRefusal(session.IsBuildingLevels() ? RefusalKind.Busy : RefusalKind.NotPossible, obstacle)
				: null;
		}
		catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
		{
			return new ProjectRefusal(RefusalKind.Failed, text.Format("TombIDE.Shell.Publish.Error.List", exception.Message));
		}
	}

	private ReleaseContent Copy(ProjectSessionViewModel session, PublishPlan plan)
	{
		Project project = session.Session.Project;
		PublishEntry[] levels = [.. plan.CompiledLevels(project)];

		return new ReleaseContent
		{
			Files = [.. plan.Entries.Select(entry => new ReleaseFile(entry.ArchivePath, entry.Size) { SourceFile = entry.SourcePath, IsLevel = levels.Contains(entry) })],
			SuggestedFileName = PublishArchivePath.Suggest(publisher, project),
			Obstacle = DescribeObstacle(session, plan)
		};
	}

	private string? DescribeObstacle(ProjectSessionViewModel session, PublishPlan plan) => PublishSteps.FindObstacle(session, plan) switch
	{
		PublishObstacle.NoLevel => text.Format("TombIDE.Shell.Extensions.Publish.NoLevel", session.Name),
		PublishObstacle.NothingToPublish => text["TombIDE.Shell.Publish.Error.NothingToPublish"],
		PublishObstacle.Building => text.Format("TombIDE.Shell.Extensions.Building", session.Name),
		_ => null
	};

	private static PublishOutcome Refuse(ProjectRefusal refusal)
		=> refusal.On(new PublishOutcome(OutcomeKind.Refused));

	// What goes wrong in the extension while it shows the progress is no reason to give up the archive.
	private sealed class FractionProgress(IProgress<double> progress) : IProgress<PublishProgress>
	{
		private bool _hasFailed;

		public void Report(PublishProgress value)
		{
			if (_hasFailed)
				return;

			try
			{
				progress.Report(value.Fraction);
			}
			catch (Exception exception)
			{
				_hasFailed = true;
				s_logger.Warn(exception, "An extension could not take the progress of an archive.");
			}
		}
	}
}
