using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Sessions;

/// <summary>
/// The one writer of the <c>.trproj</c> files of a session (plan step 4.4, the write gate that the phase 3 checkpoint left open). A service never writes a document that it
/// made from the <see cref="Project"/> it was given: that project can be older than the file, and the write would take back what another operation saved meanwhile. It hands the
/// change over instead, and the writer reads the file as it is when its turn comes, applies the change, and writes the result.
/// </summary>
/// <remarks>
/// The writes of one project file run one after the other, in the order they asked. A write of another project does not wait.
/// </remarks>
public interface IProjectDocumentWriter
{
	/// <summary>
	/// Raised after a document was written, with the document that the file holds now. A handler can run on any thread: the one that finished the write.
	/// </summary>
	event EventHandler<ProjectDocumentChangedEventArgs>? DocumentChanged;

	/// <summary>
	/// Changes the document of a project: waits for its turn, reads the file, applies <paramref name="change"/>, and writes the result atomically.
	/// </summary>
	/// <param name="project">The project; its file is the one that is changed. Its own document is used only when the file is not there or is not of the current format.</param>
	/// <param name="change">Makes the new document from the document that the file holds. It runs inside the turn, so it sees every earlier change; it must be quick and must not
	/// write to the project file itself. When it throws, nothing is written.</param>
	/// <param name="cancellationToken">A token that cancels the wait and the write before the file is replaced.</param>
	/// <returns>The document that the file holds now. A change that gives the same document writes nothing.</returns>
	/// <exception cref="Projects.Persistence.ProjectFileException">The file cannot be read, or the new document cannot be written.</exception>
	Task<ProjectDocument> UpdateAsync(Project project, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default);

	/// <summary>
	/// Changes the document of a project that can be renamed meanwhile (the project of a session): like <see cref="UpdateAsync(Project, Func{ProjectDocument, ProjectDocument}, CancellationToken)"/>,
	/// but the project is asked for again when the turn is taken, and a rename that had the turn first (it moved the project file) sends the change to the file of the project as it is now
	/// instead of the old path.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="change">Makes the new document from the document that the file holds.</param>
	/// <param name="cancellationToken">A token that cancels the wait and the write before the file is replaced.</param>
	/// <returns>The document that the file holds now.</returns>
	Task<ProjectDocument> UpdateAsync(Func<Project> currentProject, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the project file as it is on the disk now and compares it with the project that the caller holds, one turn at a time with the writes.
	/// </summary>
	/// <param name="project">The project as the caller holds it.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns>Whether the file is the same, changed, gone or unreadable, with the document it holds when it changed.</returns>
	Task<ProjectDiskCheck> CheckDiskAsync(Project project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Compares the project file with a project that can be renamed meanwhile (the project of a session): the project is asked for again when the turn is taken, so a rename that had the
	/// turn first is not taken for a project file that is gone.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns>Whether the file is the same, changed, gone or unreadable, with the document it holds when it changed.</returns>
	Task<ProjectDiskCheck> CheckDiskAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Runs an operation that must have the project file to itself (a rename): it has the turn of the file for as long as it runs, so no write and no comparison comes between.
	/// </summary>
	/// <typeparam name="T">The result of the operation.</typeparam>
	/// <param name="project">The project as the caller holds it.</param>
	/// <param name="operation">The operation, which gets the project with the document that the file holds now.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the turn.</param>
	/// <returns>The result of the operation.</returns>
	Task<T> RunExclusiveAsync<T>(Project project, Func<Project, Task<T>> operation, CancellationToken cancellationToken = default);
}

/// <summary>
/// A document that was written.
/// </summary>
public sealed class ProjectDocumentChangedEventArgs : EventArgs
{
	/// <summary>
	/// Creates the arguments.
	/// </summary>
	/// <param name="projectFile">The full path of the project file.</param>
	/// <param name="document">What the file holds now.</param>
	public ProjectDocumentChangedEventArgs(string projectFile, ProjectDocument document)
	{
		ProjectFile = projectFile;
		Document = document;
	}

	/// <summary>The full path of the project file.</summary>
	public string ProjectFile { get; }

	/// <summary>What the file holds now.</summary>
	public ProjectDocument Document { get; }
}
