using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// The default keys of the Build command: Ctrl+Shift+B (VS Code, Visual Studio) and F7 (Visual Studio). F9 of the classic TombIDE is the breakpoint of both (key audit, phase 8);
/// the preset of the classic keys gives it back.
/// </summary>
internal sealed class BuildKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.BuildRun, KeyScope.Global, primary.Stroke(KeyCode.B, KeyModifiers.Shift), new KeyStroke(KeyCode.F7, KeyModifiers.None));
	}
}
