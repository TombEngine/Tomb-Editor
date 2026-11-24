using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using System.Text;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Editing;

/// <summary>
/// The pass that a save of the user makes over the text (owner feedback 2, Q8): the trim of trailing whitespace and the final newline, from the settings and from the
/// <c>.editorconfig</c> of the file, never for an autosave, and never a change of the line endings.
/// </summary>
[TestClass]
public class SavePassTests
{
	private const string Messy = "first   \r\nsecond\t\r\nthird";

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllBytes(Path.Combine(studio.Root, "Messy.txt"), Encoding.ASCII.GetBytes(Messy));
		File.WriteAllBytes(Path.Combine(studio.Root, "Lf.txt"), Encoding.ASCII.GetBytes("a  \nb"));
	}

	private static async Task<(ScriptEditorView View, DocumentSession Documents)> OpenAsync(StudioHarness studio, string name, int caretLine = 3)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		ScriptEditorView view = documents.ActiveView!;

		// The caret goes to a line that the tests do not look at, so the trim has no line to spare.
		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(Math.Min(caretLine, view.Editor.Document.LineCount)).Offset;

		// The editor must have unsaved text for a save to write anything.
		view.Editor.Document.Insert(view.Editor.Document.TextLength, "!");

		return (view, documents);
	}

	private static string FileText(StudioHarness studio, string name)
		=> Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(studio.Root, name)));

	[TestMethod]
	public void ByDefault_ASaveChangesNothingButTheText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		Assert.AreEqual(Messy + "!", FileText(studio, "Messy.txt"));
	});

	[TestMethod]
	public void TheSettings_TrimTheLinesAndEndTheFile_ExceptTheLineOfTheCaret() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt", caretLine: 2);

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);

		// The caret sits in line 2, so its space is the one the user may just have typed.
		Assert.AreEqual("first\r\nsecond\t\r\nthird!\r\n", FileText(studio, "Messy.txt"), "The endings are the ones of the file: the inserted one is CRLF.");
		Assert.AreEqual("first\r\nsecond\t\r\nthird!\r\n", view.Editor.Text, "The editor shows what was written.");

		view.Editor.Undo();

		Assert.AreEqual("first   \r\nsecond\t\r\nthird!", view.Editor.Text, "One undo takes the whole pass back.");
	});

	[TestMethod]
	public void ALfFile_KeepsItsEndings_AndGetsALfFinalNewline() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Lf.txt", caretLine: 2);

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		Assert.AreEqual("a\nb!\n", FileText(studio, "Lf.txt"));
	});

	[TestMethod]
	public void TheEditorConfigOfTheFile_DecidesWhereItSetsAThing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		// The settings say yes to both; the .editorconfig says no to the trim for Messy.txt only, and says nothing about the final newline.
		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		File.WriteAllText(Path.Combine(studio.Root, ".editorconfig"), "root = true\r\n[Messy.txt]\r\ntrim_trailing_whitespace = false\r\n");

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		Assert.AreEqual("first   \r\nsecond\t\r\nthird!\r\n", FileText(studio, "Messy.txt"), "No trim where the file says no; the final newline still comes from the setting.");
	});

	[TestMethod]
	public void TheEditorConfig_CanAskForThePassWhenTheSettingsDoNot() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		File.WriteAllText(Path.Combine(studio.Root, ".editorconfig"), "root = true\r\n[*.txt]\r\ntrim_trailing_whitespace = true\r\ninsert_final_newline = true\r\nend_of_line = lf\r\n");

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		Assert.AreEqual("first\r\nsecond\r\nthird!\r\n", FileText(studio, "Messy.txt"), "The end_of_line of the file is not applied: a save never changes the endings.");
	});

	[TestMethod]
	public void AnAutosaveAndAnAutomation_NeverMakeThePass() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!, DocumentSaveOrigin.Autosave)).Succeeded);
		Assert.AreEqual(Messy + "!", FileText(studio, "Messy.txt"));

		// An automation (an agent that saves the open document) leaves the text as it is, too.
		view.Editor.Document.Insert(view.Editor.Document.TextLength, "?");

		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!, DocumentSaveOrigin.Automation)).Succeeded);
		Assert.AreEqual(Messy + "!?", FileText(studio, "Messy.txt"));
	});

	[TestMethod]
	public void SaveWithEncoding_MakesThePassToo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue(studio.Services.GetRequiredService<DocumentEncodingService>().TryGetFormat(view.DocumentUri!, out TextFileFormat format));
		Assert.IsTrue((await documents.SaveWithFormatAsync(view.DocumentUri!, format)).Succeeded);
		Assert.AreEqual("first\r\nsecond\r\nthird!\r\n", FileText(studio, "Messy.txt"), "Save with Encoding is a save of the user.");
	});

	[TestMethod]
	public void SaveAs_ReadsTheEditorConfigOfTheNewPlace() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		string folder = Path.Combine(studio.Root, "Out");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, ".editorconfig"), "root = true\r\n[*.txt]\r\ntrim_trailing_whitespace = true\r\n");

		(ScriptEditorView view, DocumentSession documents) = await OpenAsync(studio, "Messy.txt");

		Assert.IsTrue((await documents.SaveAsAsync(view.DocumentUri!, Path.Combine(folder, "Moved.txt"))).Succeeded);
		Assert.AreEqual("first\r\nsecond\r\nthird!", Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(folder, "Moved.txt"))), "The .editorconfig of the folder of the new file applies, not the one of the old folder (there is none).");
	});

	[TestMethod]
	public void TheLineOfTheCaretOfEveryEditorOfTheDocument_KeepsItsSpaces() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Four.txt");

		File.WriteAllText(path, "a  \r\nb  \r\nc  \r\nd  \r\n");
		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);

		// Two editors of one file: the first one moves to a group of its own, and the file opens again in the group it left.
		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		EditorTab first = (await documents.OpenAsync(path))!;
		EditorGroup original = first.Group!;

		_ = documents.Layout.MoveToNewGroup(first, original, EditorSplitKind.Right);

		EditorTab second = (await documents.OpenAsync(path, original))!;
		ScriptEditorView firstView = DocumentSession.ViewOf(first)!;
		ScriptEditorView secondView = DocumentSession.ViewOf(second)!;

		Assert.AreNotSame(firstView, secondView, "The file has two editors.");

		firstView.Editor.Document.Insert(0, "!");

		_ = await documents.Coordinator.PublishPendingEditsAsync(firstView.DocumentUri!);
		await WpfTestHost.WaitUntilAsync(() => secondView.Editor.Text == firstView.Editor.Text, "the second editor to follow");

		// The user types in the second editor, at the end of line 3; the first editor has its caret in line 1.
		firstView.Editor.CaretOffset = firstView.Editor.Document.GetLineByNumber(1).EndOffset;
		secondView.Editor.CaretOffset = secondView.Editor.Document.GetLineByNumber(3).EndOffset;
		documents.Layout.Activate(second);

		Assert.AreSame(secondView, documents.ActiveView);
		Assert.IsTrue((await documents.SaveAsync(secondView.DocumentUri!)).Succeeded);
		Assert.AreEqual("!a  \r\nb\r\nc  \r\nd\r\n", File.ReadAllText(path), "The lines of both carets keep their spaces; the others are trimmed.");
	});

	[TestMethod]
	public void TheOptions_AreDeclaredOffByDefault_InTheSavingGroup()
	{
		Assert.IsFalse(EditorSettings.TrimTrailingWhitespaceOnSave.Default);
		Assert.IsFalse(EditorSettings.InsertFinalNewlineOnSave.Default);
		Assert.AreEqual("Editor/Saving", EditorSettings.TrimTrailingWhitespaceOnSave.Category);
		Assert.AreEqual("Editor/Saving", EditorSettings.InsertFinalNewlineOnSave.Category);
		Assert.IsTrue(EditorSettings.All.Contains(EditorSettings.TrimTrailingWhitespaceOnSave));
		Assert.IsTrue(EditorSettings.All.Contains(EditorSettings.InsertFinalNewlineOnSave));
	}
}
