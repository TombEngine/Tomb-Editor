using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Wpf.Views;
using TombLib.WPF.Dialogs;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The dialogs of the new TombIDE: the view of each dialog view model, for the dialog service. A dialog of the shell has a frame (the title, the accept and cancel buttons of the
/// view model), so its view is only the content.
/// </summary>
public static class ShellDialogs
{
	/// <summary>
	/// Registers the dialogs in the catalog that <c>WPFInitializer</c> makes.
	/// </summary>
	/// <param name="catalog">The catalog.</param>
	public static void Register(DialogCatalog catalog)
	{
		_ = catalog.Locator.Register<CloseProjectsReviewViewModel, CloseProjectsReviewView>(framed: true);
		_ = catalog.Locator.Register<ShortcutsViewModel, ShortcutsView>(framed: true);
		_ = catalog.Locator.Register<ProjectRenameDialogViewModel, RenameDialogView>(framed: true);
		_ = catalog.Locator.Register<LevelRenameDialogViewModel, RenameDialogView>(framed: true);
		_ = catalog.Locator.Register<LauncherRenameDialogViewModel, RenameDialogView>(framed: true);
	}
}
