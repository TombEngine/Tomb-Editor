using System.Collections.Generic;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The page of the Scripting Studio mode: no heading band, the studio fills the area. The view of the page offers the container that the studio is shown in
/// each time it is loaded, and takes the studio out of it when it is unloaded; the studio of the session keeps running and keeps its documents in between, so the page can be built again
/// whenever the user comes back to the mode.
/// </summary>
public sealed class ScriptPageViewModel : ShellPageViewModel
{
	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page is for.</param>
	/// <param name="title">The title of the mode.</param>
	public ScriptPageViewModel(ProjectSessionViewModel session, string title)
	{
		Session = session;
		Title = title;
	}

	/// <summary>Gets the project that the page is for.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<NoticeViewModel> Notices => Session.Notice is { } notice ? [notice] : [];

	/// <summary>
	/// Offers the container that the studio is shown in. The view calls it each time it is loaded.
	/// </summary>
	/// <param name="container">The container, a view object that the studio of the view layer knows.</param>
	public void AttachContainer(object container)
		=> Session.AttachStudioContainer(container);

	/// <summary>
	/// Takes the studio out of a container whose view is unloaded.
	/// </summary>
	/// <param name="container">The container that went away.</param>
	public void DetachContainer(object container)
		=> Session.DetachStudioContainer(container);
}
