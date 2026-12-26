using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.PluginManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the plugins of a project (an engine with plugins, such as TRNG): list them, install one from a zip file or a folder, and remove one.
/// </summary>
/// <remarks>
/// They do what the Plugin Manager does, through the same service: an install is staged first, so a source that is no plugin changes nothing; the plugin gets its <c>Plugin=</c> entry and string in the
/// scripts; a removed plugin goes into the recycle bin, and its entries in the scripts stay. The list of the Plugin Manager is read again after a change.
/// </remarks>
internal sealed class PluginCommands(ShellViewModel shell, IPluginService plugins, Localizer text) : ICommandContributor
{
	private const string Category = "Plugins";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.plugins";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectArguments, PluginListResult>(AgentCommandIds.ListPlugins, CommandKind.Query, ListAsync)
			.WithTitle("List Plugins")
			.WithCategory(Category)
			.WithDescription("Lists the plugins of a project whose engine has plugins (projects.listTemplates and project.get tell): the name, the name that the scripts use, the library, the folder, and whether the engine folder has this version of the library (deployed).");

		yield return CommandDescriptor
			.Create<InstallPluginArguments, PluginChangeResult>(AgentCommandIds.InstallPlugin, CommandKind.Action, InstallAsync)
			.WithTitle("Install Plugin")
			.WithCategory(Category)
			.WithDescription("Installs a plugin from a zip file or a folder, as the Plugin Manager does: the source is checked first (a source that is no plugin changes nothing), the files go into the plugins folder (over an older version of the same plugin), the library is deployed into the engine folder, and the plugin gets its Plugin= entry and its string in the scripts.");

		yield return CommandDescriptor
			.Create<UninstallPluginArguments, PluginChangeResult>(AgentCommandIds.UninstallPlugin, CommandKind.Action, UninstallAsync)
			.WithTitle("Uninstall Plugin")
			.WithCategory(Category)
			.WithDescription("Removes a plugin from a project, as Remove Plugin from Project does: its library in the engine folder and its folder go into the recycle bin, and the other plugins are deployed again. Its entries in the scripts stay; remove them in the script.");
	}

	private static PluginEntry Describe(PluginInfo plugin)
		=> new(plugin.Name, plugin.ScriptName, plugin.DllFileName, plugin.FolderPath, plugin.IsDeployed, plugin.Description);

	private ProjectSessionViewModel FindWithPlugins(string? project)
	{
		ProjectSessionViewModel session = AgentProjects.Find(shell, project);

		return session.Session.Project.PluginsDirectory is null
			? throw new CommandUnavailableException($"The engine of '{session.Name}' ({session.EngineName}) has no plugins.")
			: session;
	}

	private async Task<PluginListResult> ListAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = FindWithPlugins(arguments.Project);

		return await ReadAsync(session, cancellationToken).ConfigureAwait(true);
	}

	private async Task<PluginListResult> ReadAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		IReadOnlyList<PluginInfo> list = await plugins.ListAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

		return new PluginListResult(session.Session.Project.PluginsDirectory ?? string.Empty, [.. list.Select(Describe)]);
	}

	private async Task<PluginChangeResult> InstallAsync(InstallPluginArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = FindWithPlugins(arguments.Project);

		await AgentProjects.WhenStartedAsync(session, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Plugins.Title"]);

		string path = AgentProjects.RequireFullPath(arguments.Source, "source");
		PluginSource source = Directory.Exists(path)
			? new PluginSource(path, PluginSourceKind.Folder)
			: File.Exists(path) ? new PluginSource(path, PluginSourceKind.Archive) : throw new CommandInvalidArgumentsException($"'{path}' is neither a zip file nor a folder.");

		PluginInstallResult result;

		try
		{
			var progress = new Progress<PluginProgress>(step => context.Report(step.Fraction, step.Step.ToString()));

			result = await plugins.InstallAsync(() => session.Session.Project, source, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (PluginException exception)
		{
			throw new CommandUnavailableException($"The plugin was not installed ({exception.Problem}): {exception.Message}", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The plugin was not installed: {exception.Message}", exception);
		}

		// The project is changed: a cancellation that comes now neither leaves the scripts out nor hides the answer.
		s_logger.Info("An agent installed the plugin {0} into {1}.", result.Plugin.Name, session.Name);

		string? scriptProblem = null;

		// The plugin is named in the script and has its string, as the Plugin Manager asks for both; the studio then reads the plugin mnemonics again.
		if (session.Studio is null)
		{
			scriptProblem = "The project has no Scripting Studio, so the scripts were not changed.";
		}
		else
		{
			try
			{
				await session.ScriptRequests.AddPluginAsync(result.Script, CancellationToken.None).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				s_logger.Warn(exception, "The scripts of {0} did not take the plugin {1} of an agent.", session.Name, result.Plugin.Name);

				scriptProblem = "The scripts were not changed: " + exception.Message;
			}
		}

		await FollowAsync(session, result.Plugin.FolderPath, CancellationToken.None).ConfigureAwait(true);

		return new PluginChangeResult(Describe(result.Plugin), result.DeployWarning, scriptProblem, await ReadAsync(session, CancellationToken.None).ConfigureAwait(true));
	}

	private async Task<PluginChangeResult> UninstallAsync(UninstallPluginArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = FindWithPlugins(arguments.Project);

		await AgentProjects.WhenStartedAsync(session, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Plugins.Title"]);

		if (string.IsNullOrWhiteSpace(arguments.Plugin))
			throw new CommandInvalidArgumentsException("The argument plugin is empty.");

		string wanted = arguments.Plugin.Trim();
		IReadOnlyList<PluginInfo> list = await plugins.ListAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);
		PluginInfo plugin = list.FirstOrDefault(candidate => Matches(candidate, wanted))
			?? throw new CommandInvalidArgumentsException($"The project '{session.Name}' has no plugin '{wanted}'. plugins.list lists its plugins.");

		PluginRemoveResult removed;

		try
		{
			removed = await plugins.RemoveAsync(() => session.Session.Project, plugin, cancellationToken).ConfigureAwait(true);
		}
		catch (PluginException exception)
		{
			throw new CommandUnavailableException($"The plugin was not removed ({exception.Problem}): {exception.Message}", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The plugin was not removed: {exception.Message}", exception);
		}

		// The project is changed: a cancellation that comes now does not hide the answer.
		s_logger.Info("An agent removed the plugin {0} from {1}.", removed.RemovedName, session.Name);

		await FollowAsync(session, select: null, CancellationToken.None).ConfigureAwait(true);

		return new PluginChangeResult(Describe(plugin), removed.DeployWarning, ScriptProblem: null, await ReadAsync(session, CancellationToken.None).ConfigureAwait(true));
	}

	private static bool Matches(PluginInfo plugin, string wanted)
		=> string.Equals(plugin.Name, wanted, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(plugin.ScriptName, wanted, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(plugin.DllFileName, wanted, StringComparison.OrdinalIgnoreCase)
			|| (Path.IsPathFullyQualified(wanted) && FolderPaths.IsSame(plugin.FolderPath, wanted));

	// The studio reads the plugin mnemonics again and the Plugin Manager its list, as after a change of the user; neither keeps the change from being made.
	private static async Task FollowAsync(ProjectSessionViewModel session, string? select, CancellationToken cancellationToken)
	{
		try
		{
			await session.ScriptRequests.PluginsChangedAsync(cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio of {0} could not follow a change of the plugins of an agent.", session.Name);
		}

		if (session.GetPage(ShellPageIds.Plugins) is PluginManagerPageViewModel page)
			await page.List.ReloadAsync(select).ConfigureAwait(true);
	}
}
