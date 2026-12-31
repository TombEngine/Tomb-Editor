using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// The plugins of a project: the list with the display names, installing from a zip file or a folder, deploying to the engine and to the folder of the plugin mnemonics,
/// removing, and taking the plugins of an older install. Only engines that have plugins (<see cref="Engines.EngineFeatures.Plugins"/>) can use it; every other call throws a
/// <see cref="PluginException"/> with <see cref="PluginProblem.NotSupported"/>.
/// </summary>
/// <remarks>
/// Each operation has a second form that takes a function for the project as it is now. A page lives for minutes and the project can be renamed (and its folder moved) meanwhile, so the page gives
/// the project of its session and the service asks for it again when the files are about to be written (the install after it staged the source, the others when they start).
/// </remarks>
public interface IPluginService
{
	/// <summary>
	/// Lists the plugins of a project, in alphabetical order of their names.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The plugins; empty when the plugins folder is not there.</returns>
	/// <exception cref="PluginException">The engine of the project has no plugins.</exception>
	Task<IReadOnlyList<PluginInfo>> ListAsync(Project project, CancellationToken cancellationToken = default);

	/// <inheritdoc cref="ListAsync(Project, CancellationToken)"/>
	/// <param name="currentProject">Gives the project as it is now.</param>
	Task<IReadOnlyList<PluginInfo>> ListAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Makes the plugins folder of a project and, when it has no file in it, fills it with the plugins of an older install (the PARC migration). Run it when the Plugin Manager is
	/// opened. A project whose plugins folder has files is left alone.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the migration between two plugins.</param>
	/// <returns>The plugins that were taken.</returns>
	Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default);

	/// <inheritdoc cref="InitializeAsync(Project, CancellationToken)"/>
	/// <param name="currentProject">Gives the project as it is now.</param>
	Task<PluginMigrationResult> InitializeAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Finds the library of the plugin that a source has, as <see cref="InstallAsync(Project, PluginSource, IProgress{PluginProgress}, CancellationToken)"/> does before it copies anything. The project is not changed.
	/// </summary>
	/// <param name="project">The project that would get the plugin.</param>
	/// <param name="source">The zip file or the folder.</param>
	/// <param name="cancellationToken">A token that cancels the search before it starts.</param>
	/// <returns>The file name of the library. An install names the folder of the plugin after it.</returns>
	/// <exception cref="PluginException">The engine of the project has no plugins, or the source is not a plugin.</exception>
	Task<string> FindLibraryAsync(Project project, PluginSource source, CancellationToken cancellationToken = default);

	/// <summary>
	/// Installs a plugin and deploys the plugins. The source is staged first, so that a source that is not a plugin and a canceled install change nothing; the files then go into a folder
	/// of the plugins folder that is named after the library, over the files that are there (installing a plugin again updates it).
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="source">The zip file or the folder.</param>
	/// <param name="progress">Receives the progress.</param>
	/// <param name="cancellationToken">A token that cancels the install before the files are copied into the project; nothing is changed then.</param>
	/// <returns>The plugin, the request to add it to the scripts, and a warning when it could not be deployed.</returns>
	/// <exception cref="PluginException">The source is not a plugin or not the expected one (<see cref="PluginSource.ExpectedLibrary"/>), or its files cannot be written.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled before the files were copied into the project.</exception>
	Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default);

	/// <inheritdoc cref="InstallAsync(Project, PluginSource, IProgress{PluginProgress}, CancellationToken)"/>
	/// <param name="currentProject">Gives the project as it is now; it is asked again after the source was staged, which is where the install takes longest, so that a rename of the project that runs meanwhile is followed.</param>
	Task<PluginInstallResult> InstallAsync(Func<Project> currentProject, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Deploys the plugins: the libraries into the engine folder, and the script files into the folder of the plugin mnemonics. It is what Refresh Plugin List does, and what a plugin that
	/// is not deployed yet needs.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the deployment before it starts.</param>
	/// <returns>What was deployed. The Scripting Studio is to read the plugin mnemonics again when the result has script files, or when any plugin was removed.</returns>
	/// <exception cref="PluginException">A library or a script file cannot be copied.</exception>
	Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default);

	/// <inheritdoc cref="DeployAsync(Project, CancellationToken)"/>
	/// <param name="currentProject">Gives the project as it is now.</param>
	Task<PluginDeployResult> DeployAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a plugin from the project: its library in the engine folder and its folder go into the recycle bin, and the plugins that are left are deployed again, which removes the
	/// script files of the plugin from the folder of the plugin mnemonics. The entries that the plugin has in the scripts are not removed.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="plugin">The plugin, as the list gave it.</param>
	/// <param name="cancellationToken">A token that cancels the removal before it starts.</param>
	/// <returns>What was removed, and what deploying the rest did.</returns>
	/// <exception cref="PluginException">The folder is not a plugin folder of the project, or a file of the plugin is in use.</exception>
	Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default);

	/// <inheritdoc cref="RemoveAsync(Project, PluginInfo, CancellationToken)"/>
	/// <param name="currentProject">Gives the project as it is now. A plugin that the list read before the project folder was moved is found again in the plugins folder of the project as it is now, by the name of its folder
	/// and its library.</param>
	Task<PluginRemoveResult> RemoveAsync(Func<Project> currentProject, PluginInfo plugin, CancellationToken cancellationToken = default);
}
