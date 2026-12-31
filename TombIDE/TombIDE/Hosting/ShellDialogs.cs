using TombIDE.ExtensionHosting;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Views;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Dialogs;

namespace TombIDE.Hosting;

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
		_ = catalog.Locator.Register<ShortcutsDialogViewModel, ShortcutsDialogView>(framed: true);
		_ = catalog.Locator.Register<ExtensionsDialogViewModel, ExtensionsDialogView>(framed: true);
		_ = catalog.Locator.Register<ProjectRenameDialogViewModel, RenameDialogView>(framed: true);
		_ = catalog.Locator.Register<LevelRenameDialogViewModel, RenameDialogView>(framed: true);
		_ = catalog.Locator.Register<LauncherRenameDialogViewModel, RenameDialogView>(framed: true);

		// The dialogs of the extensions, which every program has, bring their own window.
		_ = catalog.AddExtensionDialogs();
	}
}
