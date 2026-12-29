using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombLib.Workbench.Wpf.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Tells the user in the status bar when a project that opens has data of extensions that do not run.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="notice">Words the message, once for each project file.</param>
/// <param name="status">Shows it.</param>
internal sealed class MissingProjectExtensions(ShellViewModel shell, MissingExtensionNotice notice, IShellStatus status)
{
	/// <summary>
	/// Looks at the open projects and at each one that opens from now on. It is called on the UI thread, when the extensions have started.
	/// </summary>
	public void Follow()
	{
		foreach (ProjectSessionViewModel session in shell.Sessions)
			_ = TellAsync(session);

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += (_, e) =>
		{
			foreach (ProjectSessionViewModel session in e.Action == NotifyCollectionChangedAction.Add ? e.NewItems!.OfType<ProjectSessionViewModel>() : [])
				_ = TellAsync(session);
		};
	}

	private async Task TellAsync(ProjectSessionViewModel session)
	{
		// The status bar tells of the work on the opening project before.
		await session.WhenStartedAsync().ConfigureAwait(true);

		if (!shell.Sessions.Contains(session))
			return;

		IEnumerable<(string Id, string Name)> keepers = session.Session.Project.Document.ExtensionData.Select(static data => (data.Id, data.Name));

		if (notice.Describe(session.ProjectFile, keepers) is { } message)
			status.Report(message.ReplaceLineEndings(" "));
	}
}
