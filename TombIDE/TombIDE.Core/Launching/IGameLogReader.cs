using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// Reads the logs that the game of a project writes into its engine folder.
/// </summary>
public interface IGameLogReader
{
	/// <summary>
	/// Lists the logs of a project: the log files and the files of the log folders of its engine, the one that was written last first.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>The logs; empty when the engine folder has none.</returns>
	Task<IReadOnlyList<GameLogFile>> ListAsync(Project project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the end of a log. The file may be open in the game.
	/// </summary>
	/// <param name="file">The log, as <see cref="ListAsync"/> gave it.</param>
	/// <param name="maxLines">The most lines to return, from the end of the file; at least 1.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The last lines.</returns>
	/// <exception cref="IOException">The file cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
	Task<GameLogText> ReadAsync(GameLogFile file, int maxLines, CancellationToken cancellationToken = default);
}

/// <summary>
/// A log of the game.
/// </summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Length">The size of the file in bytes.</param>
/// <param name="LastWriteUtc">When the file was written last, in UTC.</param>
public sealed record GameLogFile(string Path, long Length, DateTime LastWriteUtc);

/// <summary>
/// The end of a log of the game.
/// </summary>
/// <param name="File">The log.</param>
/// <param name="Lines">The last lines of the file, in order.</param>
/// <param name="IsTruncated">Whether the file has lines before <paramref name="Lines"/> that were left out.</param>
public sealed record GameLogText(GameLogFile File, IReadOnlyList<string> Lines, bool IsTruncated);
