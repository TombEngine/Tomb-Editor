using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The exit of TombIDE (plan T40): a document with unsaved text holds the close up until the user answered, and the question is awaited, never
/// pumped.
/// </summary>
[TestClass]
public class ExitTests
{
	[TestMethod]
	public void ADirtyDocumentBlocksTheExitUntilItIsAnswered_WithoutBlockingTheUiThread() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new PendingMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var coordinator = studio.Services.GetRequiredService<StudioCloseCoordinator>();
		string scriptPath = Path.Combine(studio.ScriptFolder, "Script.txt");
		string original = File.ReadAllText(scriptPath);

		documents.ActiveView!.Editor.Document.Insert(0, "typed ");

		Task<bool> close = coordinator.CanCloseAsync(CancellationToken.None);

		// The call returned while the question is open: this thread is the UI thread, so nothing waited on it.
		Assert.IsFalse(close.IsCompleted);
		Assert.AreEqual(1, messages.Pending.Count);

		// The UI thread still runs: work queued to it is served while the question waits.
		bool served = false;

		await WpfTestHost.Dispatcher.InvokeAsync(() => served = true);

		Assert.IsTrue(served);
		Assert.IsFalse(close.IsCompleted);

		messages.Pending[0].SetResult(MessageBoxOutcome.Cancel);

		Assert.IsFalse(await close, "Cancel keeps TombIDE open.");
		Assert.AreEqual(original, File.ReadAllText(scriptPath));
		Assert.IsTrue(documents.IsModified(documents.Layout.ActiveTab!.DocumentUri), "The typed text is still there.");
	});

	[TestMethod]
	public void TheAnswerYesSavesAndTheAnswerNoDropsTheText_BothLetTheExitGoOn() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes, MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var coordinator = studio.Services.GetRequiredService<StudioCloseCoordinator>();
		string scriptPath = Path.Combine(studio.ScriptFolder, "Script.txt");
		string original = File.ReadAllText(scriptPath);

		documents.ActiveView!.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue(await coordinator.CanCloseAsync(CancellationToken.None));
		Assert.AreEqual("typed " + original, File.ReadAllText(scriptPath));
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);

		documents.ActiveView!.Editor.Document.Insert(0, "more ");

		Assert.IsTrue(await coordinator.CanCloseAsync(CancellationToken.None));
		Assert.AreEqual("typed " + original, File.ReadAllText(scriptPath), "No leaves the file as it is.");
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void WithNoUnsavedText_TheExitAsksNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		Assert.IsTrue(await studio.Services.GetRequiredService<StudioCloseCoordinator>().CanCloseAsync(CancellationToken.None));
		Assert.AreEqual(0, messages.Questions.Count);
	});

	/// <summary>A message box whose questions stay open until the test answers them.</summary>
	private sealed class PendingMessageBox : IMessageBoxService
	{
		public List<TaskCompletionSource<MessageBoxOutcome>> Pending { get; } = [];

		public Task<MessageBoxOutcome> ShowAsync(
			string message,
			string? caption = null,
			MessageBoxButtons buttons = MessageBoxButtons.OK,
			MessageBoxIcon icon = MessageBoxIcon.None,
			MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
			CancellationToken cancellationToken = default)
		{
			var question = new TaskCompletionSource<MessageBoxOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
			Pending.Add(question);

			return question.Task;
		}

		public Task<TOutcome> ShowAsync<TOutcome>(
			string message,
			string? caption,
			MessageBoxIcon icon,
			IReadOnlyList<MessageBoxButton<TOutcome>> buttons,
			CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(
			string message,
			string? caption = null,
			MessageBoxPromptOptions? prompt = null,
			MessageBoxIcon icon = MessageBoxIcon.Question,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}
}
