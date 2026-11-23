using Microsoft.Extensions.DependencyInjection;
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
