using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The choices of the File Explorer of a project, in <c>.tide\state\explorer.json</c> (plan T29, T46).
/// </summary>
/// <param name="Version">The version of the form; a file of another version is read as no state, and the next save replaces it.</param>
/// <param name="ShowAllFiles">Whether the explorer lists the files no language binding owns.</param>
/// <param name="Expanded">The workspace keys of the folders that are open.</param>
internal sealed record ExplorerState(int Version, bool ShowAllFiles, IReadOnlyList<string> Expanded)
{
	/// <summary>The version that this build writes and reads.</summary>
	public const int CurrentVersion = 1;

	/// <summary>The name of the file in <c>state\</c>.</summary>
	public const string FileName = "explorer.json";
}
