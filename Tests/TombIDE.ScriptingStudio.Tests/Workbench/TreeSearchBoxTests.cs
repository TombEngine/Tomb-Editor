using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The search box of the Outline and of the File Explorer is the one filter box of the tree: the tree draws none, Control+F goes to the search box, and a filter that the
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
	public void ControlFInTheTree_MovesTheFocusIntoTheSearchBox_AndSelectsItsText() => WpfTestHost.Run(() =>
	{
		using Pane pane = new();

		pane.Box.Text = "text";
		pane.FocusTree();

		KeyEventArgs e = pane.PressControlF(pane.View.Tree);

		Assert.IsTrue(e.Handled, "The key is the pane's, so the window does not take it for another command.");
		Assert.IsTrue(pane.IsFocusInBox, "The focus is in the search box.");
		Assert.AreEqual("text", pane.Box.SelectedText, "The text is selected, so typing replaces it.");
	});

	[TestMethod]
	public void ControlFInTheRenameBoxOfARow_IsNotASearch() => WpfTestHost.Run(() =>
	{
		using Pane pane = new();

		TextBox rename = pane.View.Tree.FindVisualDescendants<TextBox>().First(static box => box.Name == "PART_RenameInput");

		pane.Box.Text = "text";
		pane.FocusTree();

		KeyEventArgs e = pane.PressControlF(rename);

		Assert.IsFalse(e.Handled, "The text in the rename box keeps the key.");
		Assert.IsFalse(pane.IsFocusInBox);
	});

	[TestMethod]
	public void ControlFOutsideThePane_IsLeftToTheWindow() => WpfTestHost.Run(() =>
	{
		using Pane pane = new();

		KeyEventArgs e = pane.PressControlF(pane.Neighbor);

		Assert.IsFalse(e.Handled, "A key of another part of the window is not the pane's.");
		Assert.IsFalse(pane.IsFocusInBox);
	});

	[TestMethod]
	public void ABeginFilterOfTheLibrary_LandsInTheSearchBox() => WpfTestHost.Run(() =>
	{
		using Pane pane = new();

		pane.Box.Text = "text";
		pane.FocusTree();

		pane.Model.Controller.BeginFilter();

		Assert.IsTrue(pane.IsFocusInBox, "The tree draws no filter box, so the request goes to the box of the pane.");
		Assert.AreEqual("text", pane.Box.SelectedText);
	});

	// An Outline pane in a window beside a button, and the key that the tests press.
	private sealed class Pane : IDisposable
	{
		private const int VkControl = 0x11;
		private const int VkLeftControl = 0xA2;

		public Pane()
		{
			Model = new ResultTreeModel(UiDispatcher.FromCurrent(), static _ => { });
			View = new ResultTreeView(Model, null, hasFilter: true, "Filter", "Clear", activatesOnClick: false);
			Box = View.FindVisualDescendants<SearchBox>().Single();
			Neighbor = new Button { Content = "Neighbor" };

			var grid = new Grid();

			grid.RowDefinitions.Add(new RowDefinition());
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			Grid.SetRow(Neighbor, 1);
			grid.Children.Add(View);
			grid.Children.Add(Neighbor);

			Window = new Window { Content = grid, Width = 320, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			Window.Show();
			Window.UpdateLayout();
		}

		public ResultTreeModel Model { get; }

		public ResultTreeView View { get; }

		public SearchBox Box { get; }

		public Button Neighbor { get; }

		public Window Window { get; }

		// The window is never activated (a test window must not take the foreground, and Windows refuses it to a background process while the user works
		// in another application), so the tests read the focus of the focus scope: the element that gets the keyboard focus when the window is active.
		public bool IsFocusInBox
			=> FocusManager.GetFocusedElement(FocusManager.GetFocusScope(Box)) is DependencyObject focused && (ReferenceEquals(focused, Box) || Box.IsAncestorOf(focused));

		public void FocusTree()
			=> FocusManager.SetFocusedElement(FocusManager.GetFocusScope(View.Tree), View.Tree);

		// Raises Control+F as a preview key press on an element, with the Control key held in the state of the thread (the pane reads the modifiers from the keyboard device).
		public KeyEventArgs PressControlF(UIElement source)
		{
			byte[] state = new byte[256];

			_ = GetKeyboardState(state);

			byte[] saved = (byte[])state.Clone();

			// WPF asks for the left key, and the generic one is what the state of an application keeps.
			state[VkControl] = 0x80;
			state[VkLeftControl] = 0x80;
			_ = SetKeyboardState(state);

			try
			{
				var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(source)!, 0, Key.F)
				{
					RoutedEvent = Keyboard.PreviewKeyDownEvent
				};

				source.RaiseEvent(e);

				return e;
			}
			finally
			{
				_ = SetKeyboardState(saved);
			}
		}

		public void Dispose()
		{
			Window.Content = null;
			Window.Close();
			Model.Dispose();
		}

		[DllImport("user32.dll")]
		private static extern bool GetKeyboardState(byte[] keyState);

		[DllImport("user32.dll")]
		private static extern bool SetKeyboardState(byte[] keyState);
	}
}
