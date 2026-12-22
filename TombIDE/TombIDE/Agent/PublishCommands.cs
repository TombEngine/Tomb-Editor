using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent that make the release archive of a project: what the archive will contain, and the archive itself, by the rules and with the choices of the Publish page (the file and the
/// text of the README).
/// </summary>
/// <remarks>
/// While an archive is written the project is busy, as it is on the page. An archive that is there is replaced only when the command says so, where the page asks the user.
/// </remarks>
internal sealed class PublishCommands(ShellViewModel shell, IPublishService publisher, IShellStatus status, Localizer text) : ICommandContributor
{
	private const string Category = "Publish";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.publish";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectArguments, PublishPlanResult>(AgentCommandIds.GetPublishPlan, CommandKind.Query, GetPlanAsync)
			.WithTitle("Get Publish Plan")
			.WithCategory(Category)
			.WithDescription("Reads what the release archive of a project will contain, as the Publish page lists it before the archive is made: the files at its root, the compiled levels, the size, and the file that is written by default. It writes nothing. Read it before project.publish: a level that was never built is missing in the archive.");

		yield return CommandDescriptor
			.Create<PublishArguments, PublishAnswer>(AgentCommandIds.PublishProject, CommandKind.Action, PublishAsync)
			.WithTitle("Publish Project")
			.WithCategory(Category)
			.WithDescription("Writes the release archive of a project, as Generate Archive of the Publish page does: a .zip file with the engine files that the engine ships, the launcher, and a README.txt when readmeText gives one. The levels are shipped as they were compiled last, so build them first (levels.build), and the script too (project.buildScript). A failed or canceled publish leaves no file and does not touch an archive that was there. It reports its progress.");
	}

	private async Task<PublishPlanResult> GetPlanAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Project project = session.Session.Project;
		string suggested = PublishArchivePath.Suggest(publisher, project);
		PublishPlan plan;

		try
		{
			plan = await publisher.PlanAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PublishException)
		{
			throw new CommandUnavailableException($"The files of the archive could not be listed: {exception.Message}", exception);
		}

		string[] compiled = [.. plan.CompiledLevels(project).Select(static entry => entry.ArchivePath)];
		int levels = project.ListLevels().Count;
		string? problem = levels == 0 ? "The project has no level to publish."
			: !plan.HasEngineFiles ? "The project has no file to publish."
			: AgentProjects.IsBuilding(session) ? "The levels of the project are being built."
			: null;

		PublishEntryInfo[] entries =
		[
			.. plan.Entries
				.GroupBy(static entry => GroupOf(entry.ArchivePath), StringComparer.Ordinal)
				.Select(static group => new PublishEntryInfo(group.Key, group.Count(), group.Sum(static entry => entry.Size)))
		];

		return new PublishPlanResult(
			project.FilePath,
			problem is null,
			problem,
			suggested,
			File.Exists(suggested),
			plan.FileCount,
			compiled.Length,
			levels,
			plan.TotalSize,
			plan.HasLauncher,
			entries,
			compiled);
	}

	private async Task<PublishAnswer> PublishAsync(PublishArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		// As Publish Project of the Level Manager: not while the levels are built, and not for a project without a level.
		AgentProjects.RequireIdle(session);

		if (session.Session.Project.ListLevels().Count == 0)
			throw new CommandUnavailableException($"The project '{session.Name}' has no level to publish. Create or import one first.");

		string archive = string.IsNullOrWhiteSpace(arguments.ArchiveFile)
			? PublishArchivePath.Suggest(publisher, session.Session.Project)
			: AgentProjects.RequireFullPath(arguments.ArchiveFile, "archiveFile");

		RequireValid(PublishArchivePath.Check(archive), archive);

		bool exists = File.Exists(archive);

		if (exists && !arguments.Overwrite)
			throw new CommandUnavailableException($"The archive {archive} exists already. Set overwrite to true to replace it, or name another file.");

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Publish.Title"]);

		// The archive ships files that a page may have kept back for a moment, such as the settings of the splash screen.
		await session.FlushPendingWorkAsync().ConfigureAwait(true);

		status.Report(text.Format("TombIDE.Shell.Publish.Status.Writing", Path.GetFileName(archive)));

		PublishResult result;

		try
		{
			var progress = new Progress<PublishProgress>(step => context.Report(step.Fraction, step.CurrentFile));

			result = await publisher.PublishAsync(() => session.Session.Project, new PublishRequest(archive, arguments.ReadmeText), progress, cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException)
		{
			status.Report(text["TombIDE.Shell.Publish.Status.Canceled"]);

			throw;
		}
		catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "An agent could not publish {0}.", session.Name);

			status.ReportFailure(text["TombIDE.Shell.Publish.Status.Failed"]);

			throw new CommandUnavailableException($"The archive was not written: {exception.InnerException?.Message ?? exception.Message}", exception);
		}

		s_logger.Info("An agent published {0} to {1}.", session.Name, result.ArchivePath);

		status.Report(text.Format("TombIDE.Shell.Publish.Status.Created", Path.GetFileName(result.ArchivePath)));

		return new PublishAnswer(result.ArchivePath, result.FileCount, result.ArchiveSize, PublishRequest.ReadmeSize(arguments.ReadmeText) > 0, exists);
	}

	// "Engine/data/level.dat" is of the group "Engine/data/"; a file at the root or right in the Engine folder is a group of its own.
	private static string GroupOf(string archivePath)
	{
		int first = archivePath.IndexOf('/', StringComparison.Ordinal);
		int second = first < 0 ? -1 : archivePath.IndexOf('/', first + 1);

		return second < 0 ? archivePath : archivePath[..(second + 1)];
	}

	private static void RequireValid(PublishPathCheck check, string archive)
	{
		if (check.IsValid)
			return;

		throw new CommandInvalidArgumentsException(check.Problem switch
		{
			PublishPathProblem.NotZip => $"The archive must be a .zip file, not {archive}.",
			PublishPathProblem.FolderMissing => $"The folder {check.Folder} does not exist.",
			_ => $"The path '{archive}' is not a path of a file."
		});
	}
}
