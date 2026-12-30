using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Concurrent;
using TombIDE.Core.LevelManager;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Remembers which files an import of a level wrote, for the case that it ends early: the files of a level that stays in its place are those of the user, and they keep the game settings that they got.
/// </summary>
/// <remarks>
/// Give it to the import itself. The import reports from another thread, and a report that is passed on through a queue can come after the import has failed.
/// </remarks>
/// <param name="next">Receives every report too, or <see langword="null"/>.</param>
public sealed class WrittenFiles(IProgress<LevelImportProgress>? next = null) : IProgress<LevelImportProgress>
{
	private readonly ConcurrentQueue<string> _files = new();

	/// <inheritdoc/>
	public void Report(LevelImportProgress value)
	{
		if (value is { WasUpdated: true, CurrentFile: { } file })
			_files.Enqueue(file);

		next?.Report(value);
	}

	/// <summary>
	/// Names the files that were changed.
	/// </summary>
	/// <param name="mode">How the level is imported: the copies of the other modes are removed when the import ends early.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The sentence, or <see langword="null"/> when no file of the user was changed.</returns>
	public string? Describe(LevelImportMode mode, Localizer text)
		=> mode != LevelImportMode.KeepInPlace || _files.IsEmpty ? null : text.Format("TombIDE.Shell.Extensions.Levels.LeftChanged", string.Join(", ", _files));
}
