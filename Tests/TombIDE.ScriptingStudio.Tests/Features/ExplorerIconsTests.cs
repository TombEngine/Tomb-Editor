using Nickelony.Toolkit.TreeList;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Icons;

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
}
