using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Layout;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Session;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The writes that the studio starts in the background are finished when its services are disposed (merge review of 2026-11-24, findings 2, 5 and 7): the write chain of the session
/// survives a failed write, the named layouts and the drafts are written before the disposal returns, so nothing writes behind a test that deletes its folder.
/// </summary>
[TestClass]
public class DisposalFlushTests
{
	[TestMethod]
	public async Task AFailedWriteOfTheChain_IsLogged_AndTheWritesAfterItStillRun()
	{
		var capture = new CapturingLoggerProvider();
		using ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddProvider(capture));
		var chain = new WriteChain(factory.CreateLogger("Session"));
		var ran = new List<string>();

		_ = chain.Append(() => Task.FromException(new IOException("The disk is full.")));
		_ = chain.Append(async () =>
		{
			await Task.Yield();
			ran.Add("second");
		});

		await chain.Completion;

		CollectionAssert.AreEqual(new[] { "second" }, ran, "A write that failed does not end the saves that come after it.");
		Assert.IsTrue(
			capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("write of the session", StringComparison.Ordinal)),
			"The failure is logged: " + string.Join(" | ", capture.Entries.Select(static entry => entry.Message)));
	}

	[TestMethod]
	public async Task TheWritesOfTheChain_RunOneAfterAnother_InTheOrderTheyWereAppended()
	{
		var chain = new WriteChain(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
		var first = new TaskCompletionSource();
		var order = new List<string>();

		_ = chain.Append(async () =>
		{
			order.Add("first starts");
			await first.Task;
			order.Add("first ends");
		});

		_ = chain.Append(() =>
		{
			order.Add("second");

			return Task.CompletedTask;
		});

		await Task.Delay(50);

		CollectionAssert.AreEqual(new[] { "first starts" }, order, "The second write waits for the first.");

		first.SetResult();
		await chain.Completion;

		CollectionAssert.AreEqual(new[] { "first starts", "first ends", "second" }, order);
	}

	[TestMethod]
	public void TheNamedLayouts_AreOnDiskWhenTheStoreIsDisposed_AndNothingIsWrittenBehindTheDisposal() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var store = studio.Provider.GetRequiredService<NamedLayoutStore>();
		string file = Path.Combine(studio.UserFolder, "layouts.json");

		// The write of the file ends inside the call that asks for it in practice (the atomic writer is synchronous when nothing else holds the file), so the disposal that waits for
		// the chain is a safeguard; what the test can pin is that the write is on disk when the disposal returns and that a layout saved after the disposal is not written.
		Assert.IsTrue(store.Save("Mine", new EditorLayoutState(), "panels"));

		await store.DisposeAsync();

		StringAssert.Contains(File.ReadAllText(file), "Mine", "The write that was asked for is on disk when the disposal returns.");

		Assert.IsTrue(store.Save("Late", new EditorLayoutState(), "panels"));

		await store.DisposeAsync();

		Assert.IsFalse(File.ReadAllText(file).Contains("Late", StringComparison.Ordinal), "A write that is asked for after the disposal is not started behind it.");
	});

	[TestMethod]
	public void TheDrafts_AreWrittenWhenAStudioIsDisposedWithNoStopStep() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness studio = await StudioHarness.StartAsync();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "typed just before the end ");

		// The disposal comes before the pause of the typing is over, and the draft is still written.
		string root = await studio.CrashAsync();

		try
		{
			string[] drafts = Directory.Exists(studio.DraftsFolder) ? Directory.GetFiles(studio.DraftsFolder, "*", SearchOption.AllDirectories) : [];

			Assert.AreEqual(1, drafts.Length, "The pending draft was written by the disposal.");
			StringAssert.Contains(File.ReadAllText(drafts[0]), "typed just before the end");
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	});
}
