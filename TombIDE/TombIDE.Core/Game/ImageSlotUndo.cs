using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// Takes a change of a slot back (plan step 8.2b, decision Q3: Use Blank, Reset to Default, Remove Picture and Restore Defaults act at once and offer Undo while the page is open). It holds
/// what the files were before the change, in memory, and the change of the script that is the opposite of the one that was made. The paths are relative to the project folder, so an undo
/// after a rename of the project goes to the files where they are now.
/// </summary>
public sealed class ImageSlotUndo
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly AtomicFileWriter s_writer = new();

	private readonly List<FileState> _files = [];
	private readonly List<ScriptState> _scripts = [];
	private bool _isDone;

	internal ImageSlotUndo()
	{ }

	/// <summary>Whether the change was taken back already.</summary>
	public bool IsDone => _isDone;

	/// <summary>
	/// Takes the change back: the script is changed back first, and then the files are put as they were (a file that the change made is removed).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now, so that a rename of the project since the change is followed.</param>
	/// <param name="scripts">Changes the name in the script.</param>
	/// <param name="cancellationToken">A token that cancels the undo before it starts.</param>
	/// <returns>A task that is complete when the change is taken back.</returns>
	/// <exception cref="ImageSlotException">The script has changes that are not saved, so nothing is done; or it does not have the name that the change gave it any more, or a file cannot be put back, and the change is not taken back (a script that was changed back stays so, and a new try puts back the files only).</exception>
	public async Task UndoAsync(Func<Project> currentProject, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
	{
		if (_isDone)
			return;

		Project project = currentProject();

		// A script that is open with changes that are not saved would take the name into the editor and not onto the disk, while the file that the name is of is put back or removed: nothing is done.
		foreach (ScriptState script in _scripts)
		{
			string scriptFile = Path.Combine(project.Root, script.RelativeFile);

			if (await scripts.HasUnsavedChangesAsync(scriptFile, cancellationToken).ConfigureAwait(false))
				throw new ImageSlotException(ImageSlotProblem.ScriptUnsaved, "The script " + Path.GetFileName(scriptFile) + " is open with changes that are not saved.") { Detail = Path.GetFileName(scriptFile) };
		}

		for (int i = _scripts.Count - 1; i >= 0; i--)
		{
			ScriptState script = _scripts[i];
			var change = new ScriptReferenceChange(Path.Combine(project.Root, script.RelativeFile), script.Locator, script.After, script.Before);

			if (!await scripts.ChangeAsync(change, cancellationToken).ConfigureAwait(false))
				throw new ImageSlotException(ImageSlotProblem.ScriptNotChanged, "The script " + script.RelativeFile + " does not name the picture that the change gave it any more.");

			// A script that is back stays back: a new try after a file that could not be put back does not ask for it again.
			_scripts.RemoveAt(i);
		}

		project = currentProject();

		IReadOnlyList<string> failed = await Task.Run(() => RestoreFiles(project), cancellationToken).ConfigureAwait(false);

		if (failed.Count > 0)
			throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The file " + Path.GetFileName(failed[0]) + " could not be put back.");

		_isDone = true;
	}

	// Puts the files as they were, the one that was written last first. It is the undo of the files, and the rollback of a change that failed half way; a file that cannot be put back is
	// logged, kept for a new try, and the others are put back all the same.
	internal IReadOnlyList<string> RestoreFiles(Project project)
	{
		var failed = new List<string>();
		var kept = new List<FileState>();

		for (int i = _files.Count - 1; i >= 0; i--)
		{
			FileState file = _files[i];
			string path = Path.Combine(project.Root, file.RelativePath);

			try
			{
				if (file.Previous is null)
				{
					if (File.Exists(path))
						File.Delete(path);

					continue;
				}

				_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? project.Root);

				s_writer.WriteAsync(path, file.Previous, AtomicWriteOptions.Default, CancellationToken.None).GetAwaiter().GetResult().ThrowIfNotWritten(path);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The file {0} could not be put back.", path);

				failed.Add(path);
				kept.Add(file);
			}
		}

		// The entries of the files that were put back are done with; those that could not be are kept in their order, for another try.
		kept.Reverse();
		_files.Clear();
		_files.AddRange(kept);

		return failed;
	}

	internal void RecordFile(Project project, string path, byte[]? previous)
		=> _files.Add(new FileState(Path.GetRelativePath(project.Root, path), previous));

	internal void RecordScript(Project project, string file, ScriptReferenceLocator locator, string? before, string? after)
		=> _scripts.Add(new ScriptState(Path.GetRelativePath(project.Root, file), locator, before, after));

	private sealed record FileState(string RelativePath, byte[]? Previous);

	private sealed record ScriptState(string RelativeFile, ScriptReferenceLocator Locator, string? Before, string? After);
}
