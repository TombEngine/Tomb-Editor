using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.LevelManager;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// The plugin services of a project. What a plugin is made of is data of the engine (<see cref="PluginLayout"/>), so nothing here knows which engine it is.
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
		=> ListAsync(() => project, cancellationToken);

	/// <inheritdoc/>
	public Task<IReadOnlyList<PluginInfo>> ListAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		_ = Require(currentProject());

		return Task.Run(
			() =>
			{
				Project project = currentProject();
				(string pluginsFolder, PluginLayout layout) = Require(project);

				return PluginReader.List(pluginsFolder, project.EngineRoot, layout);
			},
			cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default)
		=> InitializeAsync(() => project, cancellationToken);

	/// <inheritdoc/>
	public Task<PluginMigrationResult> InitializeAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		(string pluginsFolder, PluginLayout layout) = Require(project);

		return _migration.RunAsync(pluginsFolder, project.EngineRoot, layout, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<string> FindLibraryAsync(Project project, PluginSource source, CancellationToken cancellationToken = default)
	{
		(_, PluginLayout layout) = Require(project);

		return Task.Run(() => PluginInstaller.FindLibrary(source, layout), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
		=> InstallAsync(() => project, source, progress, cancellationToken);

	/// <inheritdoc/>
	public async Task<PluginInstallResult> InstallAsync(Func<Project> currentProject, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		(_, PluginLayout layout) = Require(currentProject());
		string staging = Path.Combine(Path.GetTempPath(), "tombide-plugin", Guid.NewGuid().ToString("N"));

		try
		{
			cancellationToken.ThrowIfCancellationRequested();
			progress?.Report(new PluginProgress(PluginStep.Reading, 0.0));

			var copying = progress is null ? null : new ImmediateProgress<double>(fraction => progress.Report(new PluginProgress(PluginStep.Copying, ProgressMath.Scale(0.1, 0.8, fraction))));
			string dllFileName = await _installer.StageAsync(source, layout, staging, copying, cancellationToken).ConfigureAwait(false);

			if (source.ExpectedLibrary is { } expected && !string.Equals(dllFileName, expected, StringComparison.OrdinalIgnoreCase))
				throw new PluginException(PluginProblem.SourceChanged, source.Path, "The source " + source.Path + " has the library " + dllFileName + " and not " + expected + ".");

			// The staging is the long part: the project is asked for again, so that a rename that ran meanwhile (the folder of the plugins moved with it) is followed.
			Project project = currentProject();
			(string pluginsFolder, _) = Require(project);
			string pluginFolder = Path.Combine(pluginsFolder, Path.GetFileNameWithoutExtension(dllFileName));

			// The files are copied into the project as a whole: the token is not looked at from here on, because a half-written plugin folder is worse than a finished install.
			cancellationToken.ThrowIfCancellationRequested();
			progress?.Report(new PluginProgress(PluginStep.Copying, 0.8, CanCancel: false));

			await Task.Run(() => CopyIntoProject(source, staging, pluginFolder)).ConfigureAwait(false);

			progress?.Report(new PluginProgress(PluginStep.Deploying, 0.9, CanCancel: false));

			string? warning = TryDeploy(project, pluginsFolder, layout, out _);
			PluginInfo plugin = PluginReader.Read(pluginFolder, project.EngineRoot, layout)
				?? throw new PluginException(PluginProblem.InstallFailed, pluginFolder, "The plugin folder " + pluginFolder + " has no library after the install.");

			progress?.Report(new PluginProgress(PluginStep.Deploying, 1.0, CanCancel: false));

			return new PluginInstallResult(plugin, new PluginScriptRequest(plugin.ScriptName), warning);
		}
		finally
		{
			FolderOperations.TryDeleteFolder(staging);
		}
	}

	/// <inheritdoc/>
	public Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default)
		=> DeployAsync(() => project, cancellationToken);

	/// <inheritdoc/>
	public Task<PluginDeployResult> DeployAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		_ = Require(currentProject());

		cancellationToken.ThrowIfCancellationRequested();

		return Task.Run(
			() =>
			{
				Project project = currentProject();
				(string pluginsFolder, PluginLayout layout) = Require(project);

				return _deployer.Deploy(pluginsFolder, project.EngineRoot, layout);
			},
			CancellationToken.None);
	}

	/// <inheritdoc/>
	public Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default)
		=> RemoveAsync(() => project, plugin, cancellationToken);

	/// <inheritdoc/>
	public async Task<PluginRemoveResult> RemoveAsync(Func<Project> currentProject, PluginInfo plugin, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		(string pluginsFolder, PluginLayout layout) = Require(project);

		plugin = FindInProject(plugin, pluginsFolder, project.EngineRoot, layout);

		// Only a folder that is inside the plugins folder of the project can be removed: the plugin comes from the user interface, and what it names is moved into the recycle bin.
		if (!FolderPaths.IsSameOrInside(plugin.FolderPath, pluginsFolder) || FolderPaths.IsSameOrInside(pluginsFolder, plugin.FolderPath))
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

	// A plugin that was read before the project folder was moved names a folder that is not there any more. It is the plugin of the same name in the plugins folder as it is now, when that folder
	// has the same library; anything else is left as it is, and the check of the caller refuses a folder that is not inside the plugins folder.
	private static PluginInfo FindInProject(PluginInfo plugin, string pluginsFolder, string engineFolder, PluginLayout layout)
	{
		if (FolderPaths.IsSameOrInside(plugin.FolderPath, pluginsFolder))
			return plugin;

		string name = Path.GetFileName(plugin.FolderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

		if (name.Length == 0 || name is "." or "..")
			return plugin;

		PluginInfo? moved = PluginReader.Read(Path.Combine(pluginsFolder, name), engineFolder, layout);

		return moved is not null && string.Equals(moved.DllFileName, plugin.DllFileName, StringComparison.OrdinalIgnoreCase) ? moved : plugin;
	}

	private static void CopyIntoProject(PluginSource source, string staging, string pluginFolder)
	{
		// A plugin folder that is installed again from itself has nothing to copy.
		if (source.Kind == PluginSourceKind.Folder && FolderPaths.IsSame(pluginFolder, source.Path))
			return;

		bool isNew = !Directory.Exists(pluginFolder);

		try
		{
			PluginInstaller.Merge(staging, pluginFolder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A new plugin that could not be copied whole is not left half-written in the project, where the list, the deploy and the level editor would take it for a plugin. A plugin that
			// was installed before keeps the files that were copied over it: they are files of the newer version, and installing it again finishes the update.
			if (isNew)
				FolderOperations.TryDeleteFolder(pluginFolder, s_logger);

			s_logger.Error(exception, "The plugin files could not be copied to \"" + pluginFolder + "\".");

			// An antivirus that scans a new library is the usual reason for one file to fail, and the user can do something about it.
			if (BlockedFileClassifier.IsBlockedByAnotherProgram(exception))
				throw new PluginException(PluginProblem.FileBlocked, pluginFolder, "A file of the plugin was blocked by another program: " + exception.Message, exception);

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
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The plugins are changed already, so a folder that cannot be read again is a warning too.
			s_logger.Error(exception, "The plugins in \"" + pluginsFolder + "\" could not be deployed.");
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
