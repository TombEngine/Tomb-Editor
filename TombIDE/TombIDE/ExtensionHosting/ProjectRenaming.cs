using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.ProjectSetup;
using TombIDE.Extensions;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Renames open projects for extensions, on the UI thread and with the steps of the Rename Project dialog.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="opening">Finds the project and knows what it is in the middle of.</param>
/// <param name="steps">Renames the files.</param>
/// <param name="probe">Finds the programs that run.</param>
/// <param name="text">The texts.</param>
internal sealed class ProjectRenaming(ShellViewModel shell, ProjectOpening opening, ProjectRenameSteps steps, IGameProcessProbe probe, Localizer text)
{
	/// <summary>
	/// Renames a project, after the question to the user when its folder moves and something in it is not saved.
	/// </summary>
	/// <param name="id">The project.</param>
	/// <param name="rename">The new name.</param>
	/// <param name="cancellationToken">Cancels the work before the files are renamed.</param>
	/// <returns>The outcome.</returns>
	public async Task<ProjectOutcome> RenameAsync(ProjectId id, ProjectRename rename, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel? found, ProjectRefusal? refusal) = await opening.FindForChangeAsync(id, cancellationToken).ConfigureAwait(true);

		if (found is not { } session)
			return refusal!.On(new ProjectOutcome(OutcomeKind.Refused));

		refusal ??= opening.FindWriteRefusal(session) ?? await FindRefusalAsync(session, rename, cancellationToken).ConfigureAwait(true) ?? opening.FindChangeRefusal(session);

		if (refusal is not null)
			return Refuse(refusal, session);

		// Nobody is asked when the folder has the name already.
		bool movesFolder = rename.RenamesFolder && session.WouldMoveFolder(rename.Name);

		if (movesFolder && session.HasUnsavedWork)
		{
			if (opening.BringToFront(session) is { } hidden)
				return Refuse(hidden, session);

			using (opening.BeginQuestion())
			{
				if (!await ProjectRenameSteps.PrepareQuestionAsync(shell, session).ConfigureAwait(true))
					return Decline(session);
			}

			if (opening.FindChangeRefusal(session) is { } later)
				return Refuse(later, session);
		}

		string oldName = session.Name;
		string oldFolder = session.Root;
		ProjectRefusal? late = null;

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Rename.Project.Title"]);

		// The rename asks about the unsaved text before it moves the folder.
		using IDisposable? question = movesFolder && session.HasUnsavedWork ? opening.BeginQuestion() : null;

		try
		{
			ProjectRenameResult? result = await steps.RenameAsync(session, rename.Name, rename.RenamesFolder, CanStillRenameAsync, cancellationToken).ConfigureAwait(true);

			if (result is null)
				return late is null ? Decline(session) : Refuse(late, session);

			return new ProjectOutcome(result.ChangesMade ? OutcomeKind.Done : OutcomeKind.Unchanged)
			{
				Project = ProjectCopies.Copy(session.Session),
				Warnings = result.OldFileLeftBehind is null ? [] : [ProjectRenameSteps.Describe(text, oldName, result)]
			};
		}
		catch (OperationCanceledException) when (Directory.Exists(oldFolder))
		{
			throw;
		}
		catch (Exception exception) when (exception is ProjectChangeException or ProjectSetupException or IOException or UnauthorizedAccessException or OperationCanceledException)
		{
			string reason = exception is ProjectChangeException change ? ProjectRenameSteps.Describe(text, change) : text.Format("TombIDE.Shell.Rename.Project.ErrorFailed", oldName, exception.Message);

			return Refuse(new ProjectRefusal(RefusalKind.Failed, Directory.Exists(oldFolder) ? reason : reason + " " + text.Format("TombIDE.Shell.Extensions.FolderMoved", oldFolder)), session);
		}

		// The user can start the game or open a level while the question about unsaved text is there.
		async Task<bool> CanStillRenameAsync()
		{
			question?.Dispose();

			return (late = await FindFolderUseAsync(session, cancellationToken).ConfigureAwait(true)) is null;
		}
	}

	// The user is not asked about unsaved text for a rename that cannot be done. The rules are those of the dialog.
	private async Task<ProjectRefusal?> FindRefusalAsync(ProjectSessionViewModel session, ProjectRename rename, CancellationToken cancellationToken)
	{
		string name = rename.Name.Trim();

		if (name.Length == 0)
			return Forbid(text["TombIDE.Shell.Rename.Project.ErrorEmpty"]);

		if (ProjectNameRules.IsReserved(name))
			return Forbid(text.Format("TombIDE.Shell.Rename.Project.ErrorReserved", name));

		Project project = session.Session.Project;
		string file = ProjectFileNames.FileNameFor(name);

		if (!string.Equals(file, Path.GetFileName(project.FilePath), StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(project.Root, file)))
			return Forbid(text.Format("TombIDE.Shell.Rename.Project.ErrorFileExists", file));

		string folder = ProjectFileNames.Sanitize(name);

		if (!rename.RenamesFolder || string.Equals(folder, Path.GetFileName(project.Root), StringComparison.Ordinal))
			return null;

		string parent = Path.GetDirectoryName(project.Root) ?? string.Empty;
		string target = Path.Combine(parent, folder);

		if (!string.Equals(target, project.Root, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(target) || File.Exists(target)))
			return Forbid(text.Format("TombIDE.Shell.Rename.Project.ErrorFolderExists", folder, parent));

		return await FindFolderUseAsync(session, cancellationToken).ConfigureAwait(true);
	}

	// What keeps the folder of a project from moving, because a program goes on with the files in it.
	private async Task<ProjectRefusal?> FindFolderUseAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		Project project = session.Session.Project;

		if (await Task.Run(() => probe.FindRunning(project.Root).Count > 0).ConfigureAwait(true))
			return new ProjectRefusal(RefusalKind.Busy, text.Format("TombIDE.Shell.Extensions.GameRuns", session.Name));

		// A level outside of the project counts too: Tomb Editor would go on with the paths into the old folder that it read from the file.
		return await opening.FindEditorRefusalAsync([.. project.ListLevels().Select(static level => level.Directory)], project.Root, cancellationToken).ConfigureAwait(true);
	}

	private static ProjectRefusal Forbid(string reason)
		=> new(RefusalKind.NotPossible, reason);

	private ProjectOutcome Decline(ProjectSessionViewModel session)
		=> Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format("TombIDE.Shell.Extensions.NotRenamed", session.Name)), session);

	private static ProjectOutcome Refuse(ProjectRefusal refusal, ProjectSessionViewModel session)
		=> ProjectOpening.Refuse(refusal.Kind, refusal.Reason, session);
}
