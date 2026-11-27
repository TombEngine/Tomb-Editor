using System.Collections.Generic;

namespace TombIDE.Core.Settings;

/// <summary>
/// The tools of the suite that the sidebar shows until the user changes its shortcuts: where they are, next to the IDE.
/// </summary>
/// <param name="Paths">The full paths of the programs, in the order of the sidebar.</param>
public sealed record SuiteTools(IReadOnlyList<string> Paths)
{
	/// <summary>
	/// Gets the tools that are next to an IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The tools.</returns>
	public static SuiteTools FromProgramDirectory(string programDirectory)
		=> new(SidebarShortcutRules.GetDefaults(programDirectory));
}
