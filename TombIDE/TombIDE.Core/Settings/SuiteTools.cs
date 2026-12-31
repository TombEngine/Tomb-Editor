using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Settings;

/// <summary>
/// The tools of the suite that the sidebar shows until the user changes its shortcuts: where they are, next to the IDE.
/// </summary>
/// <param name="Paths">The full paths of the programs, in the order of the sidebar.</param>
public sealed record SuiteTools(IReadOnlyList<string> Paths)
{
	/// <summary>
	/// Finds a tool of the suite by the name of its program.
	/// </summary>
	/// <param name="fileName">The name of the program file (<c>TombEditor.exe</c>).</param>
	/// <returns>The full path of the program, or <see langword="null"/> when the suite has none of that name.</returns>
	public string? FindProgram(string fileName)
		=> Paths.FirstOrDefault(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// Gets the tools that are next to an IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The tools.</returns>
	public static SuiteTools FromProgramDirectory(string programDirectory)
		=> new(SidebarShortcutRules.GetDefaults(programDirectory));
}
