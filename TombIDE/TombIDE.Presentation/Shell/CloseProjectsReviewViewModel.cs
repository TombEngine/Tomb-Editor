using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The Close Projects review (plan step 4.4): the dialog that lists the open projects before the IDE exits with more than one of them open, or with unsaved work in one of them.
/// Accepting it closes every project (each studio still asks about its unsaved documents, one project after the other); canceling it keeps everything open.
/// </summary>
public sealed class CloseProjectsReviewViewModel : DialogViewModelBase<bool>
{
	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="projects">The open projects, in the order of the list.</param>
	/// <param name="text">The texts of the dialog.</param>
	public CloseProjectsReviewViewModel(IEnumerable<ProjectSessionViewModel> projects, Localizer text)
		: base(dismissedResult: false)
	{
		Items = [.. projects.Select(project => new CloseProjectItem(project.Name, project.Root, project.EngineName, project.HasUnsavedWork))];
		Message = text["TombIDE.Shell.CloseProjects.Message"];
		UnsavedLabel = text["TombIDE.Shell.CloseProjects.Unsaved"];
		UnsavedNote = Items.Any(static item => item.HasUnsavedWork) ? text["TombIDE.Shell.CloseProjects.UnsavedNote"] : string.Empty;

		Title = text["TombIDE.Shell.CloseProjects.Title"];
		AcceptText = text["TombIDE.Shell.CloseProjects.Accept"];
		CancelText = text["TombIDE.Shell.CloseProjects.Cancel"];
	}

	/// <summary>Gets the open projects, in the order of the list.</summary>
	public IReadOnlyList<CloseProjectItem> Items { get; }

	/// <summary>Gets the sentence above the list.</summary>
	public string Message { get; }

	/// <summary>Gets the label that marks a project with unsaved work.</summary>
	public string UnsavedLabel { get; }

	/// <summary>Gets the note below the list when a project has unsaved work, otherwise an empty text.</summary>
	public string UnsavedNote { get; }

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;
}

/// <summary>
/// A project in the Close Projects review.
/// </summary>
/// <param name="Name">The name of the project.</param>
/// <param name="Folder">The project folder.</param>
/// <param name="EngineName">The display name of the engine.</param>
/// <param name="HasUnsavedWork">Whether the studio of the project has unsaved documents.</param>
public sealed record CloseProjectItem(string Name, string Folder, string EngineName, bool HasUnsavedWork);
