using Microsoft.Extensions.DependencyInjection;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The toolbars of the main window hold the items of the script editor toolbar of the WinForms TombIDE (new, save and save all, undo and redo, cut, copy and paste, build; the
/// comment commands and the bookmarks of the document), each wired to a command of the catalog, so the keys in the tooltips and the state of an item are those of the command.
/// </summary>
[TestClass]
public class MainToolbarTests
{
	private static readonly string[] s_mainCommands =
	[
		StudioCommandIds.FileNew, StudioCommandIds.FileSave, StudioCommandIds.FileSaveAll, StudioCommandIds.EditUndo, StudioCommandIds.EditRedo, StudioCommandIds.EditCut,
		StudioCommandIds.EditCopy, StudioCommandIds.EditPaste, StudioCommandIds.BuildRun, StudioCommandIds.NavigationBack, StudioCommandIds.NavigationForward
	];

	private static readonly string[] s_documentCommands =
	[
		StudioCommandIds.DocumentCommentLines, StudioCommandIds.DocumentUncommentLines, StudioCommandIds.EditToggleBookmark, StudioCommandIds.EditPreviousBookmark,
		StudioCommandIds.EditNextBookmark, StudioCommandIds.EditClearBookmarks
	];

	[TestMethod]
	public void TheMainAndTheDocumentToolbar_HaveTheItemsOfTheWinFormsToolbar_AllInTheCatalog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var host = studio.Services.GetRequiredService<CommandHost>();
		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();

		ToolBar main = surfaces.CreateToolbar("Main")!;
		ToolBar document = surfaces.CreateToolbar("Document")!;

		Assert.AreEqual(s_mainCommands.Length, CountItems(main), "New, Save, Save All, Undo, Redo, Cut, Copy, Paste, Build and the two navigation items.");
		Assert.AreEqual(s_documentCommands.Length, CountItems(document), "Comment, Uncomment and the four bookmark commands.");

		foreach (string id in s_mainCommands.Concat(s_documentCommands))
			Assert.IsTrue(host.Catalog.Descriptors.Any(descriptor => descriptor.Id == id), id + " is in the catalog (so the palette and the key table list it).");

		await Task.CompletedTask;
	});

	private static int CountItems(ToolBar toolbar)
		=> toolbar.Items.OfType<Button>().Count() + toolbar.Items.OfType<ToggleButton>().Count();
}
