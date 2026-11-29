using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// The log files and error dumps that an engine writes into its folder, and that the command Delete Logs (plan step 6.8) moves into the recycle bin. Which files count is data of the engine: the
/// names that only the classic engines write are in their records, and every engine has the common rules (<see cref="Standard"/>).
/// </summary>
/// <param name="Files">File names in the engine folder itself (<c>DETECTED CRASH.txt</c>).</param>
/// <param name="Globs">Patterns of file names in the engine folder itself (<c>Last_Crash_*.txt</c>).</param>
/// <param name="RecursiveGlobs">Patterns of file names anywhere below the engine folder (<c>*.log</c>).</param>
/// <param name="Folders">Folders below the engine folder that hold nothing but logs (<c>logs</c>); the folder goes with everything in it.</param>
public sealed record LogLayout(IReadOnlyList<string> Files, IReadOnlyList<string> Globs, IReadOnlyList<string> RecursiveGlobs, IReadOnlyList<string> Folders)
{
	/// <summary>The engine writes no log that the IDE knows.</summary>
	public static readonly LogLayout None = new([], [], [], []);

	/// <summary>What every engine writes: <c>.log</c> files anywhere in its folder, and a <c>logs</c> folder.</summary>
	public static readonly LogLayout Standard = new([], [], ["*.log"], ["logs"]);

	/// <summary>
	/// Makes the layout of an engine that writes more than <see cref="Standard"/>.
	/// </summary>
	/// <param name="files">The extra file names in the engine folder.</param>
	/// <param name="globs">The extra patterns in the engine folder.</param>
	/// <returns>The layout: the standard rules and the extra ones.</returns>
	public static LogLayout StandardWith(IReadOnlyList<string> files, IReadOnlyList<string> globs)
		=> new(files, globs, Standard.RecursiveGlobs, Standard.Folders);
}
