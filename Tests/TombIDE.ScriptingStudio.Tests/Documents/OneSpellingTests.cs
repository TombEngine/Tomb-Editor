using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// A file of the script folder is known to the session by one spelling, the one of the workspace, at every place that makes a tab or finds one: a script folder on a junction has two
/// spellings for each file, and the real one must not make a second tab, or write the file behind the unsaved text of a tab.
/// </summary>
[TestClass]
public class OneSpellingTests
{
	// A studio whose project folder is spelled through a junction (the alias), over the real folder; both folders hold the file Inside.txt.
	private static async Task WithAliasAsync(Func<StudioHarness, string, string, Task> body)
	{
		string real = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string alias = real + "-alias";

		try
		{
			_ = Directory.CreateDirectory(Path.Combine(real, "Script"));
			File.WriteAllText(Path.Combine(real, "Script", "Inside.txt"), "on disk" + Environment.NewLine);
			JunctionHelper.Create(alias, real);

			await using StudioHarness studio = await StudioHarness.StartAsync(existingRoot: alias);

			await body(studio, real, alias);
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(real))
				Directory.Delete(real, recursive: true);
		}
	}

	private static int TabCount(DocumentSession documents)
		=> documents.Layout.Groups.SelectMany(static group => group.Tabs).Count();

	private static string DraftFolderOf(StudioHarness studio, string root)
		=> WorkspaceStateStore.CreateInUserData(root, studio.DraftsFolder, studio.Services.GetRequiredService<DocumentSession>().Identity.FileDefault).StateFolderPath;

	private static DocumentUri UriOf(string path)
		=> DocumentUri.FromLocalPath(path);

	[TestMethod]
	public void ASaveAsToTheRealSpelling_KeepsTheTabUnderTheSpellingOfTheWorkspace_SoAnOpenByTheAliasFindsIt() => WpfTestHost.RunAsync(() => WithAliasAsync(async (studio, real, _) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Inside.txt")) ?? throw new AssertFailedException("The file did not open.");

		DocumentSaveResult saved = await documents.SaveAsAsync(tab.DocumentUri, Path.Combine(real, "Script", "Copy.txt"));

		Assert.IsTrue(saved.Succeeded, saved.Reason);

		EditorTab again = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Copy.txt")) ?? throw new AssertFailedException("The file did not open again.");

		Assert.AreEqual(UriOf(Path.Combine(studio.ScriptFolder, "Copy.txt")), tab.DocumentUri, "The tab is keyed by the spelling of the workspace.");
		Assert.AreSame(tab, again);
		Assert.AreEqual(1, TabCount(documents));
	}));

	[TestMethod]
	public void ARenameToTheRealSpelling_KeepsTheTabUnderTheSpellingOfTheWorkspace_SoAnOpenByTheAliasFindsIt() => WpfTestHost.RunAsync(() => WithAliasAsync(async (studio, real, _) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Inside.txt")) ?? throw new AssertFailedException("The file did not open.");

		Assert.IsTrue(await documents.RenameAsync(tab.DocumentUri, Path.Combine(real, "Script", "Renamed.txt")), "The rename worked.");

		EditorTab again = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Renamed.txt")) ?? throw new AssertFailedException("The file did not open again.");

		Assert.AreEqual(UriOf(Path.Combine(studio.ScriptFolder, "Renamed.txt")), tab.DocumentUri, "The tab is keyed by the spelling of the workspace.");
		Assert.AreSame(tab, again);
		Assert.AreEqual(1, TabCount(documents));
	}));

	[TestMethod]
	public void AnEditThatNamesTheRealPath_GoesIntoTheUnsavedBufferOfTheAliasTab_AndNeverIntoTheFile() => WpfTestHost.RunAsync(() => WithAliasAsync(async (studio, real, _) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string realPath = Path.Combine(real, "Script", "Inside.txt");
		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Inside.txt")) ?? throw new AssertFailedException("The file did not open.");
		var editor = (DocumentSession.ViewOf(tab) ?? throw new AssertFailedException("The tab has no editor.")).Editor;

		// The user has typed and has not saved.
		editor.Document.Text = "in the buffer" + Environment.NewLine;

		var edit = new WorkspaceEdit([new TextDocumentEdit(UriOf(realPath), [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 2)), "IN")])]);
		DocumentEditResult result = await documents.ApplyEditAsync(edit, "probe");

		Assert.IsTrue(result.Succeeded, result.Failure);
		StringAssert.StartsWith(editor.Text, "IN the buffer", StringComparison.Ordinal);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The edit stays unsaved.");
		Assert.AreEqual("on disk" + Environment.NewLine, File.ReadAllText(realPath), "The file behind the unsaved text is never written.");
		Assert.AreEqual(1, TabCount(documents));
	}));

