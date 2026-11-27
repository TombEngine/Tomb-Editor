using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// The plugin services of a project (plan step 3.7). What a plugin is made of is data of the engine (<see cref="PluginLayout"/>), so nothing here knows which engine it is.
/// </summary>
public sealed class PluginService : IPluginService
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IFolderRecycler _recycler;
	private readonly PluginInstaller _installer;
	private readonly PluginDeployer _deployer;
	private readonly PluginMigration _migration;

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="extractor">Extracts the archives.</param>
	/// <param name="recycler">Moves files and folders into the recycle bin.</param>
	/// <param name="options">The folders of the IDE that the plugins use.</param>
	public PluginService(IArchiveExtractor extractor, IFolderRecycler recycler, PluginServiceOptions options)
	{
		_recycler = recycler;
		_installer = new PluginInstaller(extractor);
		_deployer = new PluginDeployer(options);
		_migration = new PluginMigration(extractor, options);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<PluginInfo>> ListAsync(Project project, CancellationToken cancellationToken = default)
	{
		(string pluginsFolder, PluginLayout layout) = Require(project);

		return Task.Run(() => PluginReader.List(pluginsFolder, project.EngineRoot, layout), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default)
	{
		(string pluginsFolder, PluginLayout layout) = Require(project);

		return _migration.RunAsync(pluginsFolder, project.EngineRoot, layout, cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		(string pluginsFolder, PluginLayout layout) = Require(project);
		string staging = Path.Combine(Path.GetTempPath(), "tombide-plugin", Guid.NewGuid().ToString("N"));

		try
		{
			cancellationToken.ThrowIfCancellationRequested();
			progress?.Report(new PluginProgress(PluginStep.Reading, 0.0));

			var copying = progress is null ? null : new ImmediateProgress<double>(fraction => progress.Report(new PluginProgress(PluginStep.Copying, ProgressMath.Scale(0.1, 0.8, fraction))));
			string dllFileName = await _installer.StageAsync(source, layout, staging, copying, cancellationToken).ConfigureAwait(false);
			string pluginFolder = Path.Combine(pluginsFolder, Path.GetFileNameWithoutExtension(dllFileName));

			// The files are copied into the project as a whole: the token is not looked at from here on, because a half-written plugin folder is worse than a finished install.
			cancellationToken.ThrowIfCancellationRequested();
			progress?.Report(new PluginProgress(PluginStep.Copying, 0.8));

			await Task.Run(() => CopyIntoProject(source, staging, pluginFolder)).ConfigureAwait(false);

			progress?.Report(new PluginProgress(PluginStep.Deploying, 0.9));

			string? warning = TryDeploy(project, pluginsFolder, layout, out _);
			PluginInfo plugin = PluginReader.Read(pluginFolder, project.EngineRoot, layout)
				?? throw new PluginException(PluginProblem.InstallFailed, pluginFolder, "The plugin folder " + pluginFolder + " has no library after the install.");

			progress?.Report(new PluginProgress(PluginStep.Deploying, 1.0));

			return new PluginInstallResult(plugin, new PluginScriptRequest(plugin.ScriptName), warning);
		}
		finally
		{
			FolderOperations.TryDeleteFolder(staging);
		}
	}

	/// <inheritdoc/>
	public Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default)
	{
		(string pluginsFolder, PluginLayout layout) = Require(project);

		cancellationToken.ThrowIfCancellationRequested();

		return Task.Run(() => _deployer.Deploy(pluginsFolder, project.EngineRoot, layout), CancellationToken.None);
	}

	/// <inheritdoc/>
	public async Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default)
	{
		(string pluginsFolder, PluginLayout layout) = Require(project);

		// Only a folder that is inside the plugins folder of the project can be removed: the plugin comes from the user interface, and what it names is moved into the recycle bin.
		if (!ConfinedPath.IsTargetOrInside(plugin.FolderPath, pluginsFolder) || ConfinedPath.IsTargetOrInside(pluginsFolder, plugin.FolderPath))
			throw new PluginException(PluginProblem.RemoveFailed, plugin.FolderPath, "The folder " + plugin.FolderPath + " is not a plugin folder of the project.");

		cancellationToken.ThrowIfCancellationRequested();

		await Task.Run(() => MoveToRecycleBin(project, plugin, layout)).ConfigureAwait(false);

		string? warning = TryDeploy(project, pluginsFolder, layout, out PluginDeployResult? deployed);

		return new PluginRemoveResult(plugin.Name, deployed, warning);
	}

	private (string PluginsFolder, PluginLayout Layout) Require(Project project)
	{
		if (project.Engine.Features.Plugins is not { } layout || project.PluginsDirectory is not { } pluginsFolder)
			throw new PluginException(PluginProblem.NotSupported, null, "The engine " + project.Engine.DisplayName + " has no plugins.");

		return (pluginsFolder, layout);
	}

	private static void CopyIntoProject(PluginSource source, string staging, string pluginFolder)
	{
		try
		{
			// A plugin folder that is installed again from itself has nothing to copy.
			if (source.Kind == PluginSourceKind.Folder && ConfinedPath.IsTargetOrInside(pluginFolder, Path.GetFullPath(source.Path)) && ConfinedPath.IsTargetOrInside(Path.GetFullPath(source.Path), pluginFolder))
				return;

			PluginInstaller.Merge(staging, pluginFolder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Error(exception, "The plugin files could not be copied to \"" + pluginFolder + "\".");

			throw new PluginException(PluginProblem.InstallFailed, pluginFolder, "The files of the plugin cannot be written into " + pluginFolder + ": " + exception.Message, exception);
		}
	}

	private string? TryDeploy(Project project, string pluginsFolder, PluginLayout layout, out PluginDeployResult? result)
	{
		try
		{
			result = _deployer.Deploy(pluginsFolder, project.EngineRoot, layout);

			return null;
		}
		catch (PluginException exception) when (exception.Problem == PluginProblem.DeployFailed)
		{
			result = null;

			return exception.Message;
		}
	}

	// The library that leaves the engine folder is the one of the plugin folder as it is on disk, not the path that the caller holds: a stale or wrong record must not name another
	// file of the engine (the engine executable) for the recycle bin.
	private void MoveToRecycleBin(Project project, PluginInfo plugin, PluginLayout layout)
	{
		string? library = PluginReader.Read(plugin.FolderPath, project.EngineRoot, layout)?.DllFileName;
		string? deployedLibrary = library is null ? null : Path.Combine(project.EngineRoot, library);

		try
		{
			if (deployedLibrary is not null && File.Exists(deployedLibrary))
				_recycler.RecycleFile(deployedLibrary);

			if (Directory.Exists(plugin.FolderPath))
				_recycler.Recycle(plugin.FolderPath);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException)
		{
			s_logger.Error(exception, "The plugin " + plugin.Name + " could not be moved into the recycle bin.");

			throw new PluginException(PluginProblem.RemoveFailed, plugin.FolderPath, "The plugin " + plugin.Name + " cannot be removed: " + exception.Message, exception);
		}
	}
}
