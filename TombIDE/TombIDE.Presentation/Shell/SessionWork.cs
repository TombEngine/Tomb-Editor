using CommunityToolkit.Mvvm.Messaging;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.LevelManager;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Tells what an open project is in the middle of, for a step that must not run into it, and waits until a project has started.
/// </summary>
public static class SessionWork
{
	/// <summary>
	/// Tells what keeps a change of the project from starting now.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The work that runs; an operation of a page or without one comes before a build.</returns>
	public static SessionWorkKind GetWork(this ProjectSessionViewModel session)
	{
		if (!session.CanLeaveCurrentPage)
			return SessionWorkKind.Operation;

		return session.IsBuildingLevels() ? SessionWorkKind.LevelBuild : SessionWorkKind.None;
	}

	/// <summary>
	/// Tells whether the levels of a project are being built now. The Level Manager can be left while it builds, so the page in front does not tell.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns><see langword="true"/> while a build runs or waits.</returns>
	public static bool IsBuildingLevels(this ProjectSessionViewModel session)
	{
		BuildRunningRequest request = session.Messenger.Send(new BuildRunningRequest(session.Session));

		return request.HasReceivedResponse && request.Response;
	}

	/// <summary>
	/// Waits until a project has started: its files are made and its studio runs.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>A task that ends when the project is no longer starting.</returns>
	public static async Task WhenStartedAsync(this ProjectSessionViewModel session, CancellationToken cancellationToken = default)
	{
		if (!session.IsStarting)
			return;

		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == nameof(ProjectSessionViewModel.IsStarting) && !session.IsStarting)
				_ = started.TrySetResult();
		}

		session.PropertyChanged += OnPropertyChanged;

		try
		{
			// The start may have ended between the first check and the subscription.
			if (session.IsStarting)
				await started.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			session.PropertyChanged -= OnPropertyChanged;
		}
	}

	/// <summary>
	/// Opens a project file, or brings the project to the front when it is open already, and waits until it has started. No message box tells of a failure: the caller gets the reason.
	/// </summary>
	/// <param name="shell">The shell.</param>
	/// <param name="projectFile">The full path of the project file.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>What the opening did; without a session when the project could not be opened.</returns>
	public static async Task<ShellOpenOutcome> OpenAndStartAsync(this ShellViewModel shell, string projectFile, CancellationToken cancellationToken = default)
	{
		ShellOpenOutcome outcome = await shell.OpenProjectAsync(projectFile, reportProblems: false, cancellationToken).ConfigureAwait(true);

		if (outcome.Session is { } session)
			await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		return outcome;
	}
}

/// <summary>
/// What an open project is in the middle of.
/// </summary>
public enum SessionWorkKind
{
	/// <summary>Nothing runs.</summary>
	None,

	/// <summary>An operation runs in the folders of the project, such as an engine update, an archive or a level that is made; <see cref="ProjectSessionViewModel.BusyTitle"/> names it.</summary>
	Operation,

	/// <summary>The levels are being built.</summary>
	LevelBuild
}
