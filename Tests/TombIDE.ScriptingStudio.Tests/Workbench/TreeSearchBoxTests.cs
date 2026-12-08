using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The search box of the Outline and of the File Explorer is the one filter box of the tree (F62): the tree draws none, Control+F goes to the search box, and a filter that the
/// tree clears on its own (Escape in the list) clears the box too.
/// </summary>
[TestClass]
public class TreeSearchBoxTests
{
	[TestMethod]
	public void ControlF_AloneIsTheKeyThatGoesToTheSearchBox()
	{
		Assert.IsTrue(TreeSearchBoxLink.IsFindChord(Key.F, ModifierKeys.Control));

		Assert.IsFalse(TreeSearchBoxLink.IsFindChord(Key.F, ModifierKeys.None), "The letter alone is type-ahead.");
		Assert.IsFalse(TreeSearchBoxLink.IsFindChord(Key.F, ModifierKeys.Control | ModifierKeys.Shift), "Control+Shift+F is Find in Files.");
		Assert.IsFalse(TreeSearchBoxLink.IsFindChord(Key.F, ModifierKeys.Control | ModifierKeys.Alt));
		Assert.IsFalse(TreeSearchBoxLink.IsFindChord(Key.G, ModifierKeys.Control));
	}

	[TestMethod]
	public void TheOutline_DrawsNoFilterBoxOfItsOwn_AndItsSearchBoxFiltersTheTree() => WpfTestHost.RunAsync(async () =>
	{
		using var model = new ResultTreeModel(UiDispatcher.FromCurrent(), static _ => { });

		model.SetRoots([ResultNode.Leaf("a", "Alpha"), ResultNode.Leaf("b", "Beta"), ResultNode.Leaf("c", "Gamma")]);

		var view = new ResultTreeView(model, null, hasFilter: true, "Filter", "Clear", activatesOnClick: false);
		var box = view.FindVisualDescendants<SearchBox>().Single();
		var window = new Window { Content = view, Width = 320, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			Assert.IsFalse(view.Tree.IsFilterBoxEnabled, "The tree draws no filter box: the search box of the pane is the one.");

			box.Text = "Bet";

			await WpfTestHost.WaitUntilAsync(() => model.GetVisibleLabels().SequenceEqual(["Beta"]), "the typed text filters the rows");
			Assert.AreEqual("Bet", model.Controller.FilterText);

			// Escape in the list clears the filter of the tree only, so the box follows it.
			Assert.IsTrue(model.Controller.HandleKey(TreeListKeyKind.Escape, default, 10));

			await WpfTestHost.WaitUntilAsync(() => box.Text.Length == 0, "the search box is cleared with the filter");
			CollectionAssert.AreEqual(new[] { "Alpha", "Beta", "Gamma" }, model.GetVisibleLabels().ToArray());
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheExplorer_FollowsTheFilterOfItsTree_AndKeepsWhatIsTypedWhileTheFilterRuns() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "x");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), "x");
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false,
			show: false);

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		var view = new ExplorerView(explorer, studio.Services.GetRequiredService<StudioSurfaceHost>());
		var window = new Window { Content = view, Width = 320, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			await WpfTestHost.WaitUntilAsync(() => explorer.Controller.RowCount > 0, "the tree is read");

			var box = (SearchBox)view.FindName("Filter");
			var tree = view.FindVisualDescendants<TreeListView>().Single();

			Assert.IsFalse(tree.IsFilterBoxEnabled, "The tree draws no filter box: the search box of the pane is the one.");

			box.Text = "Str";

			await WpfTestHost.WaitUntilAsync(() => explorer.Controller.FilterText == "Str", "the typed text filters the tree");
			Assert.AreEqual("Str", explorer.FilterText, "The view model follows the box.");

			// More typing while the tree reports its state does not bring back the text that the filter started with.
			box.Text = "Stri";
			WpfTestHost.Flush();
			Assert.AreEqual("Stri", box.Text);

			await WpfTestHost.WaitUntilAsync(() => explorer.Controller.FilterText == "Stri", "the longer text is applied");

			// Escape in the list clears the filter of the tree only: the box and the view model follow.
			Assert.IsTrue(explorer.Controller.HandleKey(TreeListKeyKind.Escape, default, 10));

			await WpfTestHost.WaitUntilAsync(() => box.Text.Length == 0, "the search box is cleared with the filter");
			Assert.AreEqual(string.Empty, explorer.FilterText, "The empty state of the pane reads the filter of the view model.");
			Assert.IsNull(explorer.Controller.FilterText);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheLinkFocusesTheSearchBoxAndSelectsItsText_AsControlFDoes() => WpfTestHost.RunAsync(async () =>
	{
		using var model = new ResultTreeModel(UiDispatcher.FromCurrent(), static _ => { });
		var view = new ResultTreeView(model, null, hasFilter: true, "Filter", "Clear", activatesOnClick: false);
		var box = view.FindVisualDescendants<SearchBox>().Single();
		var window = new Window { Content = view, Width = 320, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false };

		window.Show();

		try
		{
			box.Text = "text";
			Assert.IsTrue(view.Tree.Focus());

			var link = TreeSearchBoxLink.Attach(view, view.Tree, model.Controller, box);

			link.FocusBox();

			Assert.IsTrue(box.IsKeyboardFocused || box.IsKeyboardFocusWithin, "The focus is in the search box.");
			Assert.AreEqual("text", box.SelectedText, "The text is selected, so typing replaces it.");
			await Task.CompletedTask;
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});
}
