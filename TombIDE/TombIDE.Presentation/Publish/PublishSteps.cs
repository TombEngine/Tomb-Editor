using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Publish;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Publish;

/// <summary>
/// Writes the release archive of an open project, and tells of it in the status bar.
/// </summary>
/// <param name="publisher">Writes the archive.</param>
/// <param name="status">Tells the user what was done.</param>
/// <param name="text">The texts.</param>
public sealed class PublishSteps(IPublishService publisher, IShellStatus status, Localizer text)
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Tells what keeps a project from being published.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="plan">What the archive would contain.</param>
	/// <returns>The first obstacle.</returns>
	public static PublishObstacle FindObstacle(ProjectSessionViewModel session, PublishPlan plan)
	{
		if (session.Session.Project.ListLevels().Count == 0)
			return PublishObstacle.NoLevel;

		if (!plan.HasEngineFiles)
			return PublishObstacle.NothingToPublish;

		return session.IsBuildingLevels() ? PublishObstacle.Building : PublishObstacle.None;
	}

	/// <summary>
	/// Asks whether the archive that is there may be replaced.
	/// </summary>
	/// <param name="prompts">Asks the user.</param>
	/// <param name="archive">The path of the archive.</param>
	/// <param name="namesFolder">Whether the question has the full path: the user who did not choose the file has not seen its folder.</param>
	/// <returns><see langword="true"/> when the user agreed.</returns>
	public Task<bool> ConfirmReplaceAsync(IShellPrompts prompts, string archive, bool namesFolder = false)
		=> prompts.ConfirmAsync(
			text["TombIDE.Shell.Publish.Replace.Title"],
			text.Format("TombIDE.Shell.Publish.Replace.Message", namesFolder ? archive : Path.GetFileName(archive)),
			text["TombIDE.Shell.Publish.Replace.Confirm"],
			text["TombIDE.Shell.Publish.Replace.Cancel"]);

	/// <summary>
	/// Writes the archive. The caller holds the project while it is written, and has asked whether an archive that is there may be replaced.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="request">The file and the text of the README.</param>
	/// <param name="progress">Told of every file, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token that cancels the archive; the one that was there stays then.</param>
	/// <returns>The archive.</returns>
	/// <exception cref="PublishException">The archive was not written, and the one that was there is as it was (<see cref="Describe"/>).</exception>
	public async Task<PublishResult> PublishAsync(ProjectSessionViewModel session, PublishRequest request, IProgress<PublishProgress>? progress, CancellationToken cancellationToken)
	{
		status.Report(text.Format("TombIDE.Shell.Publish.Status.Writing", Path.GetFileName(request.OutputPath)));

		PublishResult result;

		try
		{
			result = await publisher.PublishAsync(() => session.Session.Project, request, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			status.Report(text["TombIDE.Shell.Publish.Status.Canceled"]);

			throw;
		}
		catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The archive {0} could not be made.", request.OutputPath);

			status.ReportFailure(text["TombIDE.Shell.Publish.Status.Failed"]);

			throw;
		}

		s_logger.Info("Published {0} to {1}.", session.Name, result.ArchivePath);

		status.Report(text.Format("TombIDE.Shell.Publish.Status.Created", Path.GetFileName(result.ArchivePath)));

		return result;
	}

	/// <summary>
	/// Describes why an archive was not written.
	/// </summary>
	/// <param name="exception">The exception of <see cref="PublishAsync"/>.</param>
	/// <param name="archive">The path of the archive.</param>
	/// <returns>The sentence for the user.</returns>
	public string Describe(Exception exception, string archive) => exception switch
	{
		PublishException { Problem: PublishProblem.NothingToPublish } => text["TombIDE.Shell.Publish.Error.NothingToPublish"],
		PublishException { Problem: PublishProblem.OutputFolderMissing } missing => text.Format("TombIDE.Shell.Publish.Error.FolderMissing", missing.Detail ?? string.Empty),
		PublishException failed => text.Format("TombIDE.Shell.Publish.Error.Write", Path.GetFileName(failed.Detail ?? string.Empty), failed.InnerException?.Message ?? failed.Message),
		_ => text.Format("TombIDE.Shell.Publish.Error.Write", Path.GetFileName(archive), exception.Message)
	};

	/// <summary>
	/// Describes what is wrong with the path of an archive.
	/// </summary>
	/// <param name="check">The result of <see cref="PublishArchivePath.Check"/>.</param>
	/// <returns>The sentence for the user, or an empty text when nothing is.</returns>
	public string Describe(PublishPathCheck check) => check.Problem switch
	{
		PublishPathProblem.None => string.Empty,
		PublishPathProblem.Empty => text["TombIDE.Shell.Publish.Error.PathEmpty"],
		PublishPathProblem.NotZip => text["TombIDE.Shell.Publish.Error.NotZip"],
		PublishPathProblem.FolderMissing => text.Format("TombIDE.Shell.Publish.Error.FolderMissing", check.Folder ?? string.Empty),
		_ => text["TombIDE.Shell.Publish.Error.PathInvalid"]
	};
}

/// <summary>
/// What keeps a project from being published.
/// </summary>
public enum PublishObstacle
{
	/// <summary>Nothing.</summary>
	None,

	/// <summary>The project has no level.</summary>
	NoLevel,

	/// <summary>The project has no file that the engine ships.</summary>
	NothingToPublish,

	/// <summary>The levels of the project are being built.</summary>
	Building
}
