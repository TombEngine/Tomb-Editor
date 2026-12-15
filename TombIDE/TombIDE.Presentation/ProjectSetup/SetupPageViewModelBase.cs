using Nickelony.Toolkit.Localization;
using System;
using System.Globalization;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// What the pages of the start host that set a project up have in common (New Project, Import Project; design V03 to V05): the heading with its Back, the summary line above the footer, the
/// busy state in which only Cancel is live (design M02) with its progress bar, and the Cancel that leaves the page when nothing runs. They are the operation pages of
/// <see cref="OperationPageViewModelBase"/> whose Back leaves for the start page.
/// </summary>
public abstract class SetupPageViewModelBase : OperationPageViewModelBase
{
	private ShellViewModel? _shell;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcut that the tooltip of Back names.</param>
	/// <param name="crumbs">The title of the page, which is the breadcrumb of its heading.</param>
	protected SetupPageViewModelBase(Localizer text, IShortcutTexts shortcuts, string[] crumbs)
		: base(text, leave => new SubPageHeadingViewModel(text, shortcuts, crumbs, leave))
	{ }

	/// <summary>Gets the shell that the page leaves for the start page, and opens projects in.</summary>
	protected ShellViewModel Shell => _shell ?? throw new InvalidOperationException("The page is not attached to the shell.");

	/// <summary>
	/// Connects the page to the shell.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
		=> _shell = shell;

	/// <inheritdoc/>
	protected override void Leave()
		=> Shell.ShowStartPage();

	/// <summary>
	/// Formats the size of a package for the list of engines and the summary: "24 MB", "980 KB".
	/// </summary>
	/// <param name="bytes">The size in bytes.</param>
	/// <returns>The size with its unit.</returns>
	protected static string FormatSize(long bytes)
		=> bytes >= 1024 * 1024 ? (bytes / (1024.0 * 1024.0)).ToString("0.#", CultureInfo.CurrentCulture) + " MB" : Math.Max(1, bytes / 1024).ToString(CultureInfo.CurrentCulture) + " KB";
}
