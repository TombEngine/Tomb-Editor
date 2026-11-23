using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// Tells the ClassicScript bindings that files of the script folder changed on disk (plan phase 5, Documents reload, T47f).
/// </summary>
/// <remarks>
/// <para>
/// A ClassicScript file can pull other files into the result: the script lists its language files and includes, and a plugin changes the constants.
/// When another program writes one of them, the feature set of each binding that exists reads the project files again, so the tokens of the open
/// documents follow (<see cref="IClassicScriptProjectNotifications"/>), and the project analysis runs again. A binding whose features were never
/// created has nothing to update.
/// </para>
/// </remarks>
internal sealed class ClassicScriptFilesListener(LanguageBindingRegistry registry, ILogger<ClassicScriptFilesListener> logger) : IProjectFilesListener
{
	/// <inheritdoc/>
	public void OnFilesChanged(IReadOnlyList<string> paths)
	{
		int told = 0;

		foreach (ActiveBinding binding in registry.GetBindings(ClassicScriptIds.Language))
		{
			if (!binding.HasFeatures)
				continue;

			TombLib.Scripting.Languages.LanguageFeatures features = binding.GetFeatures().Features;

			(features.DocumentSynchronization as IClassicScriptProjectNotifications)?.NotifyFilesChanged(paths);
			(features.DiagnosticsSource as NgScripterDiagnosticsSource)?.HandleProjectChanged();
			told++;
		}

		if (told > 0)
			logger.LogDebug("{Count} ClassicScript binding(s) were told about {Paths} changed file(s).", told, paths.Count);
	}
}
