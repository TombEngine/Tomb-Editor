using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The edits of script files that leave their texts unsaved: every changed file has a tab in the end, nothing of the texts is on the disk, and one undo takes all of it back.
/// </summary>
[TestClass]
public class StudioUnsavedEditTests
{
	private const string Script = "[Level]\r\nName= Caves\r\n";
	private const string Strings = "[Strings]\r\nCaves\r\n";

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(PathOf(studio, "Script.txt"), Script);
				File.WriteAllText(PathOf(studio, "English.txt"), Strings);
				File.WriteAllText(PathOf(studio, "French.txt"), Strings);
			});

	private static string PathOf(StudioHarness studio, string file)
		=> Path.Combine(studio.ScriptFolder, file);

	private static DocumentUri UriOf(StudioHarness studio, string file)
		=> DocumentUri.FromLocalPath(PathOf(studio, file));

	private static DocumentSession Documents(StudioHarness studio)
		=> studio.Services.GetRequiredService<DocumentSession>();

	private static string? TextOf(StudioHarness studio, string file)
		=> DocumentSession.GetView(Documents(studio).Layout.FindTab(UriOf(studio, file)))?.Editor.Text;

	private static Task<StudioScriptEditReport> EditAsync(StudioHarness studio, params StudioScriptChange[] changes)
		=> studio.Services.GetRequiredService<StudioScripts>().EditAsync(new StudioScriptEdit("Change names", changes) { LeavesUnsaved = true });

	private static StudioReplaceText Rename(string file)
		=> new(file, new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 0)), "New ");

	[TestMethod]
	public void TheTextsStayUnsavedInTabs_AndOneUndoTakesAllOfThemBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();
		DocumentSession documents = Documents(studio);

		_ = await documents.Closer.CloseAllAsync();

		EditorTab front = (await documents.OpenAsync(PathOf(studio, "Script.txt"), editorId: TextStudioEditor.Id))!;
		StudioScriptEditReport report = await EditAsync(studio, Rename("Script.txt"), Rename("English.txt"), new StudioSetText("French.txt", "[Strings]\r\nGrottes\r\n"));

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true }, report);
		Assert.AreEqual("[Level]\r\nNew Name= Caves\r\n", TextOf(studio, "Script.txt"));
		Assert.AreEqual("[Strings]\r\nNew Caves\r\n", TextOf(studio, "English.txt"));
		Assert.AreEqual("[Strings]\r\nGrottes\r\n", TextOf(studio, "French.txt"));

		foreach (string file in new[] { "Script.txt", "English.txt", "French.txt" })
		{
			Assert.IsTrue(documents.IsModified(UriOf(studio, file)), file);
			Assert.AreEqual(file == "Script.txt" ? Script : Strings, File.ReadAllText(PathOf(studio, file)), file);
		}

		Assert.AreSame(front, documents.Layout.ActiveTab, "The user stays where they were.");

		UndoResult undone = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(UriOf(studio, "English.txt")));

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone + " " + undone.Exception);
		await WpfTestHost.WaitUntilAsync(() => TextOf(studio, "Script.txt") == Script && TextOf(studio, "English.txt") == Strings && TextOf(studio, "French.txt") == Strings, "the former texts");
		Assert.IsFalse(documents.IsModified(UriOf(studio, "French.txt")), "It is the text of the file again.");

		_ = await documents.Undo.RedoAsync(documents.Undo.GetOrCreateHistory(UriOf(studio, "English.txt")));
		await WpfTestHost.WaitUntilAsync(() => TextOf(studio, "French.txt") == "[Strings]\r\nGrottes\r\n" && TextOf(studio, "English.txt") == "[Strings]\r\nNew Caves\r\n", "the new texts");
		Assert.AreEqual(Strings, File.ReadAllText(PathOf(studio, "French.txt")));
	});

	[TestMethod]
	public void AnEditThatIsRefusedOrChangesNothing_OpensNoTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_ = await Documents(studio).Closer.CloseAllAsync();

		StudioScriptEditReport refused = await EditAsync(studio, Rename("Script.txt"), Rename("Missing.txt"));

		Assert.AreEqual((StudioScriptEditProblem.Missing, 1), (refused.Problem, refused.Change ?? -1));
		Assert.IsNull(TextOf(studio, "Script.txt"));

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None), await EditAsync(studio, new StudioSetText("Script.txt", Script)));
		Assert.IsNull(TextOf(studio, "Script.txt"));
	});

	[TestMethod]
	public void AFileThatCannotBeWritten_CanBeChanged_BecauseNothingIsWritten() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_ = await Documents(studio).Closer.CloseAllAsync();

		using (new FileStream(PathOf(studio, "English.txt"), FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			StudioScriptEditReport report = await EditAsync(studio, Rename("English.txt"));

			Assert.IsTrue(report.IsChanged, report.ToString());
			Assert.AreEqual("[Strings]\r\nNew Caves\r\n", TextOf(studio, "English.txt"));
		}
	});
}
