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

	[TestMethod]
	public void ARenameFileOfAnEdit_ThatNamesTheRealSpelling_LandsUnderTheSpellingOfTheWorkspace_AndTheTabFollows() => WpfTestHost.RunAsync(() => WithAliasAsync(async (studio, real, _) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Inside.txt")) ?? throw new AssertFailedException("The file did not open.");

		// The folder of both names is mapped to the spelling of the workspace, and the names are kept as given.
		var edit = new WorkspaceEdit([new RenameFile(UriOf(Path.Combine(real, "Script", "Inside.txt")), UriOf(Path.Combine(real, "Script", "Renamed.txt")))]);
		DocumentEditResult result = await documents.ApplyEditAsync(edit, "probe");

		Assert.IsTrue(result.Succeeded, result.Failure);
		Assert.IsFalse(File.Exists(Path.Combine(real, "Script", "Inside.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(real, "Script", "Renamed.txt")));
		Assert.AreEqual(UriOf(Path.Combine(studio.ScriptFolder, "Renamed.txt")), tab.DocumentUri, "The tab follows the rename under the spelling of the workspace.");
		Assert.AreEqual(1, TabCount(documents));
	}));

	[TestMethod]
	public void ADraftTypedUnderTheRealSpelling_IsRestoredIntoTheOneTabOfTheWorkspace() => WpfTestHost.RunAsync(async () =>
	{
		// The first session spells the project folder as it is; the draft is keyed by the real path.
		StudioHarness first = await StudioHarness.StartAsync();
		string path = Path.Combine(first.ScriptFolder, "Script.txt");
		string alias = first.Root + "-alias";
		var firstDocuments = first.Services.GetRequiredService<DocumentSession>();
		EditorTab opened = await firstDocuments.OpenAsync(path) ?? throw new AssertFailedException("The file did not open.");
		var view = DocumentSession.ViewOf(opened) ?? throw new AssertFailedException("The tab has no editor.");

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "typed before the crash");

		await WpfTestHost.WaitUntilAsync(() => Directory.Exists(first.DraftsFolder) && Directory.GetFiles(first.DraftsFolder, "*", SearchOption.AllDirectories).Length == 1, "the draft is written");

		// The drafts of a project are in a folder named by its root, so the draft is put where the second session looks, which is the folder of the root that it has.
		string firstFolder = DraftFolderOf(first, first.Root);
		string root = await first.CrashAsync();

		try
		{
			// The second session spells the same folder through a junction.
			JunctionHelper.Create(alias, root);

			await using StudioHarness second = await StudioHarness.StartAsync(
				existingRoot: alias,
				beforeSteps: studio =>
				{
					string target = DraftFolderOf(studio, alias);

					foreach (string file in Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories))
					{
						string destination = Path.Combine(target, Path.GetRelativePath(firstFolder, file));

						_ = Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? target);
						File.Copy(file, destination);
					}
				});

			var documents = second.Services.GetRequiredService<DocumentSession>();
			EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.TitleOf(tab) == "Script.txt");

			Assert.AreEqual(1, TabCount(documents), "One tab holds the file.");
			Assert.AreEqual(UriOf(Path.Combine(second.ScriptFolder, "Script.txt")), restored.DocumentUri);
			Assert.IsTrue(documents.IsModified(restored.DocumentUri), "The draft opens as unsaved text.");
			StringAssert.EndsWith((DocumentSession.ViewOf(restored) ?? throw new AssertFailedException("The tab has no editor.")).Editor.Text, "typed before the crash", StringComparison.Ordinal);
		}
		finally
		{
			JunctionHelper.Delete(alias);
		}
	});

	// A first session that types into Script.txt and crashes, so its draft is keyed by the real path of the file. The result is the project folder and the folder that holds the draft (the
	// drafts of a project are in a folder named by its root, so a second session that has another root finds them where its own root says: they are copied there).
	private static async Task<(string Root, string DraftFolder)> TypeAndCrashAsync()
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var documents = first.Services.GetRequiredService<DocumentSession>();
		EditorTab opened = await documents.OpenAsync(Path.Combine(first.ScriptFolder, "Script.txt")) ?? throw new AssertFailedException("The file did not open.");
		var view = DocumentSession.ViewOf(opened) ?? throw new AssertFailedException("The tab has no editor.");

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "typed before the crash");

		await WpfTestHost.WaitUntilAsync(() => Directory.Exists(first.DraftsFolder) && Directory.GetFiles(first.DraftsFolder, "*", SearchOption.AllDirectories).Length == 1, "the draft is written");

		string draftFolder = DraftFolderOf(first, first.Root);

		return (await first.CrashAsync(), draftFolder);
	}

	private static void CopyDrafts(string from, string to)
	{
		foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
		{
			string destination = Path.Combine(to, Path.GetRelativePath(from, file));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? to);
			File.Copy(file, destination);
		}
	}

	[TestMethod]
	public void ADraftThatCannotBeWrittenUnderTheSpellingOfTheWorkspace_IsNotReplaced_SoTheTextIsNotLost() => WpfTestHost.RunAsync(async () =>
	{
		(string root, string firstFolder) = await TypeAndCrashAsync();
		string alias = root + "-alias";
		string? denied = null;

		try
		{
			JunctionHelper.Create(alias, root);

			await using (StudioHarness second = await StudioHarness.StartAsync(
				existingRoot: alias,
				beforeSteps: studio =>
				{
					string target = DraftFolderOf(studio, alias);

					CopyDrafts(firstFolder, target);

					// The folder takes no new file, so the draft under the spelling of the workspace cannot be written; the old draft is a file in it, and a file can still be deleted.
					denied = Path.Combine(root, Path.GetRelativePath(alias, target));
					JunctionHelper.DenyNewFiles(target);
				}))
			{
				var documents = second.Services.GetRequiredService<DocumentSession>();
				string target = DraftFolderOf(second, alias);
				EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.TitleOf(tab) == "Script.txt");

				Assert.IsTrue(documents.IsModified(restored.DocumentUri), "The draft was restored as unsaved text.");
				Assert.AreEqual(Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Length, Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length, "The old draft is still there, because the new one was not written.");
			}
		}
		finally
		{
			if (denied is not null)
				JunctionHelper.ClearDeny(denied);

			JunctionHelper.Delete(alias);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	});

	[TestMethod]
	public void TwoDraftsOfOneFileUnderTwoSpellings_WithTheSameText_AreRestoredOnce_AndTheStaleOneIsRemoved() => WpfTestHost.RunAsync(async () =>
	{
		(string root, string firstFolder) = await TypeAndCrashAsync();
		string secondAlias = root + "-alias2";
		string alias = root + "-alias";

		try
		{
			// The second session spells the folder through the first junction and writes the draft of the file under that spelling.
			JunctionHelper.Create(secondAlias, root);

			string secondFolder = string.Empty;

			StudioHarness second = await StudioHarness.StartAsync(existingRoot: secondAlias, beforeSteps: studio => CopyDrafts(firstFolder, secondFolder = DraftFolderOf(studio, secondAlias)));

			_ = await second.CrashAsync();

			Assert.AreEqual(1, Directory.GetFiles(secondFolder, "*", SearchOption.AllDirectories).Length, "The draft is now under the spelling of the second session.");

			// The third session spells the folder through another junction and finds the draft of the real path and the draft of the first junction: one file, two spellings, the same text.
			JunctionHelper.Create(alias, root);

			string thirdFolder = string.Empty;

			await using StudioHarness third = await StudioHarness.StartAsync(
				existingRoot: alias,
				beforeSteps: studio =>
				{
					thirdFolder = DraftFolderOf(studio, alias);

					CopyDrafts(firstFolder, thirdFolder);
					CopyDrafts(secondFolder, thirdFolder);
				});

			var documents = third.Services.GetRequiredService<DocumentSession>();
			EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.TitleOf(tab) == "Script.txt");
			string text = (DocumentSession.ViewOf(restored) ?? throw new AssertFailedException("The tab has no editor.")).Editor.Text;
			string[] drafts = Directory.GetFiles(thirdFolder, "*", SearchOption.AllDirectories);

			Assert.AreEqual(1, TabCount(documents), "One tab holds the file.");
			Assert.AreEqual(UriOf(Path.Combine(third.ScriptFolder, "Script.txt")), restored.DocumentUri);
			Assert.IsTrue(documents.IsModified(restored.DocumentUri));
			StringAssert.EndsWith(text, "typed before the crash", StringComparison.Ordinal);
			Assert.AreEqual(1, text.Split("typed before the crash").Length - 1, "The text came back once.");
			Assert.AreEqual(1, drafts.Length, "Only the draft under the spelling of the workspace is left; the two stale ones went.");

			foreach (string old in Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Concat(Directory.GetFiles(secondFolder, "*", SearchOption.AllDirectories)))
				Assert.IsFalse(string.Equals(Path.GetFileName(old), Path.GetFileName(drafts[0]), StringComparison.OrdinalIgnoreCase), "The draft that is left is the new one.");
		}
		finally
		{
			JunctionHelper.Delete(secondAlias);
			JunctionHelper.Delete(alias);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	});

	[TestMethod]
	public void AProblemOfABuild_ThatNamesTheRealPath_IsKeyedByTheSpellingOfTheWorkspace() => WpfTestHost.RunAsync(() => WithAliasAsync((studio, real, _) =>
	{
		var problems = studio.Services.GetRequiredService<ProblemsService>();

		problems.SetProblems("Build", [new ScriptProblem(Path.Combine(real, "Script", "Inside.txt"), new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 2)), DiagnosticSeverity.Error, "broken", "Build")]);

		List<Nickelony.CodeKit.Editor.Problems.ProblemEntry> entries = [];

		void Collect(IReadOnlyList<Nickelony.CodeKit.Editor.Problems.ProblemGroup> groups)
		{
			foreach (Nickelony.CodeKit.Editor.Problems.ProblemGroup group in groups)
			{
				entries.AddRange(group.Entries);
				Collect(group.Children);
			}
		}

		Collect(problems.Tracker.Groups);

		Assert.AreEqual(1, entries.Count);
		Assert.AreEqual(UriOf(Path.Combine(studio.ScriptFolder, "Inside.txt")), entries[0].DocumentUri);

		return Task.CompletedTask;
	}));

	[TestMethod]
	public void ALineOfTheOutput_ThatNamesTheRealPath_LinksToTheSpellingOfTheWorkspace() => WpfTestHost.RunAsync(() => WithAliasAsync((studio, real, _) =>
	{
		var output = studio.Services.GetRequiredService<OutputService>();

		output.Append(new ScriptBuildOutputLine("Line 1 of Inside.txt is wrong", DiagnosticSeverity.Error, Path.Combine(real, "Script", "Inside.txt"), 1));

		OutputLine line = output.Lines.Single();

		Assert.AreEqual(UriOf(Path.Combine(studio.ScriptFolder, "Inside.txt")), line.Target?.DocumentUri);

		return Task.CompletedTask;
	}));
}
