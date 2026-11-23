using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// Tells the IrisScript bindings that files of the script folder changed on disk (plan phase 5, Documents reload, T47f).
/// </summary>
/// <remarks>
/// <para>
/// An IrisScript file can pull other files into the result: the script lists its language files and includes, and a plugin changes the constants.
/// When another program writes one of them, the feature set of each binding that exists reads the project files again, so the tokens of the open
/// documents follow (<see cref="IIrisScriptProjectNotifications"/>), and the project analysis runs again. A binding whose features were never
/// created has nothing to update.
/// </para>
/// </remarks>
internal sealed class IrisScriptFilesListener(LanguageBindingRegistry registry, ILogger<IrisScriptFilesListener> logger) : IProjectFilesListener
{
	/// <inheritdoc/>
	public void OnFilesChanged(IReadOnlyList<string> paths)
	{
		int told = 0;

		foreach (ActiveBinding binding in registry.GetBindings(IrisScriptIds.Language))
		{
			if (!binding.HasFeatures)
				continue;

			TombLib.Scripting.Languages.LanguageFeatures features = binding.GetFeatures().Features;

			(features.DocumentSynchronization as IIrisScriptProjectNotifications)?.NotifyFilesChanged(paths);
			(features.DiagnosticsSource as NgScripterDiagnosticsSource)?.HandleProjectChanged();
			told++;
		}

		if (told > 0)
			logger.LogDebug("{Count} IrisScript binding(s) were told about {Paths} changed file(s).", told, paths.Count);
	}
}
