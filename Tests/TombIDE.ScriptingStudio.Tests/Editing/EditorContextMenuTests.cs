using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Editing;

/// <summary>
/// The context menu of the text editor (plan T47e, parity inventory 1c): the entries of WinForms, as commands of the surface.
/// </summary>
[TestClass]
public class EditorContextMenuTests
{
	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n\r\n[Options]\r\nFPS=1\r\n");
			File.WriteAllText(Path.Combine(studio.Root, "Notes.md"), "notes\r\n");
		});

	private static string[] Ids(IEnumerable<string?> ids)
		=> [.. ids.Select(static id => id ?? "-")];

	[TestMethod]
	public void AClassicScriptEditor_ShowsTheEntriesOfWinForms_AsCommands() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var menus = studio.Services.GetRequiredService<EditorContextMenus>();
		ScriptEditorView script = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;

		CollectionAssert.AreEqual(
			new[] { "edit.cut", "edit.copy", "edit.paste", "-", "document.commentLines", "document.uncommentLines", "-", "edit.toggleBookmark", "-", "classicScript.typeFirstAvailableId", "classicScript.newInclude" },
			Ids(menus.CommandIdsOf(script)));
		Assert.IsInstanceOfType(script.Editor.ContextMenu, typeof(ContextMenu), "The editor shows the menu of the surface.");
	});

	[TestMethod]
	public void APlainTextEditor_ShowsNoCommentCommands_AndNoLanguageEntries() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var menus = studio.Services.GetRequiredService<EditorContextMenus>();
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.md")))!;

		CollectionAssert.AreEqual(new[] { "edit.cut", "edit.copy", "edit.paste", "-", "edit.toggleBookmark" }, Ids(menus.CommandIdsOf(DocumentSession.ViewOf(notes)!)));
	});

	[TestMethod]
	public void TheCommentAndBookmarkCommands_ActOnTheLineOfTheCaret() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView script = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;

		script.Editor.CaretOffset = script.Editor.Text.IndexOf("FPS", StringComparison.Ordinal);

		_ = await commands.RunAsync(new CommandRunRequest("document.commentLines"));

		Assert.IsTrue(script.Editor.Text.Contains(";", StringComparison.Ordinal), "The line has a line comment now.");

		_ = await commands.RunAsync(new CommandRunRequest("document.uncommentLines"));

		StringAssert.Contains(script.Editor.Text, "\r\nFPS=1");
		Assert.IsFalse(script.Editor.Text.Contains(';', StringComparison.Ordinal));

		_ = await commands.RunAsync(new CommandRunRequest("edit.toggleBookmark"));

		Assert.AreEqual(1, script.BookmarkedLines.Count);

		_ = await commands.RunAsync(new CommandRunRequest("edit.toggleBookmark"));

		Assert.AreEqual(0, script.BookmarkedLines.Count);
	});

	[TestMethod]
	public void TheCommentCommands_AreUnavailableInAPlainTextFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.md"));

		Assert.IsFalse(commands.CanRun("document.commentLines"));
		Assert.IsTrue(commands.CanRun("edit.toggleBookmark"));
	});
}
