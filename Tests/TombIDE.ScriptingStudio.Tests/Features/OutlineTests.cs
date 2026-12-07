using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TreeList;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Outline;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Outline (plan T21, phase 7): the groups of an IrisScript file, navigation by click or Enter and never by an arrow key, the selection that follows the
/// caret, a refresh that keeps the expansion, the filter and the empty state.
/// </summary>
[TestClass]
public class OutlineTests
{
	private const string Script =
		"[Options]\r\nLoadCamera=ENABLED\r\n\r\n"
		+ "#DEFINE FIRST 1\r\n"
		+ "#INCLUDE \"extra.txt\"\r\n\r\n"
		+ "[Level]\r\nName=Jungle\r\nLevel=DATA\\JUNGLE,110\r\n\r\n"
		+ "[Level]\r\nName=Temple\r\nLevel=DATA\\TEMPLE,110\r\n";

	private static Task<StudioHarness> StartAsync(string script = Script)
		=> StudioHarness.StartAsync(gameVersion: TombLib.LevelData.TRVersion.Game.TRNG, seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), script);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "extra.txt"), "; extra\r\n");
		});

	private static string ScriptPath(StudioHarness studio)
		=> Path.Combine(studio.ScriptFolder, "Script.txt");

	private static async Task<OutlineViewModel> OpenAsync(StudioHarness studio)
	{
		var outline = studio.Services.GetRequiredService<OutlineViewModel>();

		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(ScriptPath(studio));

		await WpfTestHost.WaitUntilAsync(() => !outline.IsEmpty, "the outline is filled");
		await outline.RefreshAsync();

		return outline;
	}

	[TestMethod]
	public void AIrisScriptFile_ShowsItsGroups_OpenAndInTheOrderOfWinForms_AndEmptyGroupsAreLeftOut() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);

		string[] roots = [.. outline.Tree.Roots.Select(static root => root.Label)];

		CollectionAssert.AreEqual(new[] { "Sections", "Levels", "Includes", "Defines" }, roots, "roots: " + string.Join(",", roots));

		IReadOnlyList<string> labels = outline.Tree.GetVisibleLabels();

		Assert.IsTrue(labels.Count > 4, "The groups open by themselves.");
		CollectionAssert.Contains(labels.ToList(), "Jungle");
		CollectionAssert.Contains(labels.ToList(), "Temple");

		// A file with no include and no define has no such groups.
		await using StudioHarness plain = await StartAsync("[Options]\r\nLoadCamera=ENABLED\r\n");

		OutlineViewModel plainOutline = await OpenAsync(plain);

		CollectionAssert.AreEqual(new[] { "Sections" }, plainOutline.Tree.Roots.Select(static root => root.Label).ToArray());
	});

	[TestMethod]
	public void ARowThatIsActivated_GoesToItsPlace_AndASelectionByKeyNever() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = documents.ActiveView!;

		view.Editor.CaretOffset = 0;

		ResultNode temple = FindByLabel(outline, "Temple");

		// An arrow key only selects the row (a programmatic selection stands for it): the caret stays.
		outline.Tree.Controller.SelectKeys([temple.Key]);
		await Task.Delay(200);

		Assert.AreEqual(0, view.Editor.CaretOffset, "A selection does not navigate.");

		// Enter (the activation of the controller) goes there.
		outline.Tree.ActivateSelected();

		await WpfTestHost.WaitUntilAsync(() => view.Editor.CaretOffset > 0, "the editor goes to the symbol");
		Assert.IsTrue(view.Editor.Document.GetLineByOffset(view.Editor.CaretOffset).LineNumber >= 11, "On the line of the second level.");
	});

	[TestMethod]
	public void TheSelection_FollowsTheCaret_WithoutNavigating() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);
		ScriptEditorView view = studio.Services.GetRequiredService<DocumentSession>().ActiveView!;
		ResultNode jungle = FindByLabel(outline, "Jungle");

		view.Editor.CaretOffset = view.Editor.Text.IndexOf("DATA\\JUNGLE", StringComparison.Ordinal);
		outline.FollowCaret();

		await WpfTestHost.WaitUntilAsync(() => outline.Tree.Controller.SelectedKeys.Count == 1 && outline.Tree.Controller.SelectedKeys[0] == jungle.Key, "the row of the level is selected");
		Assert.AreEqual(view.Editor.Text.IndexOf("DATA\\JUNGLE", StringComparison.Ordinal), view.Editor.CaretOffset, "The caret did not move.");
	});

	[TestMethod]
	public void ARefresh_KeepsTheExpansionAndTheSelection_BecauseARowIsKeyedByItsPlaceAndNotByItsOffsets() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);
		ScriptEditorView view = studio.Services.GetRequiredService<DocumentSession>().ActiveView!;

		outline.Tree.Controller.Collapse(outline.Tree.Roots.Single(static root => root.Label == "Includes").Key);

		string selected = FindByLabel(outline, "Temple").Key;

		outline.Tree.Controller.SelectKeys([selected]);
		view.Editor.CaretOffset = view.Editor.Text.IndexOf("TEMPLE", StringComparison.Ordinal);

		// Typing above everything moves every offset.
		view.Editor.Document.Insert(0, "; a comment line that moves every offset\r\n");

		await outline.RefreshAsync();

		Assert.IsFalse(outline.Tree.Controller.GetRows(0, outline.Tree.Controller.RowCount).Any(static row => row.Descriptor.Label == "extra.txt"), "The closed group stays closed.");
		CollectionAssert.AreEqual(new[] { selected }, outline.Tree.Controller.SelectedKeys.ToArray(), "The selection stays on the same symbol.");
		Assert.IsNotNull(outline.Tree.Find(selected));
	});

	[TestMethod]
	public void TheFilter_KeepsTheMatchesAndTheGroupsAboveThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);

		outline.Tree.Controller.SetFilterText("Jungle");

		string[] labels = [.. outline.Tree.GetVisibleLabels()];

		CollectionAssert.Contains(labels, "Jungle");
		CollectionAssert.Contains(labels, "Levels");
		CollectionAssert.DoesNotContain(labels, "Temple");

		outline.Tree.Controller.ClearFilter();

		CollectionAssert.Contains(outline.Tree.GetVisibleLabels().ToArray(), "Temple");
	});

	[TestMethod]
	public void ANullAnswerForAnotherDocument_ClearsTheRowsOfTheOneBefore() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.IsTrue(outline.Tree.Roots.Count > 0);

		// Another document whose provider has no answer (the Lua provider while its server is silent): the tree is shared by every document, so the rows of the script would
		// send the user to another file. The view model clears them itself: the snapshot of a new session is not current until its first answer, so a silent provider gives no
		// snapshot at all, and without the rule of the view model the rows would stay.
		EditorTab other = (await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "extra.txt")))!;

		DocumentSession.GetView(other)!.Attach(other.DocumentUri, new LanguageFeatures { DocumentSymbols = new SilentSymbols() });
		await outline.RefreshAsync();

		Assert.AreEqual(0, outline.Tree.Roots.Count, "The rows of the previous document are gone.");
	});

	[TestMethod]
	public void ANullAnswerForTheDocumentOnShow_KeepsItsRows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);
		EditorTab script = (await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(ScriptPath(studio)))!;
		int rows = outline.Tree.Roots.Count;

		Assert.IsTrue(rows > 0);

		// The same document, whose provider has no answer now (a server that restarted): the rows are the ones of this document, so they stay for the moment. The new session of the
		// view has no current snapshot before its first answer, so the answer that the outline gets is null.
		DocumentSession.GetView(script)!.Attach(script.DocumentUri, new LanguageFeatures { DocumentSymbols = new SilentSymbols() });
		await outline.RefreshAsync();

		Assert.AreEqual(rows, outline.Tree.Roots.Count, "The rows of the document on show are kept.");
	});

	[TestMethod]
	public void WithNoDocument_TheOutlineIsEmpty_AndSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var outline = studio.Services.GetRequiredService<OutlineViewModel>();

		// The session restore opened the main script; closing it leaves nothing to outline.
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		foreach (var tab in documents.Layout.Groups.SelectMany(static group => group.Tabs).ToList())
			documents.Layout.Remove(tab);

		await WpfTestHost.WaitUntilAsync(() => outline.IsEmpty, "the outline is empty");

		Assert.AreEqual(0, outline.Tree.Roots.Count);
		StringAssert.Contains(outline.EmptyText, "no outline");
	});

	[TestMethod]
	public void TheCommands_ExpandAndCollapseEveryRow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		OutlineViewModel outline = await OpenAsync(studio);

		outline.Tree.CollapseAll();

		CollectionAssert.AreEqual(new[] { "Sections", "Levels", "Includes", "Defines" }, outline.Tree.GetVisibleLabels().ToArray());

		await outline.Tree.ExpandAllAsync();

		Assert.IsTrue(outline.Tree.GetVisibleLabels().Count > 4);
	});

	[TestMethod]
	public void TheStudioHostsTheOutlinePane_WithItsToolbarAndFilter() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var contributor = studio.Services.GetServices<TombIDE.ScriptingStudio.Workbench.Panes.IStudioPaneContributor>().Single(static c => c.PaneId == TombIDE.ScriptingStudio.Workbench.Panes.StudioPaneIds.Outline);

		var content = (Grid)contributor.CreateContent();
		var tree = content.Children.OfType<ResultTreeView>().Single();

		Assert.IsTrue(tree.ActivatesOnClick, "A click on a row navigates.");
		Assert.AreEqual(2, tree.Children.OfType<UIElement>().Count(static child => child is ToolBar or TextBox), "The toolbar and the filter box.");
		await Task.CompletedTask;
	});

	private static ResultNode FindByLabel(OutlineViewModel outline, string label)
		=> Flatten(outline.Tree.Roots).First(node => node.Label == label);

	private static IEnumerable<ResultNode> Flatten(IEnumerable<ResultNode> nodes)
	{
		foreach (ResultNode node in nodes)
		{
			yield return node;

			foreach (ResultNode child in Flatten(node.Children))
				yield return child;
		}
	}

	// A provider that never has an answer, as the Lua provider is while its server does not answer.
	private sealed class SilentSymbols : IDocumentSymbolProvider
	{
		public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<DocumentSymbol>?>(null);
	}
}
