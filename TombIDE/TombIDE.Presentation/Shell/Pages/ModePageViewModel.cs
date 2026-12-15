using TombIDE.Presentation.Shell.Loading;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The page of a mode of the sidebar before its slice is built (design V07, mode headings): the heading of the mode (its picture, its title, the muted context on the same line) over the
/// empty state. The Level Manager, the Scripting Studio, the Plugin Manager and the Utilities replace it in later phases; the heading stays the same.
/// </summary>
public sealed class ModePageViewModel : ShellPageViewModel
{
	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page is for.</param>
	/// <param name="title">The title of the mode.</param>
	/// <param name="iconKey">The key of the picture of the mode.</param>
	/// <param name="context">The muted text after the title ("4 levels"), or an empty string.</param>
	/// <param name="emptyTitle">The title of the empty state.</param>
	/// <param name="emptyText">The muted line of the empty state.</param>
	public ModePageViewModel(ProjectSessionViewModel session, string title, string iconKey, string context, string emptyTitle, string emptyText)
	{
		Session = session;
		Title = title;
		IconKey = iconKey;
		Context = context;
		EmptyTitle = emptyTitle;
		EmptyText = emptyText;
	}

	/// <summary>Gets the notice that the open converted the project file, which the page shows under its heading until it is dismissed, or <see langword="null"/>.</summary>
	public ConversionNoticeViewModel? Notice => Session.Notice;

	/// <summary>Gets a value indicating whether the page has the heading band; the Scripting Studio fills the area and has none.</summary>
	public bool HasHeading { get; init; } = true;

	/// <summary>Gets the project that the page is for.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>Gets the key of the picture of the mode, which is the picture of its sidebar tile.</summary>
	public string IconKey { get; }

	/// <summary>Gets the muted text that follows the title on the same line, or an empty string.</summary>
	public string Context { get; }

	/// <summary>Gets the title of the empty state (13 px, semibold).</summary>
	public string EmptyTitle { get; }

	/// <summary>Gets the muted line of the empty state.</summary>
	public string EmptyText { get; }
}
