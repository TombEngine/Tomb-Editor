using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The second try of a file that an edit created (plan phase 10; phase 9 review finding 6, phase 10 part A review 8): the file must still be the empty file that the edit made, checked in the
/// code of the session that passes the precondition and not only in the helper that loops. A file that another process wrote into while the store was held is never overwritten.
/// </summary>
[TestClass]
public class CreatedFileRetryTests
{
	[TestMethod]
	public void AFileThatGotContentWhileTheStoreWasBusy_IsNotCommittedOver() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Created.txt");
		var uri = DocumentUri.FromLocalPath(path);

		File.WriteAllText(path, string.Empty);

		EditorTab tab = (await documents.OpenAsync(path))!;

		Assert.IsNotNull(tab);
		Assert.IsTrue(documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot));

		// The first commit found the store held by a file operation; before the retry the other process writes into the file.
		var first = new DocumentCommitResult(DocumentCommitOutcome.OperationInProgress, snapshot.Identity, snapshot, null, null);
		Task<bool> again = documents.CommitCreatedFileAgainAsync(uri, first);

		File.WriteAllText(path, "written by another process");

		Assert.IsFalse(await again, "The file is no longer the empty one that the edit created.");
		Assert.AreEqual("written by another process", File.ReadAllText(path), "What another process wrote is still there.");
	});
}
