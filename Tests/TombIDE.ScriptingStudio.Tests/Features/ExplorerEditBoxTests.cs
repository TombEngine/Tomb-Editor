using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.TreeList.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The inline create and rename box of the File Explorer (F74): its text starts where the label text of an ordinary row starts, and the box does not reach into the icon.
/// The box takes its padding from the template of the tree, which wins over the TextBox style of DarkUI (padding 3), so the inset of its text is the library's 4 px.
/// </summary>
[TestClass]
public class ExplorerEditBoxTests
{
	[TestMethod]
	[DataRow(Theme.Dark)]
	[DataRow(Theme.Black)]
	[DataRow(Theme.Light)]
	[DataRow(Theme.WinRoomEdit)]
	public void TheTextOfTheBox_StartsAtTheLabelOfAnOrdinaryRow_AtDepthZeroAndTwo_AndTheBoxStaysOutOfTheIcon(Theme theme) => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			ThemeManager.Apply(theme);

			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: static studio =>
				{
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "x");
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "x");
					_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Backup", "Inner", "Deep"));
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Backup", "Inner", "Deep", "Notes.txt"), "x");
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Backup", "Inner", "Plain.txt"), "x");
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Backup", "Spare.txt"), "x");
				},
				show: false);

			var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
			var view = new ExplorerView(explorer, studio.Services.GetRequiredService<StudioSurfaceHost>());
			var window = new Window { Content = view, Width = 320, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			window.Show();

			// Half a pixel, or one device pixel where the display is scaled down (the text is placed on device pixels).
			double tolerance = Math.Max(0.5, 1.0 / VisualTreeHelper.GetDpi(window).DpiScaleX);

			try
			{
				string backup = Path.Combine(studio.ScriptFolder, "Backup");
				string inner = Path.Combine(backup, "Inner");

				explorer.ShowAllFiles = true;

				await WpfTestHost.WaitUntilAsync(() => explorer.Controller.RowCount > 0, "the tree is read");
				await explorer.Controller.ExpandAsync(backup);
				await explorer.Controller.ExpandAsync(inner);
				await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Plain.txt"), "the folders are open: " + string.Join(", ", Labels(explorer)));

				var tree = (TreeListView)view.Tree.Content;

				WpfTestHost.Flush();
				window.UpdateLayout();

				// A new folder under a folder, as in the owner screenshot of F74.
				explorer.Controller.SelectKeys([backup]);
				Assert.IsTrue(await explorer.BeginCreateAsync(isFolder: true), "create under Backup");
				await WpfTestHost.WaitUntilAsync(() => BoxIsOpen(tree), "the create box opens under Backup");
				Box(tree).Text = "eeeeeee";
				WpfTestHost.Flush();
				_ = ThemeTestKit.Render(view, view.ActualWidth, view.ActualHeight, "explorer-new-folder", theme);
				explorer.Controller.CancelEdit();
				WpfTestHost.Flush();
				window.UpdateLayout();

				// Depth 0: the rename of a folder and the new file in the root, against the label of a file of the root.
				double rootLabel = LabelX(tree, "English.txt");

				explorer.Controller.SelectKeys([backup]);
				Assert.IsTrue(explorer.BeginRename(), "rename at depth 0");
				await WpfTestHost.WaitUntilAsync(() => BoxIsOpen(tree), "the rename box opens");
				Assert.AreEqual(rootLabel, TextX(tree), tolerance, $"{theme}: the rename box at depth 0.");
				AssertOutOfTheIcon(tree);
				explorer.Controller.CancelEdit();

				explorer.Controller.SelectKeys([Path.Combine(studio.ScriptFolder, "Script.txt")]);
				Assert.IsTrue(await explorer.BeginCreateAsync(isFolder: false), "create at depth 0");
				await WpfTestHost.WaitUntilAsync(() => BoxIsOpen(tree), "the create box opens");
				Assert.AreEqual(rootLabel, TextX(tree), tolerance, $"{theme}: the create box at depth 0.");
				explorer.Controller.CancelEdit();

				// Depth 2: the rename of a folder and the new folder in a folder of depth 1, against the label of a file at depth 2.
				double deepLabel = LabelX(tree, "Plain.txt");

				Assert.IsTrue(deepLabel > rootLabel + 20.0, "The label of depth 2 is further right.");

				explorer.Controller.SelectKeys([Path.Combine(inner, "Deep")]);
				Assert.IsTrue(explorer.BeginRename(), "rename at depth 2");
				await WpfTestHost.WaitUntilAsync(() => BoxIsOpen(tree), "the rename box opens at depth 2");
				Assert.AreEqual(deepLabel, TextX(tree), tolerance, $"{theme}: the rename box at depth 2.");
				AssertOutOfTheIcon(tree);
				explorer.Controller.CancelEdit();

				explorer.Controller.SelectKeys([inner]);
				Assert.IsTrue(await explorer.BeginCreateAsync(isFolder: true), "create at depth 2");
				await WpfTestHost.WaitUntilAsync(() => BoxIsOpen(tree), "the create box opens at depth 2");
				Assert.AreEqual(deepLabel, TextX(tree), tolerance, $"{theme}: the create box at depth 2.");
				AssertOutOfTheIcon(tree);
				explorer.Controller.CancelEdit();
			}
			finally
			{
				window.Content = null;
				window.Close();
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	private static string[] Labels(ExplorerViewModel explorer)
		=> [.. explorer.Controller.GetRows(0, explorer.Controller.RowCount).Select(static row => row.Descriptor.Label)];

	private static bool BoxIsOpen(TreeListView tree)
	{
		WpfTestHost.Flush();

		return Box(tree) is { Visibility: Visibility.Visible, IsLoaded: true };
	}

	private static TextBox Box(TreeListView tree)
		=> (TextBox)tree.Template.FindName("PART_RenameInput", tree);

	// The x of the first character that the box draws, in the coordinates of the tree.
	private static double TextX(TreeListView tree)
	{
		TextBox box = Box(tree);
		Rect first = box.GetRectFromCharacterIndex(0);

		return box.TransformToAncestor(tree).Transform(new Point(first.Left + box.HorizontalOffset, 0.0)).X;
	}

	private static string LabelText(TreeListRowElement row)
		=> row.Template?.FindName("PART_Label", row) is Panel label ? string.Concat(label.FindVisualDescendants<TextBlock>().Select(static block => block.Text)) : string.Empty;

	// The x of the first character of the label of the row with this text, in the coordinates of the tree.
	private static double LabelX(TreeListView tree, string text)
	{
		foreach (TreeListRowElement row in tree.FindVisualDescendants<TreeListRowElement>())
		{
			if (LabelText(row) == text && ((Panel)row.Template.FindName("PART_Label", row)).FindVisualDescendants<TextBlock>().FirstOrDefault() is { } first)
				return first.TransformToAncestor(tree).Transform(new Point(first.Padding.Left, 0.0)).X;
		}

		throw new AssertFailedException($"No row shows {text}.");
	}

	// The box starts at or right of the right edge of the icon slot of the row that it edits (the row that the box lies on).
	private static void AssertOutOfTheIcon(TreeListView tree)
	{
		TextBox box = Box(tree);
		double boxLeft = box.TransformToAncestor(tree).Transform(new Point(0.0, 0.0)).X;
		double boxMiddle = box.TransformToAncestor(tree).Transform(new Point(0.0, box.ActualHeight / 2.0)).Y;
		bool checkedRow = false;

		foreach (TreeListRowElement row in tree.FindVisualDescendants<TreeListRowElement>())
		{
			Rect bounds = row.TransformToAncestor(tree).TransformBounds(new Rect(0.0, 0.0, row.ActualWidth, row.ActualHeight));

			if (boxMiddle < bounds.Top || boxMiddle >= bounds.Bottom || row.Template?.FindName("PART_Icon", row) is not FrameworkElement { ActualWidth: > 0.0 } icon)
				continue;

			double iconRight = icon.TransformToAncestor(tree).Transform(new Point(icon.ActualWidth, 0.0)).X;

			Assert.IsTrue(boxLeft >= iconRight - 0.01, $"The box starts at {boxLeft}, the icon of its row ends at {iconRight}.");

			checkedRow = true;
		}

		Assert.IsTrue(checkedRow, "The row of the box was not found.");
	}
}
