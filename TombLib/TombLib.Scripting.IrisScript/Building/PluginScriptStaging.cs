using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.IO;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Puts the plugin scripts of one project where NG Center reads them. NG Center finds the <c>plugin_*.script</c> files next to itself, in the folder of the IDE that is
/// shared by every project (<c>TIDE\NGC</c>), so what a build sees there must be the plugins of the project that is built: the scripts of the plugins of another project, which an install
/// or a deploy of that project left there, are removed first. The plugin manager still copies the scripts there when it deploys (as the "Refresh Plugin List" action of earlier TombIDE releases did); a build never
/// depends on it.
/// </summary>
internal static class PluginScriptStaging
{
	private const string Pattern = "plugin_*.script";

	/// <summary>
	/// Makes the plugin scripts in the folder of NG Center the ones of a project.
	/// </summary>
	/// <param name="pluginsFolder">The plugins folder of the project, or <see langword="null"/> for a project without plugins (its build sees no plugin script).</param>
	/// <param name="ngCenterFolder">The folder of NG Center.</param>
	/// <param name="logger">The logger.</param>
	/// <returns>The file names of the plugin scripts that the build sees.</returns>
	/// <exception cref="IOException">A script cannot be removed or copied.</exception>
	public static IReadOnlyList<string> Stage(string? pluginsFolder, string ngCenterFolder, ILogger logger)
	{
		if (!Directory.Exists(ngCenterFolder))
			return [];

		foreach (string stale in Directory.EnumerateFiles(ngCenterFolder, Pattern, SearchOption.TopDirectoryOnly))
			File.Delete(stale);

		var staged = new List<string>();

		if (pluginsFolder is null || !Directory.Exists(pluginsFolder))
			return staged;

		foreach (string script in Directory.EnumerateFiles(pluginsFolder, Pattern, SearchOption.AllDirectories))
		{
			string name = Path.GetFileName(script);

			File.Copy(script, Path.Combine(ngCenterFolder, name), overwrite: true);
			staged.Add(name);
		}

		logger.LogDebug("Staged {Count} plugin scripts of {Folder} for NG Center.", staged.Count, pluginsFolder);

		return staged;
	}
}
