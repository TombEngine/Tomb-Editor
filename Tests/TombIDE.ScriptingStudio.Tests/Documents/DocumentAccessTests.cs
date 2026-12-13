using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// What the language features read of the documents (phase 6 review #9, #13): the text of one open file, looked up directly and read on the UI thread.
/// </summary>
[TestClass]
public class DocumentAccessTests
{
	[TestMethod]
	public void TheOpenText_IsTheEditorTextOfAModifiedFile_TheStoreTextOfACleanOne_AndNothingForAFileThatIsNotOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var access = studio.Services.GetRequiredService<DocumentAccess>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string notes = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsNull(access.TryGetOpenText(DocumentUri.FromLocalPath(notes)), "A closed file is not an open document.");

		var tab = await documents.OpenAsync(script);

		Assert.AreEqual(File.ReadAllText(script), access.TryGetOpenText(DocumentUri.FromLocalPath(script)), "A clean document reads as its file.");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue(access.TryGetOpenText(DocumentUri.FromLocalPath(script))!.StartsWith("typed ", StringComparison.Ordinal), "The unsaved text of the editor, before it reaches the store.");
		Assert.IsNull(access.TryGetOpenText(DocumentUri.FromLocalPath(notes)));
	});

	[TestMethod]
	public void TheOpenTexts_HoldTheEditorTextOfEveryOpenFile_CleanOrModified_AndNothingForAClosedOne() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "A.txt"), "a\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "B.txt"), "b\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "C.txt"), "c\r\n");
		});

		var access = studio.Services.GetRequiredService<DocumentAccess>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string a = Path.Combine(studio.ScriptFolder, "A.txt");
		string b = Path.Combine(studio.ScriptFolder, "B.txt");

		_ = await documents.OpenAsync(a);
		DocumentSession.GetView(await documents.OpenAsync(b))!.Editor.Document.Insert(0, "typed ");

		IReadOnlyDictionary<string, string> texts = access.GetOpenTexts();

		// The decoding of a clean document is told by its text, which is why the clean ones are not left out as they are of the buffers.
		Assert.AreEqual("a\r\n", texts[a]);
		Assert.AreEqual("typed b\r\n", texts[b]);
		Assert.IsFalse(texts.ContainsKey(Path.Combine(studio.ScriptFolder, "C.txt")));
		Assert.IsFalse(access.GetOpenBuffers().ContainsKey(a), "A clean document is no buffer.");
	});

	[TestMethod]
	public void ThePathLookup_DoesNotCopyTheTextOfTheOtherModifiedDocuments() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "A.txt"), "a\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "B.txt"), "b\r\n");
		});

		var access = studio.Services.GetRequiredService<DocumentAccess>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		var a = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "A.txt"));
		var b = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "B.txt"));

		DocumentSession.GetView(a)!.Editor.Document.Insert(0, "1 ");
		DocumentSession.GetView(b)!.Editor.Document.Insert(0, "2 ");

		// Each file answers its own text: the lookup found the view of the path, not a dictionary of every modified document.
		Assert.IsTrue(access.TryGetOpenText(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "A.txt")))!.StartsWith("1 ", StringComparison.Ordinal));
		Assert.IsTrue(access.TryGetOpenText(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "B.txt")))!.StartsWith("2 ", StringComparison.Ordinal));
	});

	[TestMethod]
	public void TheSnapshotOfAFileFromAThreadOfThePool_ReadsTheOpenTextOnTheUiThread_WithoutBlockingIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var access = studio.Services.GetRequiredService<DocumentAccess>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		DocumentSession.GetView(await documents.OpenAsync(script))!.Editor.Document.Insert(0, "typed ");

		var snapshot = await Task.Run(() => access.GetSnapshotAsync(script));

		Assert.IsTrue(snapshot!.GetText(0, snapshot.TextLength).StartsWith("typed ", StringComparison.Ordinal));
	});

	[TestMethod]
	public void TheSnapshotOfAClosedFileThatNoEncodingDecodes_IsNothing_LikeAFileThatIsNotThere() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var access = studio.Services.GetRequiredService<DocumentAccess>();
		string undecodable = Path.Combine(studio.ScriptFolder, "Broken.txt");

		// 0x81 is no UTF-8 and no character of Windows-1252, so neither candidate takes the file.
		await File.WriteAllBytesAsync(undecodable, [0x61, 0x81, 0x62]);

		Assert.IsNull(await access.GetSnapshotAsync(undecodable), "Replace in Files treats the file as unreadable instead of failing.");
		Assert.IsNull(await access.GetSnapshotAsync(Path.Combine(studio.ScriptFolder, "Missing.txt")));
	});
}
