using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombIDE.Studio;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Finds the script editors of the open projects. A project gets another one when one of its folders is moved.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class OpenStudios(ShellViewModel shell, IUiDispatcher? dispatcher = null)
{
	/// <summary>
	/// Hands over every script editor once, on the UI thread: those that have started, and each other one when it has. What is attached to one ends with it.
	/// </summary>
	/// <param name="attach">Takes a script editor with the project that it belongs to.</param>
	public void Follow(Action<ProjectId, IStudioAccess> attach)
		=> dispatcher.RunOnUiThread(() =>
		{
			foreach (ProjectSessionViewModel session in shell.Sessions)
				FollowSession(session, attach);

			((INotifyCollectionChanged)shell.Sessions).CollectionChanged += (_, e) =>
			{
				foreach (ProjectSessionViewModel session in e.Action == NotifyCollectionChangedAction.Add ? e.NewItems!.OfType<ProjectSessionViewModel>() : [])
					FollowSession(session, attach);
			};
		});

	/// <summary>
	/// Finds the script editor of a project when it has started, on the UI thread.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The script editor, or <see langword="null"/> when the project is not open or the editor does not run yet.</returns>
	public IStudioAccess? FindStarted(ProjectId project)
		=> shell.Find(project)?.Studio is IStudioAccess { HasStarted: true } studio ? studio : null;

	/// <summary>
	/// Waits until the script editor of a project has started, on the UI thread.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The script editor, or <see langword="null"/> when the project was closed meanwhile or has none.</returns>
	public async Task<IStudioAccess?> StartAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		if (session.IsClosing || session.Studio is not IStudioAccess studio || !await studio.StartAndWaitAsync(cancellationToken).ConfigureAwait(true))
			return null;

		cancellationToken.ThrowIfCancellationRequested();

		return shell.Sessions.Contains(session) && ReferenceEquals(session.Studio, studio) ? studio : null;
	}

	private static void FollowSession(ProjectSessionViewModel session, Action<ProjectId, IStudioAccess> attach)
	{
		var project = new ProjectId(session.Session.Id);

		FollowStudio();

		session.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ProjectSessionViewModel.Studio))
				FollowStudio();
		};

		void FollowStudio()
		{
			if (session.Studio is not IStudioAccess studio)
				return;

			if (studio.HasStarted)
				attach(project, studio);
			else
				studio.Started += (_, _) => attach(project, studio);
		}
	}
}
