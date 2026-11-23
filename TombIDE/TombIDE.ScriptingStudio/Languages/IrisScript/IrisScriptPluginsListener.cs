using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombLib.Scripting;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// Follows the plugins of a TRNG project when ProjectMaster reports that they changed (plan T27, phase 9): the plugin mnemonics of the Script Catalog, the highlighting of the open
/// scripts and the diagnostics of the compiler. It replaces <c>ScriptEditor_ReloadSyntaxHighlighting</c> of the old studio, which refreshed the plugin mnemonics and the
/// highlighting.
/// </summary>
/// <remarks>
/// The files of a plugin are in the plugins folder of the project, which is no part of the watched script folder, so the file watcher never reports them: the plugin manager of
/// ProjectMaster installs, updates and removes a plugin, and tells the studio. The bindings read the plugin scripts again as they do for a file that changed on disk
/// (<see cref="IrisScriptFilesListener"/>), and the Script Catalog reads its categories again when it was loaded (the first open of the pane loads it, with the plugins of that time).
/// </remarks>
internal sealed class IrisScriptPluginsListener(ScriptWorkspace workspace, IrisScriptFilesListener files, IServiceProvider services, ILogger<IrisScriptPluginsListener> logger) : IStudioPluginsListener
{
	/// <inheritdoc/>
	public async Task OnPluginsChangedAsync(CancellationToken cancellationToken)
	{
		// The bindings re-read the environment for any non-empty list, so a removed plugin (no script left) is reported through its folder.
		files.OnFilesChanged(GetPluginPaths());

		// Resolved here and not in the constructor: the router of the requests is created for every project, and the catalog only matters once it was opened.
		var catalog = services.GetRequiredService<ScriptCatalogViewModel>();

		if (catalog.IsLoaded)
			await catalog.RefreshAsync().ConfigureAwait(true);
		else
			logger.LogDebug("The Script Catalog is not loaded, so it reads the plugins when it opens.");
	}

	private List<string> GetPluginPaths()
	{
		if (workspace.PluginsFolder is not { Length: > 0 } folder || !Directory.Exists(folder))
			return [];

		List<string> scripts = [.. Directory.EnumerateFiles(folder, "*.script", SearchOption.AllDirectories)];

		return scripts.Count > 0 ? scripts : [folder];
	}
}
