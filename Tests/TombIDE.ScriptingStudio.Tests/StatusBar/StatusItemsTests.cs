using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.StatusBar;

/// <summary>
/// The other items of the status bar in the style of VS Code (owner feedback 2, Q6): the row and column open Go to Line, the selection reads "(12 selected)", and the line ending
/// item shows LF, CRLF or Mixed and converts the text.
/// </summary>
[TestClass]
public class StatusItemsTests
{
	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllBytes(Path.Combine(studio.Root, "Crlf.txt"), "one\r\ntwo\r\nthree\r\n"u8.ToArray());
		File.WriteAllBytes(Path.Combine(studio.Root, "Lf.txt"), "one\ntwo\nthree\n"u8.ToArray());
		File.WriteAllBytes(Path.Combine(studio.Root, "Mixed.txt"), "one\r\ntwo\nthree\r\n"u8.ToArray());
		File.WriteAllBytes(Path.Combine(studio.Root, "OneLine.txt"), "one"u8.ToArray());
	}

	private static Button LineEndingOf(StudioHarness studio)
		=> studio.Services.GetRequiredService<LineEndingStatusContributor>().Button;

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string name)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		return documents.ActiveView!;
	}

	private static async Task ClickAsync(MenuItem item)
	{
		item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

		await Task.Delay(250);
	}

	[TestMethod]
	public void TheLineEndingItem_IsASegmentBehindTheEncoding_AndNamesTheEndingOfTheActiveFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		Button item = LineEndingOf(studio);

		Assert.AreSame(item, studio.Services.GetRequiredService<StatusBarService>().Right.Single(static segment => segment.Id == "lineEnding").Content);

		_ = await OpenAsync(studio, "Crlf.txt");

		Assert.AreEqual("CRLF", item.Content);

		_ = await OpenAsync(studio, "Lf.txt");

		Assert.AreEqual("LF", item.Content);

		_ = await OpenAsync(studio, "Mixed.txt");

		Assert.AreEqual("Mixed", item.Content);
		StringAssert.Contains((string)item.ToolTip, "differ");

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		Assert.AreEqual(Visibility.Collapsed, item.Visibility);
	});

	[TestMethod]
	public void TheMenu_OffersLfAndCrlf_AndMarksTheOneThatIsInUse() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		_ = await OpenAsync(studio, "Lf.txt");

		ContextMenu menu = studio.Services.GetRequiredService<LineEndingStatusContributor>().CreateMenu()!;
		MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];

		CollectionAssert.AreEqual(new[] { "LF", "CRLF" }, items.Select(static item => (string)item.Header).ToArray());
		Assert.IsTrue(items[0].IsChecked);
		Assert.IsFalse(items[1].IsChecked);
	});

	[TestMethod]
	public void ChoosingAnEnding_ConvertsTheText_InOneUndoStep_AndTheFileIsSavedWithIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Mixed.txt");
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		Button item = LineEndingOf(studio);

		await ClickAsync(studio.Services.GetRequiredService<LineEndingStatusContributor>().CreateMenu()!.Items.OfType<MenuItem>().First(static entry => (string)entry.Header == "LF"));

		Assert.AreEqual("one\ntwo\nthree\n", view.Editor.Text);
		Assert.AreEqual("LF", item.Content);

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		CollectionAssert.AreEqual("one\ntwo\nthree\n"u8.ToArray(), File.ReadAllBytes(Path.Combine(studio.Root, "Mixed.txt")), "The file is written with the ending that was chosen.");

		view.Editor.Undo();

		Assert.AreEqual("one\r\ntwo\nthree\r\n", view.Editor.Text, "One undo takes the whole conversion back.");

		await ClickAsync(studio.Services.GetRequiredService<LineEndingStatusContributor>().CreateMenu()!.Items.OfType<MenuItem>().First(static entry => (string)entry.Header == "CRLF"));

		Assert.AreEqual("one\r\ntwo\r\nthree\r\n", view.Editor.Text);
		Assert.AreEqual("CRLF", item.Content);
	});

	[TestMethod]
	public void ATextWithNoLineEndingYet_TakesTheChoiceForItsFirstNewLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "OneLine.txt");

		await ClickAsync(studio.Services.GetRequiredService<LineEndingStatusContributor>().CreateMenu()!.Items.OfType<MenuItem>().First(static entry => (string)entry.Header == "LF"));

		Assert.AreEqual("one", view.Editor.Text, "There is nothing to convert.");

		view.Editor.Document.Insert(3, "\nnext");

		await Task.Delay(250);
		Assert.IsTrue((await studio.Services.GetRequiredService<DocumentSession>().SaveAsync(view.DocumentUri!)).Succeeded);

		CollectionAssert.AreEqual("one\nnext"u8.ToArray(), File.ReadAllBytes(Path.Combine(studio.Root, "OneLine.txt")));
	});

	[TestMethod]
	public void SeveralChoicesForATextWithNoLineEndingYet_LeaveTheLastOneInForce() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "OneLine.txt");
		var lineEndings = studio.Services.GetRequiredService<LineEndingService>();
		var editor = view.Editor.GetCodeEditor();

		Assert.IsNull(editor.ChosenLineTerminator);

		foreach (LineTerminatorStyle style in new[] { LineTerminatorStyle.Lf, LineTerminatorStyle.CrLf, LineTerminatorStyle.Lf })
		{
			Assert.IsFalse(await lineEndings.ConvertAsync(view, style), "There is nothing to convert.");
			Assert.AreEqual(style.ToTerminator(), editor.ChosenLineTerminator, "The choice replaces the one before it.");
		}
	});

	[TestMethod]
	public void TheRowAndColumn_AreAButton_ThatRunsGoToLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var position = (Button)studio.Services.GetRequiredService<StatusBarService>().Left.Single(static segment => segment.Id == "position").Content;
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var ran = new List<string>();

		commands.CommandRunCompleted += (_, e) => ran.Add(e.Request.CommandId);

		_ = await OpenAsync(studio, "Crlf.txt");

		Assert.AreEqual("Go to Line...", position.ToolTip);

		position.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		await WpfTestHost.WaitUntilAsync(() => ran.Contains(PaletteModes.Line.CommandId), "Go to Line to run");
	});

	[TestMethod]
	public void TheSelection_ReadsLikeVsCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var selection = (TextBlock)studio.Services.GetRequiredService<StatusBarService>().Left.Single(static segment => segment.Id == "selection").Content;
		ScriptEditorView view = await OpenAsync(studio, "Crlf.txt");

		view.Editor.Select(0, 12);

		Assert.AreEqual("(12 selected)", selection.Text);
		Assert.AreEqual(Visibility.Visible, selection.Visibility);
	});
}
