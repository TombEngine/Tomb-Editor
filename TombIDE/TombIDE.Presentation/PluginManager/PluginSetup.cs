using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The set-up of the plugins of a project, the same for the Plugin Manager page (when it is first made, and on Refresh) and for the start of a session: the plugins of an older install
/// are taken, and the plugins are deployed (the libraries into the engine folder, the script files into the folder of the plugin mnemonics). What it finds goes to the status bar.
/// </summary>
/// <param name="plugins">Takes, lists and deploys the plugins of a project.</param>
/// <param name="status">The status bar, which the reports go to.</param>
/// <param name="text">The texts.</param>
public sealed class PluginSetup(IPluginService plugins, IShellStatus status, Localizer text)
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly PluginErrorText _errors = new(text);

	/// <summary>
	/// Takes the plugins of an older install into the plugins folder of the project: the old archive of the engine folder and the plugins that ship with the IDE. A migration that cannot be
	/// made is reported and logged, never thrown: the plugins of an older install are a convenience.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now (a rename moves its folders).</param>
	/// <param name="name">The name that the log and the reports call the project.</param>
	/// <returns>A task that ends when the plugins were taken.</returns>
	/// <exception cref="PluginException">The engine has no plugins.</exception>
	public async Task InitializeAsync(Func<Project> currentProject, string name)
		=> ReportTaken(await TakeAsync(currentProject, name));

	// Only the files are touched here: nothing is reported, so this can run on a pool thread, and the status bar is told on the thread of the caller.
	private async Task<TakeOutcome> TakeAsync(Func<Project> currentProject, string name)
	{
		try
		{
			PluginMigrationResult migrated = await plugins.InitializeAsync(currentProject);

			return new TakeOutcome(migrated.FromArchive.Count + migrated.FromIde.Count, null);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			s_logger.Warn(exception, "The plugins of an older install could not be taken for {0}.", name);

			return new TakeOutcome(0, exception.Message);
		}
	}

	private void ReportTaken(TakeOutcome outcome)
	{
		if (outcome.Failure is not null)
			status.ReportFailure(text.Format("TombIDE.Shell.PluginManager.Migration.Failed", outcome.Failure));
		else if (outcome.Count > 0)
			status.Report(text.Format(outcome.Count == 1 ? "TombIDE.Shell.PluginManager.Migration.One" : "TombIDE.Shell.PluginManager.Migration.Many", outcome.Count));
	}

	/// <summary>
	/// Deploys the plugins of the project. A deployment that fails (a library in use, a folder that cannot be written) is logged and described, never thrown: the plugins are in the list either way.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now (a rename moves its folders).</param>
	/// <param name="name">The name that the log calls the project.</param>
	/// <returns>The sentence that says why the plugins were not deployed, or <see langword="null"/> when they were.</returns>
	/// <exception cref="PluginException">The engine has no plugins.</exception>
	public async Task<string?> DeployAsync(Func<Project> currentProject, string name)
	{
		try
		{
			_ = await plugins.DeployAsync(currentProject);

			return null;
		}
		catch (PluginException exception) when (exception.Problem == PluginProblem.DeployFailed)
		{
			s_logger.Warn(exception, "The plugins of {0} could not be deployed.", name);

			return _errors.Describe(exception);
		}
	}

	/// <summary>
	/// Runs the set-up when a project starts: the plugins are taken and deployed, so a plugin that was added or updated outside the IDE is in the engine folder before the game is started. Nothing
	/// here stops the project from opening: a failure is logged and goes to the status bar.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="name">The name that the log and the reports call the project.</param>
	/// <param name="cancellationToken">A token that stops the work before it starts.</param>
	/// <returns>A task that ends when the set-up is done.</returns>
	public async Task RunAtStartAsync(Project project, string name, CancellationToken cancellationToken = default)
	{
		if (!project.Engine.Features.SupportsPlugins)
			return;

		try
		{
			// The work copies files, so it runs on a pool thread, behind the loading view. It only touches files: the status bar is told here, after the await, on the thread of the caller (the status
			// bar is not thread-safe).
			(TakeOutcome taken, string? warning) = await Task.Run(async () => (await TakeAsync(() => project, name), await DeployAsync(() => project, name)), cancellationToken);

			ReportTaken(taken);

			if (warning is not null)
				status.ReportFailure(text.Format("TombIDE.Shell.PluginManager.Refresh.NotDeployed", warning));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// Whatever went wrong, the project opens: the plugins are a convenience that the Plugins page can set up again.
			s_logger.Warn(exception, "The plugins of {0} could not be set up when the project started.", name);

			status.ReportFailure(_errors.Describe(exception));
		}
	}

	private readonly record struct TakeOutcome(int Count, string? Failure);
}
