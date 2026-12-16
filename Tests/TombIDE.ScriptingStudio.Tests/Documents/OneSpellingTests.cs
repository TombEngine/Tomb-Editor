using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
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
		=> WorkspaceStateStore.CreateInUserData(root, studio.DraftsFolder, studio.Services.GetRequiredService<DocumentSession>().IdentityPolicy.DefaultPathComparison).StateFolderPath;

	private static DocumentUri UriOf(string path)
		=> DocumentUri.FromLocalPath(path);

	[TestMethod]
	public void ASaveAsToTheRealSpelling_KeepsTheTabUnderTheSpellingOfTheWorkspace_SoAnOpenByTheAliasFindsIt() => WpfTestHost.RunAsync(() => WithAliasAsync(async (studio, real, _) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Inside.txt")) ?? throw new AssertFailedException("The file did not open.");

		DocumentSessionSaveResult saved = await documents.SaveAsAsync(tab.DocumentUri, Path.Combine(real, "Script", "Copy.txt"));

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
		var editor = (DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab has no editor.")).Editor;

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
		(string root, string firstFolder) = await TypeAndCrashAsync();
		string alias = root + "-alias";
		string oldDraft = Path.GetRelativePath(firstFolder, Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Single());

		try
		{
			// The second session spells the same folder through a junction.
			JunctionHelper.Create(alias, root);

			string target = string.Empty;

			await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: alias, beforeSteps: studio => CopyDrafts(firstFolder, target = DraftFolderOf(studio, alias)));

			var documents = second.Services.GetRequiredService<DocumentSession>();
			EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");
			string[] drafts = Directory.GetFiles(target, "*", SearchOption.AllDirectories);

			Assert.AreEqual(1, TabCount(documents), "One tab holds the file.");
			Assert.AreEqual(UriOf(Path.Combine(second.ScriptFolder, "Script.txt")), restored.DocumentUri);
			Assert.IsTrue(documents.IsModified(restored.DocumentUri), "The draft opens as unsaved text.");
			StringAssert.EndsWith((DocumentSession.GetView(restored) ?? throw new AssertFailedException("The tab has no editor.")).Editor.Text, "typed before the crash", StringComparison.Ordinal);
			Assert.IsFalse(File.Exists(Path.Combine(target, oldDraft)), "The draft of the real spelling is gone.");
			Assert.AreEqual(1, drafts.Length, "One draft is left.");
			Assert.IsTrue(File.Exists(drafts[0]), "The draft of the spelling of the workspace exists.");
			Assert.AreNotEqual(oldDraft, Path.GetRelativePath(target, drafts[0]), "It is a new file, named for the new spelling.");
		}
		finally
		{
			JunctionHelper.Delete(alias);

			// The project folder is real: the first session made it, and the junction is gone, so nothing is left in the temporary folder.
			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	});

	// A first session that types into Script.txt and crashes, so its draft is keyed by the real path of the file. The result is the project folder and the folder that holds the draft (the
	// drafts of a project are in a folder named by its root, so a second session that has another root finds them where its own root says: they are copied there).
	private static async Task<(string Root, string DraftFolder)> TypeAndCrashAsync(string text = "typed before the crash")
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var documents = first.Services.GetRequiredService<DocumentSession>();
		EditorTab opened = await documents.OpenAsync(Path.Combine(first.ScriptFolder, "Script.txt")) ?? throw new AssertFailedException("The file did not open.");
		var view = DocumentSession.GetView(opened) ?? throw new AssertFailedException("The tab has no editor.");

		view.Editor.Document.Insert(view.Editor.Document.TextLength, text);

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
				EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");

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
			EditorTab restored = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");
			string text = (DocumentSession.GetView(restored) ?? throw new AssertFailedException("The tab has no editor.")).Editor.Text;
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

	// Types more text into Script.txt of a session and waits until a draft file of the folder holds it.
	private static async Task TypeMoreAsync(StudioHarness studio, string draftFolder, string text)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");
		var view = DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab has no editor.");

		view.Editor.Document.Insert(view.Editor.Document.TextLength, text);

		await WpfTestHost.WaitUntilAsync(() => Directory.GetFiles(draftFolder, "*", SearchOption.AllDirectories).Any(file => ReadDraft(file).Contains(text, StringComparison.Ordinal)), "the newer draft is written");
	}

	private static string ReadDraft(string file)
	{
		try
		{
			return File.ReadAllText(file);
		}
		catch (IOException)
		{
			return string.Empty;
		}
	}

	private static string EditorTextOf(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");

		return (DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab has no editor.")).Editor.Text;
	}

	[TestMethod]
	public void TwoDraftsWithDifferentText_WhenTheNewerOneHasTheSpellingOfTheWorkspace_RestoreTheNewerOne_AndLeaveTheOlderOneAlone() => WpfTestHost.RunAsync(async () =>
	{
		// The older draft is typed under the real spelling.
		(string root, string firstFolder) = await TypeAndCrashAsync("OLDER");
		string alias = root + "-alias";

		try
		{
			JunctionHelper.Create(alias, root);

			// The second session moves that draft to the spelling of the workspace (the alias), and types on: that draft is the newer one.
			string aliasFolder = string.Empty;
			StudioHarness second = await StudioHarness.StartAsync(existingRoot: alias, beforeSteps: studio => CopyDrafts(firstFolder, aliasFolder = DraftFolderOf(studio, alias)));

			await TypeMoreAsync(second, aliasFolder, " NEWER");

			string newer = Directory.GetFiles(aliasFolder, "*", SearchOption.AllDirectories).Single();

			_ = await second.CrashAsync();

			// The older draft of the real spelling comes back next to it: two drafts of one file with different text.
			string older = Path.Combine(aliasFolder, Path.GetRelativePath(firstFolder, Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Single()));

			CopyDrafts(firstFolder, aliasFolder);

			await using StudioHarness third = await StudioHarness.StartAsync(existingRoot: alias);

			StringAssert.EndsWith(EditorTextOf(third), "OLDER NEWER", "The newer draft is the one that was restored.", StringComparison.Ordinal);
			StringAssert.Contains(ReadDraft(newer), "OLDER NEWER", StringComparison.Ordinal);
			Assert.IsTrue(File.Exists(older), "The older draft is left where it is.");
			StringAssert.Contains(ReadDraft(older), "OLDER", StringComparison.Ordinal);
			Assert.IsFalse(ReadDraft(older).Contains("NEWER", StringComparison.Ordinal), "The older draft keeps its own text.");
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	});

	[TestMethod]
	public void TwoDraftsWithDifferentText_WhenNeitherHasTheSpellingOfTheWorkspace_RestoreTheNewestOne_AndLeaveTheOlderOneAlone() => WpfTestHost.RunAsync(async () =>
	{
		(string root, string firstFolder) = await TypeAndCrashAsync("OLDER");
		string secondAlias = root + "-alias2";
		string alias = root + "-alias";

		try
		{
			JunctionHelper.Create(secondAlias, root);

			// The second session keeps the draft under its own spelling (the second junction) and types on: that draft is the newest.
			string secondFolder = string.Empty;
			StudioHarness second = await StudioHarness.StartAsync(existingRoot: secondAlias, beforeSteps: studio => CopyDrafts(firstFolder, secondFolder = DraftFolderOf(studio, secondAlias)));

			await TypeMoreAsync(second, secondFolder, " NEWER");

			_ = await second.CrashAsync();

			// The third session spells the folder through another junction, so none of the two drafts has its spelling.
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

			string older = Path.Combine(thirdFolder, Path.GetRelativePath(firstFolder, Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Single()));

			StringAssert.EndsWith(EditorTextOf(third), "OLDER NEWER", "The newest draft is the one that was restored.", StringComparison.Ordinal);
			Assert.IsTrue(File.Exists(older), "The older draft is left where it is.");
			StringAssert.Contains(ReadDraft(older), "OLDER", StringComparison.Ordinal);
			Assert.IsFalse(ReadDraft(older).Contains("NEWER", StringComparison.Ordinal), "The older draft keeps its own text.");
			Assert.IsTrue(
				Directory.GetFiles(thirdFolder, "*", SearchOption.AllDirectories).Any(file => ReadDraft(file).Contains("OLDER NEWER", StringComparison.Ordinal)),
				"The newest text is in a draft of the spelling of the workspace.");
		}
		finally
		{
			JunctionHelper.Delete(secondAlias);
			JunctionHelper.Delete(alias);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	});

	private static string PropertyOf(JsonObject json, string name)
		=> json.Select(static pair => pair.Key).First(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));

	// A draft of an earlier version is named for a hash of its URI as written, which keeps the letter case: two URIs that differ in case are two files. The library still reads such a file,
	// and replaces it with the file of the current name when it writes the draft again.
	private static string EarlierDraftFileNameOf(string uri)
	{
		string written = DocumentUri.TryParse(uri, FileUriAuthorityPolicy.AllowRemote, out DocumentUri? parsed) ? parsed.ToString() : uri;

		return HashedDraftFileName(written);
	}

	// The current name is a hash of the identity key of the URI, which the identity policy of the studio gives, so every spelling that it treats as one document shares one file.
	private static string DraftFileNameOf(StudioHarness studio, string uri)
	{
		var identity = studio.Services.GetRequiredService<DocumentSession>().IdentityPolicy;

		return HashedDraftFileName(identity.GetIdentityKey(DocumentUri.TryParse(uri, FileUriAuthorityPolicy.AllowRemote, out DocumentUri? parsed) ? parsed : DocumentUri.FromLocalPath(uri)));
	}

	private static string HashedDraftFileName(string text)
		=> Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32] + ".draft.json";

	// Drafts of one file that are written by hand (a session cannot make two that differ in case only), each a copy of a real draft with another URI, text and time.
	private static async Task WithCraftedDraftsAsync(Func<string, (string Uri, string Text, int Minutes)[]> specs, Func<StudioHarness, string, Task> body)
	{
		(string root, string firstFolder) = await TypeAndCrashAsync("#");
		var template = (JsonObject)(JsonNode.Parse(File.ReadAllText(Directory.GetFiles(firstFolder, "*", SearchOption.AllDirectories).Single())) ?? throw new AssertFailedException("The draft did not parse."));
		string alias = root + "-alias";

		try
		{
			JunctionHelper.Create(alias, root);

			string folder = string.Empty;
			(string Uri, string Text, int Minutes)[] crafted = specs(DocumentUri.FromLocalPath(Path.Combine(alias, "Script", "Script.txt")).ToString());

			await using StudioHarness studio = await StudioHarness.StartAsync(
				existingRoot: alias,
				beforeSteps: harness =>
				{
					folder = DraftFolderOf(harness, alias);

					_ = Directory.CreateDirectory(folder);

					foreach ((string uri, string text, int minutes) in crafted)
					{
						var json = (JsonObject)template.DeepClone();
						string content = json[PropertyOf(json, "content")]?.GetValue<string>() ?? string.Empty;

						json[PropertyOf(json, "uri")] = uri;
						json[PropertyOf(json, "content")] = content + text;
						json[PropertyOf(json, "savedAt")] = DateTimeOffset.UtcNow.AddMinutes(minutes - 100).ToString("O");

						File.WriteAllText(Path.Combine(folder, EarlierDraftFileNameOf(uri)), json.ToJsonString());
					}
				});

			await body(studio, folder);
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	}

	// The crafted drafts name the folder through the junction (the alias, which the workspace uses); the real path is the same folder without the suffix of the junction.
	private static string RealPathOf(string uri)
		=> uri.Replace("-alias/", "/", StringComparison.Ordinal);

	private static string CaseVariantOf(string uri)
		=> uri.Replace("Script.txt", "SCRIPT.TXT", StringComparison.Ordinal);

	// A draft of one document under the spellings that differ in letter case only: the store keeps one draft for the document, so the one that the restore writes replaces the earlier-named
	// files of the other spellings, and the text of a draft that was not restored is gone with them.
	[TestMethod]
	public void TwoDraftsWithDifferentText_WhenTheyDifferInLetterCaseOnly_RestoreTheNewerOne_AndTheWriteReplacesTheCaseVariant() => WpfTestHost.RunAsync(() => WithCraftedDraftsAsync(
		workspace => [(CaseVariantOf(workspace), "CASEVAR", 1), (workspace, "EXACTW", 2)],
		async (studio, folder) =>
		{
			string workspace = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Script", "Script.txt")).ToString();
			string variantFile = Path.Combine(folder, EarlierDraftFileNameOf(CaseVariantOf(workspace)));
			string current = Path.Combine(folder, DraftFileNameOf(studio, workspace));

			StringAssert.EndsWith(EditorTextOf(studio), "EXACTW", "The newer draft is the one that was restored.", StringComparison.Ordinal);

			await WpfTestHost.WaitUntilAsync(() => File.Exists(current), "the restored draft is written under the current name");

			Assert.IsFalse(File.Exists(variantFile), "The case variant is replaced by the write of the document.");
			Assert.AreEqual(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "One draft is left for the document.");
			StringAssert.Contains(ReadDraft(current), "EXACTW", StringComparison.Ordinal);
			Assert.IsFalse(ReadDraft(current).Contains("CASEVAR", StringComparison.Ordinal), "The draft holds the text that was restored.");
		}));

	[TestMethod]
	public void TwoDraftsWithDifferentText_WhenTheCaseVariantIsTheNewerOne_RestoreTheCaseVariant_AndTheWriteReplacesTheOlderOne() => WpfTestHost.RunAsync(() => WithCraftedDraftsAsync(
		workspace => [(workspace, "EXACTW", 1), (CaseVariantOf(workspace), "CASEVAR", 2)],
		async (studio, folder) =>
		{
			string workspace = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Script", "Script.txt")).ToString();
			string current = Path.Combine(folder, DraftFileNameOf(studio, workspace));

			StringAssert.EndsWith(EditorTextOf(studio), "CASEVAR", "The newer draft is the one that was restored, whatever its spelling.", StringComparison.Ordinal);

			await WpfTestHost.WaitUntilAsync(() => File.Exists(current), "the restored draft is written under the current name");

			Assert.AreEqual(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "One draft is left for the document.");
			StringAssert.Contains(ReadDraft(current), "CASEVAR", StringComparison.Ordinal);
		}));

	// A spelling that the identity policy keeps apart (the real path of the folder that the workspace spells through a junction) has a file of its own that the write of the restore leaves, so the
	// rule differs from the one of the case variants: the draft of the workspace spelling is restored even when it is the older one, and the newer text stays on disk for the question of which wins.
	[TestMethod]
	public void TwoDraftsWithDifferentText_WhenTheNewerOneIsOfTheRealPath_RestoreTheOlderOneOfTheWorkspace_AndLeaveTheNewerOneAlone() => WpfTestHost.RunAsync(() => WithCraftedDraftsAsync(
		workspace => [(workspace, "OLDERW", 1), (RealPathOf(workspace), "NEWERR", 2)],
		async (studio, folder) =>
		{
			string workspace = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Script", "Script.txt")).ToString();
			string realFile = Path.Combine(folder, EarlierDraftFileNameOf(RealPathOf(workspace)));
			string current = Path.Combine(folder, DraftFileNameOf(studio, workspace));

			StringAssert.EndsWith(EditorTextOf(studio), "OLDERW", "The draft of the spelling of the workspace is the one that was restored.", StringComparison.Ordinal);

			await WpfTestHost.WaitUntilAsync(() => File.Exists(current), "the restored draft is written under the current name");

			Assert.IsTrue(File.Exists(realFile), "The newer draft of the real path is left where it is.");
			StringAssert.Contains(ReadDraft(realFile), "NEWERR", StringComparison.Ordinal);
			Assert.IsFalse(ReadDraft(realFile).Contains("OLDERW", StringComparison.Ordinal), "The newer draft keeps its own text.");
			StringAssert.Contains(ReadDraft(current), "OLDERW", StringComparison.Ordinal);
			Assert.IsFalse(ReadDraft(current).Contains("NEWERR", StringComparison.Ordinal), "The draft of the workspace spelling was not overwritten with the newer text.");
		}));

	[TestMethod]
	public void TwoDraftsWithTheSameText_WhenTheyDifferInLetterCaseOnly_RemoveTheCaseVariant_AndKeepTheExactWorkspaceDraft() => WpfTestHost.RunAsync(() => WithCraftedDraftsAsync(
		workspace => [(CaseVariantOf(workspace), "SAME", 1), (workspace, "SAME", 2)],
		async (studio, folder) =>
		{
			string workspace = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Script", "Script.txt")).ToString();
			string current = Path.Combine(folder, DraftFileNameOf(studio, workspace));
			string variantFile = Path.Combine(folder, EarlierDraftFileNameOf(CaseVariantOf(workspace)));

			StringAssert.EndsWith(EditorTextOf(studio), "SAME", StringComparison.Ordinal);

			// The draft of the restored document is written again under the current name, and the store removes the files of the earlier names, the one of the case variant too.
			await WpfTestHost.WaitUntilAsync(() => File.Exists(current), "the restored draft is written under the current name");

			Assert.IsFalse(File.Exists(variantFile), "The stale case variant is removed.");
			Assert.AreEqual(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "One draft is left for the document.");
			StringAssert.Contains(ReadDraft(current), "SAME", StringComparison.Ordinal);
		}));

	// A draft that an earlier version wrote under another letter case of the file is replaced by the write of the restore, so it does not come back at the next start once the document is saved.
	[TestMethod]
	public void ADraftUnderAnotherLetterCase_IsReplacedByTheRestore_SoItDoesNotComeBackAfterASave() => WpfTestHost.RunAsync(() => WithCraftedDraftsAsync(
		workspace => [(CaseVariantOf(workspace), "VARIANT", 1)],
		async (studio, folder) =>
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string workspace = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Script", "Script.txt")).ToString();
			string current = Path.Combine(folder, DraftFileNameOf(studio, workspace));
			string variantFile = Path.Combine(folder, EarlierDraftFileNameOf(CaseVariantOf(workspace)));
			EditorTab tab = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");

			StringAssert.EndsWith(EditorTextOf(studio), "VARIANT", StringComparison.Ordinal);

			await WpfTestHost.WaitUntilAsync(() => File.Exists(current), "the restored draft is written under the current name");

			Assert.IsFalse(File.Exists(variantFile), "The draft of the other letter case is replaced by the write.");

			Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);

			await WpfTestHost.WaitUntilAsync(() => Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length == 0, "the draft is removed after the save");

			_ = await studio.CrashAsync();

			await using StudioHarness next = await StudioHarness.StartAsync(existingRoot: studio.Root);

			Assert.AreEqual(0, next.Services.GetRequiredService<DocumentSession>().GetModifiedDocuments().Count, "No draft comes back.");
			Assert.AreEqual(0, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length);
		}));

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
