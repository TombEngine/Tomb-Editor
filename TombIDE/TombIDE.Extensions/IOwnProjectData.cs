using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// What the extension keeps in the project files (<c>.trproj</c>), such as the settings that its build step has for this project, or a list of what is still to do. It goes with the project, to other people too,
/// while the options and the own files of an extension belong to one user. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// Other extensions do not see the data, and it stays in the file while the extension is not there. The project file is read often and is written whole with every change, so what is large, such as a picture, belongs into a
/// file of its own.
/// </para>
/// <para>
/// The user can reload a project file that was changed outside of TombIDE, so read the data when you need it; that is quick.
/// </para>
/// </remarks>
public interface IOwnProjectData
{
	/// <summary>Reads the data.</summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
	/// <returns>The data as it is then, or <see langword="null"/> when the extension keeps nothing in the project, the project is not open, or somebody damaged the data in the file.</returns>
	/// <exception cref="OperationCanceledException">The read was canceled, or TombIDE has ended.</exception>
	Task<ExtensionData?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>Changes the data and writes the project file, as TombIDE does with every change of a project. There is no undo.</summary>
	/// <param name="project">The project.</param>
	/// <param name="data">The data, which replaces what was there, or <see langword="null"/> to keep nothing any more.</param>
	/// <param name="cancellationToken">Cancels the wait for other changes of the project file. A change that is being written ends.</param>
	/// <returns>The outcome, with the project. It is refused with <see cref="RefusalKind.Failed"/> when the file cannot be written; what was there stays then.</returns>
	Task<ProjectOutcome> WriteAsync(ProjectId project, ExtensionData? data, CancellationToken cancellationToken = default);
}
