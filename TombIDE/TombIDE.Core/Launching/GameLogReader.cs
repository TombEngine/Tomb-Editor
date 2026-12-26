using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Utilities;

namespace TombIDE.Core.Launching;

/// <summary>
/// Reads the logs that the game of a project writes: the files that <see cref="ILogCleaner"/> finds (the <see cref="Engines.LogLayout"/> of the engine), and the files in the log folders it finds.
/// A log is read while the game has it open, and only its end is read when it is large, so a game that writes a long log does not fill the memory of the IDE.
/// </summary>
/// <param name="logs">Finds the log files and log folders of the engine.</param>
public sealed class GameLogReader(ILogCleaner logs) : IGameLogReader
{
	/// <summary>The most bytes that are read from the end of one log.</summary>
	public const int MaxBytes = 1024 * 1024;

	/// <inheritdoc/>
	public async Task<IReadOnlyList<GameLogFile>> ListAsync(Project project, CancellationToken cancellationToken = default)
	{
		LogItems items = await logs.FindAsync(project, cancellationToken).ConfigureAwait(false);

		return await Task.Run(() => Describe(items, cancellationToken), cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public Task<GameLogText> ReadAsync(GameLogFile file, int maxLines, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 1);

		return Task.Run(() => Read(file, maxLines, cancellationToken), cancellationToken);
	}

	private static List<GameLogFile> Describe(LogItems items, CancellationToken cancellationToken)
	{
		var files = new List<GameLogFile>();

		foreach (string path in items.Files.Concat(items.Folders.SelectMany(static folder => FolderReader.GetOwnFiles(folder, "*", includeSubfolders: true))).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			cancellationToken.ThrowIfCancellationRequested();

			try
			{
				var info = new FileInfo(path);

				if (info.Exists)
					files.Add(new GameLogFile(info.FullName, info.Length, info.LastWriteTimeUtc));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// A log that the game removes or locks meanwhile is not listed.
			}
		}

		// The log that was written last comes first: it is the one of the last run of the game.
		return [.. files.OrderByDescending(static file => file.LastWriteUtc).ThenBy(static file => file.Path, StringComparer.OrdinalIgnoreCase)];
	}

	private static GameLogText Read(GameLogFile file, int maxLines, CancellationToken cancellationToken)
	{
		// The game keeps its log open while it runs and may delete it when it starts again, so the file is shared every way.
		using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

		bool cut = stream.Length > MaxBytes;

		if (cut)
			stream.Seek(-MaxBytes, SeekOrigin.End);

		using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
		var lines = new Queue<string>();
		bool dropped = false;

		// A read that starts inside the file starts inside a line: that part of a line is left out.
		if (cut)
			_ = reader.ReadLine();

		while (reader.ReadLine() is { } line)
		{
			cancellationToken.ThrowIfCancellationRequested();

			lines.Enqueue(line);

			if (lines.Count <= maxLines)
				continue;

			_ = lines.Dequeue();
			dropped = true;
		}

		return new GameLogText(file, [.. lines], IsTruncated: cut || dropped);
	}
}
