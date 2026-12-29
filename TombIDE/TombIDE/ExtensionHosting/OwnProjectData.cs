using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Extensions;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Reads and writes what one extension keeps in the files of the open projects.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="shell">Holds the open projects.</param>
/// <param name="opening">Knows what a project is in the middle of.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class OwnProjectData(ExtensionManifest extension, ShellViewModel shell, ProjectOpening opening, Localizer text, IUiDispatcher? dispatcher = null) : IOwnProjectData
{
	/// <inheritdoc/>
	public Task<ExtensionData?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> dispatcher.RunOnUiThreadAsync(() => shell.Find(project) is { } session ? Read(session.Session.Project.Document) : null, cancellationToken);

	/// <inheritdoc/>
	public Task<ProjectOutcome> WriteAsync(ProjectId project, ExtensionData? data, CancellationToken cancellationToken = default)
	{
		ProjectExtensionData? own = data is null ? null : ProjectExtensionData.FromBytes(extension.Id, extension.Name, data.Version, data.Bytes.Span);

		return dispatcher.RunAsync(() => WriteOnUiThreadAsync(project, own, cancellationToken), cancellationToken);
	}

	private ExtensionData? Read(ProjectDocument document)
		=> document.ExtensionData.FirstOrDefault(data => data.IsOf(extension.Id)) is { } own && own.GetBytes() is { } bytes ? new ExtensionData(own.Version, bytes) : null;

	private async Task<ProjectOutcome> WriteOnUiThreadAsync(ProjectId project, ProjectExtensionData? data, CancellationToken cancellationToken)
	{
		if (shell.Find(project) is not { } session)
			return ProjectOpening.Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		if (!shell.Sessions.Contains(session))
			return ProjectOpening.Refuse(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

		if (opening.GetOperationReason(session) is { } reason)
			return ProjectOpening.Refuse(RefusalKind.Busy, reason, session);

		bool isChanged = false;

		try
		{
			_ = await session.Session.UpdateDocumentAsync(
				document =>
				{
					ProjectDocument changed = document.WithExtensionData(extension.Id, data);

					isChanged = !changed.Equals(document);

					return changed;
				},
				cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			return ProjectOpening.Refuse(RefusalKind.Failed, new LevelErrorText(text).Describe(exception), session);
		}

		return new ProjectOutcome(isChanged ? OutcomeKind.Done : OutcomeKind.Unchanged) { Project = ProjectCopies.Copy(session.Session) };
	}
}
