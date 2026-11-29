using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TombIDE.Core.Engines;
using TombLib.Scripting.Building;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// Deploys the plugins of a project: the library of every plugin is copied into the engine folder, where the game finds it, and the script files of every plugin are copied into the folder of
/// the plugin mnemonics of the IDE, where the Scripting Studio reads them. The mnemonics folder belongs to the IDE and is shared by all the projects: the script files of the plugins that are not
/// in this project are removed from it first (the legacy behaviour; the studio reads one set of plugin mnemonics).
/// </summary>
internal sealed class PluginDeployer
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly PluginServiceOptions _options;

	public PluginDeployer(PluginServiceOptions options)
		=> _options = options;

	/// <summary>
	/// Deploys the plugins.
	/// </summary>
	/// <param name="pluginsFolder">The plugins folder of the project.</param>
	/// <param name="engineFolder">The engine folder.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <returns>What was deployed.</returns>
	/// <exception cref="PluginException">A library or a script file cannot be copied.</exception>
	public PluginDeployResult Deploy(string pluginsFolder, string engineFolder, PluginLayout layout)
		=> new(DeployLibraries(pluginsFolder, engineFolder, layout), SyncScripts(pluginsFolder, layout));

	private static IReadOnlyList<string> DeployLibraries(string pluginsFolder, string engineFolder, PluginLayout layout)
	{
		var deployed = new List<string>();

		if (!Directory.Exists(pluginsFolder))
			return deployed;

		foreach (string library in FolderReader.GetFiles(pluginsFolder, layout.DllPattern, includeSubfolders: true))
		{
			string target = Path.Combine(engineFolder, Path.GetFileName(library));

			try
			{
				if (!PluginReader.IsDeployed(library, engineFolder))
					File.Copy(library, target, overwrite: true);

				deployed.Add(Path.GetFileName(library));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Error(exception, "The plugin library \"" + library + "\" could not be copied to \"" + target + "\".");

				throw new PluginException(PluginProblem.DeployFailed, target, "The library " + Path.GetFileName(library) + " cannot be copied into the engine folder: " + exception.Message, exception);
			}
		}

		return deployed;
	}

	private IReadOnlyList<string> SyncScripts(string pluginsFolder, PluginLayout layout)
	{
		var synced = new List<string>();
		string mnemonics = _options.MnemonicsDirectory;

		// An IDE without the folder of the plugin mnemonics (no scripting tools) has nothing to synchronize.
		if (!Directory.Exists(mnemonics))
			return synced;

		// The folder is the folder of NG Center: a build (of any project, in this process or another) stages its own plugin scripts there and reads them while it runs, so the scripts are
		// changed only between two builds.
		using IDisposable turn = NgCenterGate.Enter(mnemonics, CancellationToken.None);

		try
		{
			foreach (string file in Directory.GetFiles(mnemonics, layout.ScriptPattern, SearchOption.TopDirectoryOnly))
				File.Delete(file);

			if (!Directory.Exists(pluginsFolder))
				return synced;

			foreach (string script in FolderReader.GetFiles(pluginsFolder, layout.ScriptPattern, includeSubfolders: true))
			{
				File.Copy(script, Path.Combine(mnemonics, Path.GetFileName(script)), overwrite: true);
				synced.Add(Path.GetFileName(script));
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Error(exception, "The plugin script files could not be synchronized with \"" + mnemonics + "\".");

			throw new PluginException(PluginProblem.DeployFailed, mnemonics, "The script files of the plugins cannot be copied to the folder of the plugin mnemonics: " + exception.Message, exception);
		}

		return [.. synced.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
	}
}
