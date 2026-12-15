using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Utilities;

/// <summary>
/// Finds and removes the log files and error dumps in the engine folder of a project (plan step 6.8, the old Utilities button "Delete all logs and error dumps from the engine folder"). What counts
/// is data of the engine (<see cref="Engines.LogLayout"/>).
/// </summary>
public interface ILogCleaner
{
	/// <summary>
	/// Lists what <see cref="DeleteAsync"/> would remove, so that the user can be asked first.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>The files and folders, in order; empty when the engine folder has none.</returns>
	Task<LogItems> FindAsync(Project project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves the files and folders into the recycle bin. An item that cannot be moved (a file that the game has open) is left where it is and counted; the others are moved.
	/// </summary>
	/// <param name="items">What <see cref="FindAsync"/> gave.</param>
	/// <param name="cancellationToken">A token that cancels the removal between two items.</param>
	/// <returns>How many items were moved and how many could not be.</returns>
	Task<LogCleaningResult> DeleteAsync(LogItems items, CancellationToken cancellationToken = default);
}

/// <summary>
/// The log files and error dumps that were found.
/// </summary>
/// <param name="Files">The full paths of the files.</param>
/// <param name="Folders">The full paths of the folders that go with everything in them.</param>
public sealed record LogItems(IReadOnlyList<string> Files, IReadOnlyList<string> Folders)
{
	/// <summary>Gets the number of items: each file and each folder counts once.</summary>
	public int Count => Files.Count + Folders.Count;
}

/// <summary>
/// What removing the logs did.
/// </summary>
/// <param name="Removed">The number of items that were moved into the recycle bin.</param>
/// <param name="Failed">The number of items that were left, because a program has them open or the recycle bin cannot take them.</param>
public sealed record LogCleaningResult(int Removed, int Failed);
