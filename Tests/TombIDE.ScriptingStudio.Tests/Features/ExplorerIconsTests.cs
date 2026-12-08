using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.TreeList;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The icons of the File Explorer rows (plan D4): one icon for each kind of file, and the same image for the same kind, because the tree asks for every visible row each time it
/// draws.
/// </summary>
[TestClass]
public class ExplorerIconsTests
{
	private static TreeListRow RowOf(string iconKey, string path)
		=> new(0, path, TreeListRowKind.Item, 0, new TreeListItemDescriptor(System.IO.Path.GetFileName(path)) { IconKey = iconKey });

	[TestMethod]
	[DataRow("folder", @"C:\Script\Inc", "General/folder")]
	[DataRow("file", @"C:\Script\Script.txt", "Actions/generic_text")]
	[DataRow("file", @"C:\Script\Level.LUA", "Actions/TEN_lua")]
	[DataRow("file", @"C:\Script\gameflow.json5", "Misc/xml")]
	[DataRow("file", @"C:\Script\Readme", "Misc/file")]
	public void EachKindOfFile_GetsItsIcon(string iconKey, string path, string expected)
		=> Assert.AreEqual(expected, ExplorerIcons.Pick(iconKey, path).Path);

	[TestMethod]
	public void TheSameKind_GivesTheSameImage_AndARowWithNoIconKeyGivesNone()
		=> WpfTestHost.Run(() =>
		{
			object? first = ExplorerIcons.Create(RowOf("file", @"C:\Script\Script.txt"));
			object? second = ExplorerIcons.Create(RowOf("file", @"C:\Other\English.txt"));

			Assert.IsInstanceOfType(first, typeof(ImageSource));
			Assert.AreSame(first, second, "The image is cached by kind: nothing is built for each redraw.");
			Assert.AreNotSame(first, ExplorerIcons.Create(RowOf("folder", @"C:\Script\Inc")));
			Assert.IsNull(ExplorerIcons.Create(new TreeListRow(0, @"C:\x", TreeListRowKind.Item, 0, new TreeListItemDescriptor("x"))));
		});

	[TestMethod]
	public void ARowOfANewItem_ShowsTheDefaultIcon_AndTheIconOfTheTypedExtension()
	{
		var folder = new TreeListEditState(TreeListEditKind.Create, 1, IsContainer: true, "Docs.lua", default);
		TreeListEditState File(string text) => new(TreeListEditKind.Create, 1, IsContainer: false, text, default);

		Assert.AreEqual("General/folder", ExplorerIcons.PickNewItem(folder).Path, "A new folder has the folder icon, whatever its name looks like.");
		Assert.AreEqual("Misc/file", ExplorerIcons.PickNewItem(null).Path);
		Assert.AreEqual("Misc/file", ExplorerIcons.PickNewItem(File(string.Empty)).Path, "Nothing is typed yet: the default icon of a file.");
		Assert.AreEqual("Misc/file", ExplorerIcons.PickNewItem(File("level")).Path);
		Assert.AreEqual("Actions/TEN_lua", ExplorerIcons.PickNewItem(File("level.lua")).Path, "The extension brings the icon of the engine script.");
		Assert.AreEqual("Actions/generic_text", ExplorerIcons.PickNewItem(File("notes.TXT")).Path);
		Assert.AreEqual("Misc/xml", ExplorerIcons.PickNewItem(File("data.json")).Path);
		Assert.AreEqual("Misc/file", ExplorerIcons.PickNewItem(File("level.")).Path, "A trailing dot is no extension.");

		var rename = new TreeListEditState(TreeListEditKind.Rename, 1, IsContainer: false, "level.lua", default);

		Assert.AreEqual("Misc/file", ExplorerIcons.PickNewItem(rename).Path, "A rename keeps the icon of its row: the typed name changes nothing.");
	}

	[TestMethod]
	public void TheTreeShowsTheIconOfTheTypedExtensionOnTheRowOfANewFile_AsItIsTyped() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "x");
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

			Assert.IsTrue(await explorer.BeginCreateAsync(isFolder: false), "The name of a new file is asked inline.");

			ImageSource file = IconSources.Load(new IconId("Misc", "file"));
			ImageSource lua = IconSources.Load(new IconId("Actions", "TEN_lua"));
			ImageSource text = IconSources.Load(new IconId("Actions", "generic_text"));
			ImageSource folder = IconSources.Load(new IconId("General", "folder"));

			await WpfTestHost.WaitUntilAsync(() => ShownIcons(view).Contains(file), "the row of the new file shows the default icon");

			explorer.Controller.SetEditText("level");
			WpfTestHost.Flush();
			CollectionAssert.Contains(ShownIcons(view), file, "No extension yet: the default icon stays.");

			explorer.Controller.SetEditText("level.lua");
			await WpfTestHost.WaitUntilAsync(() => ShownIcons(view).Count(icon => ReferenceEquals(icon, lua)) == 2, "the typed .lua brings the icon of the engine script to the new row (Gameflow.lua has it too)");

			explorer.Controller.SetEditText("level.txt");
			await WpfTestHost.WaitUntilAsync(() => ShownIcons(view).Contains(text) && ShownIcons(view).Count(icon => ReferenceEquals(icon, lua)) == 1, "the icon follows the extension as it changes");

			explorer.Controller.CancelEdit();

			Assert.IsTrue(await explorer.BeginCreateAsync(isFolder: true));
			await WpfTestHost.WaitUntilAsync(() => ShownIcons(view).Contains(folder), "the row of a new folder shows the folder icon");

			explorer.Controller.CancelEdit();
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	// The images that the icon places of the tree show now, one for each row on screen.
	private static List<object?> ShownIcons(ExplorerView view)
	{
		WpfTestHost.Flush();

		return [.. view.FindVisualDescendants<ContentPresenter>().Where(static presenter => presenter.Name == "PART_Icon").Select(static presenter => presenter.Content)];
	}
}
