using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Sessions;

/// <summary>
/// The open projects (plan step 4.4): one <see cref="ProjectSession"/> for each, in the order they were opened. The manager does not know which session is in front; the shell
/// holds that pointer, so every service that works on a project takes the session or the project as input.
/// </summary>
public interface IProjectSessionManager
{
	/// <summary>
	/// Raised after a session was added or removed. It runs on the thread that opened or closed the session.
	/// </summary>
	event EventHandler<SessionsChangedEventArgs>? SessionsChanged;

	/// <summary>Gets the open sessions, in the order they were opened. The list is a copy; it does not change under the caller.</summary>
	IReadOnlyList<ProjectSession> Sessions { get; }

	/// <summary>
	/// Finds the session of a project that is open.
	/// </summary>
	/// <param name="projectFile">The project file, or another file in the folder of the project.</param>
	/// <returns>The session, or <see langword="null"/> when the project is not open.</returns>
	ProjectSession? Find(string projectFile);

	/// <summary>
	/// Opens a project: takes the lock of its folder, reads the project file (a file of the XML format is migrated first) and makes the session. A project with a problem (a script
	/// folder that is gone) is opened all the same, so that the user can put it right; the problem is in <see cref="ProjectSession.OpenProblem"/>.
	/// </summary>
	/// <param name="projectFile">The path of the project file.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new file is written.</param>
	/// <returns>The session, or why there is none: the project is open already, its file is missing or unreadable, or another process has it.</returns>
	Task<SessionOpenResult> OpenAsync(string projectFile, CancellationToken cancellationToken = default);

	/// <summary>
	/// Opens a project that was moved: looks for its project file in the folder that the user picked (the file with the old name, or the only project file of the folder) and opens it.
	/// </summary>
	/// <param name="missingProjectFile">The path that the project file had.</param>
	/// <param name="folder">The folder that the user picked.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new file is written.</param>
	/// <returns>The result of opening the project file that was found, or <see cref="SessionOpenStatus.NotFoundInFolder"/>. <see cref="SessionOpenResult.ProjectFile"/> is the new path.</returns>
	Task<SessionOpenResult> RelocateAsync(string missingProjectFile, string folder, CancellationToken cancellationToken = default);

	/// <summary>
	/// Ends a session: it leaves the list and its lock is released. Whether closing is allowed (unsaved work in the studio) is for the shell to decide before it calls this.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <returns>A task that is complete when the session has ended.</returns>
	Task CloseAsync(ProjectSession session);
}

/// <summary>
/// What changed in the list of sessions.
/// </summary>
public enum SessionsChange
{
	/// <summary>A session was added.</summary>
	Opened,

	/// <summary>A session was removed.</summary>
	Closed
}

/// <summary>
/// A session that was added or removed.
/// </summary>
public sealed class SessionsChangedEventArgs : EventArgs
{
	/// <summary>
	/// Creates the arguments.
	/// </summary>
	/// <param name="change">What changed.</param>
	/// <param name="session">The session that was added or removed.</param>
	public SessionsChangedEventArgs(SessionsChange change, ProjectSession session)
	{
		Change = change;
		Session = session;
	}

	/// <summary>What changed.</summary>
	public SessionsChange Change { get; }

	/// <summary>The session that was added or removed.</summary>
	public ProjectSession Session { get; }
}
