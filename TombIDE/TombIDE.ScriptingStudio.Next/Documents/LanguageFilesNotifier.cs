using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells the language bindings of the open editors that project files changed on disk (plan T47f; phase 2 adapters review #3).
/// </summary>
/// <remarks>
/// A ClassicScript binding reads the include graph, the plugin scripts and the constants of its project, and the tokens of its open documents
/// follow them. It cannot see a change that another program makes, so the feature set of the binding (its document synchronization target)
/// implements <see cref="IClassicScriptProjectNotifications"/> and this listener reports the changed paths to it. A binding is told once however many
/// editors show its documents.
/// </remarks>
internal sealed class LanguageFilesNotifier(DocumentSession documents, ILogger<LanguageFilesNotifier> logger) : IProjectFilesListener
{
	/// <inheritdoc/>
	public void OnFilesChanged(IReadOnlyList<string> paths)
	{
		IClassicScriptProjectNotifications[] bindings =
		[
			.. documents.Views
				.Select(static view => view.Features?.DocumentSynchronization)
				.OfType<IClassicScriptProjectNotifications>()
				.Distinct()
		];

		foreach (IClassicScriptProjectNotifications binding in bindings)
			binding.NotifyFilesChanged(paths);

		if (bindings.Length > 0)
			logger.LogDebug("{Count} ClassicScript binding(s) were told about {Paths} changed file(s).", bindings.Length, paths.Count);
	}
}
