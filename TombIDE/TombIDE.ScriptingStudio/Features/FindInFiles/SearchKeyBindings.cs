using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// The default keys of the search over the files: Ctrl+Shift+F and Ctrl+Shift+H, as in Visual Studio Code and Visual Studio.
/// </summary>
internal sealed class SearchKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.SearchFindInFiles, KeyScope.Global, primary.Stroke(KeyCode.F, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.SearchReplaceInFiles, KeyScope.Global, primary.Stroke(KeyCode.H, KeyModifiers.Shift));

		// F4 is also the host key that launches the game; the command is unavailable while the results do not take the key (ResultNavigator.TakesTheResultKeys), and then the key goes on to the host.
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.SearchNextResult, KeyScope.Global, new KeyStroke(KeyCode.F4, KeyModifiers.None));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.SearchPreviousResult, KeyScope.Global, new KeyStroke(KeyCode.F4, KeyModifiers.Shift));
	}
}
