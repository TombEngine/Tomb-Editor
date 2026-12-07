using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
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
	public void AIrisScriptEditor_ShowsTheEntriesOfWinForms_AsCommands() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var menus = studio.Services.GetRequiredService<EditorContextMenus>();
		ScriptEditorView script = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		// The order of Visual Studio Code: the navigation, rename and format, the clipboard, the comments, the bookmark and the lookup, what the language adds, the command palette.
		CollectionAssert.AreEqual(
			new[]
			{
				"edit.goToDefinition", "edit.goToTypeDefinition", "edit.goToImplementation", "edit.findReferences", "-",
				"edit.rename", "document.reindent", "-",
				"edit.cut", "edit.copy", "edit.paste", "-",
				"document.commentLines", "document.uncommentLines", "-",
				"edit.toggleBookmark", "edit.lookUpInCatalog", "-",
				"irisScript.typeFirstAvailableId", "irisScript.newInclude", "-",
				"palette.commands"
			},
			Ids(menus.CommandIdsOf(script)));
		Assert.IsInstanceOfType(script.Editor.ContextMenu, typeof(ContextMenu), "The editor shows the menu of the surface.");
	});

	[TestMethod]
	public void APlainTextEditor_HidesWhatItsLanguageCanNeverDo_AndHasNoLanguageEntries() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var menus = studio.Services.GetRequiredService<EditorContextMenus>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.md")))!;

		// One list serves every language; the menu hides the commands that the language cannot run, and the separators around them.
		Assert.IsFalse(Ids(menus.CommandIdsOf(DocumentSession.GetView(notes)!)).Any(static id => id.StartsWith("irisScript.", StringComparison.Ordinal)), "No entry of another language.");

		foreach (string id in new[] { "edit.goToDefinition", "edit.goToTypeDefinition", "edit.goToImplementation", "edit.findReferences", "edit.rename", "document.reindent", "document.commentLines", "document.uncommentLines", "edit.lookUpInCatalog" })
			Assert.IsFalse(commands.Runner.IsSupported(id), $"{id} is hidden for a plain text file.");

		foreach (string id in new[] { "edit.cut", "edit.copy", "edit.paste", "edit.toggleBookmark", "palette.commands" })
			Assert.IsTrue(commands.Runner.IsSupported(id), $"{id} is in every menu.");

		// The same commands are supported by the IrisScript file of the project.
		documents.Layout.Activate(documents.Layout.Groups.SelectMany(static group => group.Tabs).First(static tab => DocumentSession.GetTitle(tab) == "Script.txt"));

		foreach (string id in new[] { "edit.goToDefinition", "document.reindent", "document.commentLines", "edit.lookUpInCatalog" })
			Assert.IsTrue(commands.Runner.IsSupported(id), $"{id} is shown for an IrisScript file.");

		foreach (string id in new[] { "edit.goToTypeDefinition", "edit.findReferences", "edit.rename" })
			Assert.IsFalse(commands.Runner.IsSupported(id), $"{id} is hidden for an IrisScript file, which has no such provider.");
	});

	[TestMethod]
	public void TheCommentAndBookmarkCommands_ActOnTheLineOfTheCaret() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView script = DocumentSession.GetView(documents.Layout.ActiveTab)!;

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
