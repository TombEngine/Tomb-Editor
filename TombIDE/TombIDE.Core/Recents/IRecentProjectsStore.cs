using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Recents;

/// <summary>
/// The list of projects that the IDE knows (<c>TombIDEProjects.xml</c>, [START-PERSISTENCE]): the entries of the start page, in the order of the list.
/// </summary>
/// <remarks>
/// <para>
/// The rules are those of the old IDE: a project is told by the folder of its project file (compared without regard to case), a project that is already on the list is
/// selected and never added again, and the list keeps the order that the user gave it. What changed is that an entry is never removed because its file is not there: a drive or
/// a network path can be away for a moment, so the entry stays and is shown as missing until the user repairs or removes it.
/// </para>
/// <para>
/// Every method reads the file again and writes it back whole, so a change that another process made is not lost; the methods of one store never run at the same time.
/// </para>
/// </remarks>
public interface IRecentProjectsStore
{
	/// <summary>
	/// Raised after the list was written: a project was added, repaired, removed or moved, or the time of an opening was kept. It runs on the thread that made the change.
	/// </summary>
	event EventHandler? Changed;

	/// <summary>
	/// Reads the list.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The entries in the order of the list. A file that is not there is an empty list; a file that cannot be read is an empty list too, and is kept next to the list as <c>.corrupt</c>.</returns>
	Task<IReadOnlyList<RecentProject>> LoadAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds a project to the end of the list, unless a project of the same folder is on it already.
	/// </summary>
	/// <param name="projectFile">The path of the project file.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns>Whether the entry was added, and the entry of the list that stands for the project.</returns>
	Task<RecentAddResult> AddAsync(string projectFile, CancellationToken cancellationToken = default);

	/// <summary>
	/// Notes that a project was opened: the project is added when it is not on the list ([START-CLI]: "the project is refreshed in the recent-projects list"), its entry is repaired
	/// when the list has another file for the same folder (the file was renamed or migrated), and the time of the opening is kept.
	/// </summary>
	/// <param name="projectFile">The path of the project file that was opened.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns>The entry of the project.</returns>
	Task<RecentProject> RecordOpenedAsync(string projectFile, CancellationToken cancellationToken = default);

	/// <summary>
	/// Puts another project file in the place of an entry, for a project that was moved or renamed. The place in the list and the time of the last opening are kept.
	/// </summary>
	/// <param name="oldProjectFile">The path that the entry has.</param>
	/// <param name="newProjectFile">The path of the project file that it gets.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns>The entry, or <see langword="null"/> when the list has no entry for <paramref name="oldProjectFile"/>. When another entry has the folder of the new file already, the old entry is removed and that entry is returned.</returns>
	Task<RecentProject?> ReplaceAsync(string oldProjectFile, string newProjectFile, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes an entry. The project and its files are not touched.
	/// </summary>
	/// <param name="projectFile">The path of the project file of the entry.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns><see langword="true"/> when an entry was removed.</returns>
	Task<bool> RemoveAsync(string projectFile, CancellationToken cancellationToken = default);

	/// <summary>
	/// Puts an entry back on the list at a place, with the time of its last opening ("Undo" of Remove from List). Nothing is done when a project of the same folder is on the list.
	/// </summary>
	/// <param name="entry">The entry as it was before it was removed.</param>
	/// <param name="index">The place in the list; a place outside of the list is the first or the last.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns><see langword="true"/> when the entry was put back.</returns>
	Task<bool> RestoreAsync(RecentProject entry, int index, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves an entry up or down the list.
	/// </summary>
	/// <param name="projectFile">The path of the project file of the entry.</param>
	/// <param name="offset">The number of places: negative moves it up. A place outside of the list is the first or the last.</param>
	/// <param name="cancellationToken">A token that cancels the change before the file is written.</param>
	/// <returns><see langword="true"/> when the entry is somewhere else than before.</returns>
	Task<bool> MoveAsync(string projectFile, int offset, CancellationToken cancellationToken = default);
}
