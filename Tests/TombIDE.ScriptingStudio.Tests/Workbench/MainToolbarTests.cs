using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands.Surface;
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
		StudioCommandIds.EditCopy, StudioCommandIds.EditPaste, StudioCommandIds.BuildRun
	];

	private static readonly string[] s_navigationCommands = [StudioCommandIds.NavigationBack, StudioCommandIds.NavigationForward];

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

		Assert.AreEqual(s_navigationCommands.Length + s_mainCommands.Length, CountItems(main), "Back and forward, then New, Save, Save All, Undo, Redo, Cut, Copy, Paste and Build.");
		CollectionAssert.AreEqual(new[] { "Main", "Document" }, WorkbenchFactory.ToolbarNames.ToArray());
		Assert.AreEqual(s_documentCommands.Length, CountItems(document), "Comment, Uncomment and the four bookmark commands.");

		foreach (string id in s_navigationCommands.Concat(s_mainCommands).Concat(s_documentCommands))
			Assert.IsTrue(host.Catalog.Descriptors.Any(descriptor => descriptor.Id == id), id + " is in the catalog (so the palette and the key table list it).");

		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheMainAndTheDocumentToolbar_ListTheirButtonsInOrder_WithTheirDividers() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var host = studio.Services.GetRequiredService<CommandHost>();
		using var surface = new CommandSurface(host.Runner, new CommandSurfaceHooks(), reportFault: null);

		string[] Order(string name)
			=> [.. surface.Toolbars.Single(toolbar => toolbar.Name == name).Entries.Where(static entry => entry.IsVisible).Select(static entry => entry is SurfaceCommand command ? command.CommandId : "-")];

		CollectionAssert.AreEqual(
			new[]
			{
				"navigation.back", "navigation.forward", "-",
				"file.new", "-", "file.save", "file.saveAll", "-",
				"edit.undo", "edit.redo", "-", "edit.cut", "edit.copy", "edit.paste", "-",
				"build.run"
			},
			Order("Main"));

		// The old WinForms presets: the comments, then the bookmarks as toggle, previous, next, clear.
		CollectionAssert.AreEqual(
			new[] { "document.commentLines", "document.uncommentLines", "-", "edit.toggleBookmark", "edit.previousBookmark", "edit.nextBookmark", "edit.clearBookmarks" },
			Order("Document"));

		await Task.CompletedTask;
	});

	private static int CountItems(ToolBar toolbar)
		=> toolbar.Items.OfType<Button>().Count() + toolbar.Items.OfType<ToggleButton>().Count();

	private static IEnumerable<TextBlock> Labels(ToolBar toolbar)
		=> toolbar.Items.OfType<ButtonBase>().Select(static button => button.Content).OfType<StackPanel>().SelectMany(static panel => panel.Children.OfType<TextBlock>());

	[TestMethod]
	public void OnlyTheBuildButtonOfTheMainToolbar_HasALabel_ThatFollowsTheButtonAndTheStringTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();
		TextBlock label = Labels(surfaces.CreateToolbar("Main")!).Single();

		Assert.AreEqual("Build Script", label.Text, "The text is the one of the command, from the string table.");
		Assert.IsNotNull(System.Windows.Data.BindingOperations.GetBindingExpression(label, TextBlock.TextProperty), "It is bound to the string table, so a language switch changes it.");
		Assert.IsTrue(DarkUI.WPF.TextBlockForeground.GetInherit(label), "It takes the foreground of its button, so it dims with the button when the command is disabled.");
		Assert.IsFalse(Labels(surfaces.CreateToolbar("Document")!).Any());

		await Task.CompletedTask;
	});

	[TestMethod]
	public void BackAndForward_LeadTheMainToolbar_ByThePlacementOrder_AndTheMenusKeepTheirOrder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();
		ToolBar main = surfaces.CreateToolbar("Main")!;

		string[] tips = [.. main.Items.OfType<ButtonBase>().Take(2).Select(static button => button.ToolTip?.ToString() ?? string.Empty)];

		StringAssert.Contains(tips[0], "Back", "Back comes first.");
		StringAssert.Contains(tips[1], "Forward", "Forward comes second.");
		Assert.IsInstanceOfType(main.Items[2], typeof(Separator), "A separator sets them apart from the file buttons.");

		await Task.CompletedTask;
	});
}
