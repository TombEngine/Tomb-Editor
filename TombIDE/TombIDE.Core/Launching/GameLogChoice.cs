using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Launching;

/// <summary>
/// Chooses the log that a person opens to see why the game failed: the text log that the game wrote last. The logs of an engine also hold crash dumps (<c>Last_Crash_*.mem</c>,
/// <c>db_patches_crash.bin</c>) and lists (<c>LastExtraction.lst</c>) that a text editor does not show, so only <c>.log</c> and <c>.txt</c> files count.
/// </summary>
public static class GameLogChoice
{
	private static readonly string[] s_textExtensions = [".log", ".txt"];

	/// <summary>
	/// Finds the text log that the game wrote last.
	/// </summary>
	/// <param name="logs">The logs as <see cref="IGameLogReader.ListAsync"/> lists them: the one that was written last first.</param>
	/// <returns>The first text log of the list, or <see langword="null"/> when the list has none.</returns>
	public static GameLogFile? FindNewestText(IEnumerable<GameLogFile> logs)
		=> logs.FirstOrDefault(static log => IsText(log.Path));

	private static bool IsText(string path)
		=> s_textExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
