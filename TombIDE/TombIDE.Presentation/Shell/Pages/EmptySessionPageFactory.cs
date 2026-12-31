namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The factory of the empty page, for a shell that registers no mode page. The application registers its mode pages and does not use it.
/// </summary>
public sealed class EmptySessionPageFactory : ISessionPageFactory
{
	/// <summary>The id of the empty page.</summary>
	public const string PageId = "empty";

	/// <inheritdoc/>
	public string Id => PageId;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.EmptyPage.Title";

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new EmptySessionPageViewModel(session);
}
