using TombIDE.Presentation.Shell.Loading;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The page of the Scripting Studio mode (plan step 8.1, design V07): no heading band, the studio fills the area. The view of the page offers the container that the studio is shown in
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

	/// <summary>Gets the notice that the open converted the project file, which the page shows above the studio until it is dismissed, or <see langword="null"/>.</summary>
	public ConversionNoticeViewModel? Notice => Session.Notice;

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
