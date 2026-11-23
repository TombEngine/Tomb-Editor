using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The <c>*.backup</c> files of the old studio (plan T47f, parity inventory 12): one question at the start, restore or drop, offered once.
/// </summary>
[TestClass]
public class LegacyBackupTests
{
	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt.backup"), "[Language]\r\nFile= 0,English.txt\r\n; typed before the crash\r\n");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\n");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt.backup"), "[Strings]\r\nHello\r\n");
	}

	[TestMethod]
	public void YesRestoresTheUnsavedTextOfEachFile_AndTheBackupsAreSentToTheBin() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);
		var bin = new RecordingBin();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(1, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "previous Scripting Studio session");
		Assert.AreEqual("Restore session?", messages.Questions[0].Caption);

		EditorTab script = documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt")))!;
		EditorTab english = documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "English.txt")))!;

		Assert.IsTrue(documents.IsModified(script.DocumentUri), "The tab stays dirty: the user saves the restored text or not.");
		StringAssert.Contains(DocumentSession.ViewOf(script)!.Editor.Text, "typed before the crash");
		Assert.AreEqual("[Strings]\r\nHello\r\n", DocumentSession.ViewOf(english)!.Editor.Text);
		Assert.AreEqual("[Language]\r\nFile= 0,English.txt\r\n", File.ReadAllText(Path.Combine(studio.ScriptFolder, "Script.txt")), "Restoring writes no file.");

		// Offered once: the backups are gone from the script folder (in the recycle bin).
		Assert.AreEqual(2, bin.Moved.Count);
		Assert.IsTrue(bin.Moved.All(static path => path.EndsWith(".backup", StringComparison.OrdinalIgnoreCase)));
	});

	[TestMethod]
	public void NoDropsTheBackups_AndOpensNothingOfThem() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);
		var bin = new RecordingBin();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
		Assert.AreEqual(2, bin.Moved.Count);
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt.backup")));
	});

	[TestMethod]
	public void TheMainScriptOpensAfterTheQuestion_WhenNoTabIsRestored() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new OrderProbe();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\n"),
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(new RecordingBin());
			},
			beforeSteps: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt.backup"), "[Language]\r\n; x\r\n");

				var documents = studio.Services.GetRequiredService<DocumentSession>();

				messages.TabsWhenAsked = () => documents.Layout.Groups.Sum(static group => group.Tabs.Count);
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(0, messages.TabCountAtTheQuestion, "No tab is open when the question is asked.");
		Assert.AreEqual("Script.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!), "The main script opens after the answer.");
	});

	[TestMethod]
	public void WithNoBackupFiles_NoQuestionIsAsked() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		Assert.AreEqual(0, messages.Questions.Count);
	});

	[TestMethod]
	public void ABackupWhoseFileIsGone_IsSkippedAndDropped() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);
		var bin = new RecordingBin();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Deleted.txt.backup"), "text of a file that was deleted");
			},
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(0, documents.GetModifiedDocuments().Count, "A file that is gone is not brought back by its backup.");
		Assert.AreEqual(1, bin.Moved.Count);
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Deleted.txt")));
	});

	private sealed class OrderProbe : IMessageBoxService
	{
		public Func<int>? TabsWhenAsked { get; set; }

		public int TabCountAtTheQuestion { get; private set; } = -1;

		public Task<MessageBoxOutcome> ShowAsync(
			string message,
			string? caption = null,
			MessageBoxButtons buttons = MessageBoxButtons.OK,
			MessageBoxIcon icon = MessageBoxIcon.None,
			MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
			CancellationToken cancellationToken = default)
		{
			TabCountAtTheQuestion = TabsWhenAsked?.Invoke() ?? -2;

			return Task.FromResult(MessageBoxOutcome.No);
		}

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}

	[TestMethod]
	public void YesLeavesABackupWhoseRestoreFailed_AndBinsTheOthers() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);
		var bin = new RecordingBin();
		FileStream? lockedBackup = null;

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			},
			beforeSteps: studio =>
			{
				// Another program holds the backup of Script.txt, so its text cannot be read: it may be the only copy of what the user typed.
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt.backup"), "[Language]\r\n; the only copy\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt.backup"), "[Strings]\r\nHello\r\n");
				lockedBackup = new FileStream(Path.Combine(studio.ScriptFolder, "Script.txt.backup"), FileMode.Open, FileAccess.Read, FileShare.None);
			});

		lockedBackup!.Dispose();

		Assert.AreEqual(1, bin.Moved.Count, "Only the backup that was restored is binned.");
		StringAssert.EndsWith(bin.Moved[0], "English.txt.backup");
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt.backup")), "The backup that could not be restored stays, with its text.");
	});

	[TestMethod]
	public void ACancelledSystemDialog_DoesNotAbortTheOtherBackups() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);
		var bin = new RecordingBin { FailFirstWith = new OperationCanceledException() };

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		// The start up carried on (the studio is up and shows its tab), and the second backup was still handled.
		Assert.IsNotNull(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab);
		Assert.AreEqual(1, bin.Moved.Count);
	});

	[TestMethod]
	public void OnAVolumeWithNoRecycleBin_TheUserIsAskedBeforeAnythingIsDeleted_AndNoLeavesTheFiles() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.No);
		var bin = new RecordingBin { Available = false };

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		Assert.AreEqual(2, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[1].Message, "recycle bin");
		StringAssert.Contains(messages.Questions[1].Message, "Script.txt.backup");
		Assert.AreEqual(0, bin.Moved.Count);
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt.backup")), "Nothing is deleted for good without a yes.");
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "English.txt.backup")));
	});

	[TestMethod]
	public void OnAVolumeWithNoRecycleBin_YesDeletesThemForGood() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);
		var bin = new RecordingBin { Available = false };

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IRecycleBin>(bin);
			});

		Assert.AreEqual(0, bin.Moved.Count);
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt.backup")));
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "English.txt.backup")));
	});

	private sealed class RecordingBin : IRecycleBin
	{
		public List<string> Moved { get; } = [];

		public bool Available { get; init; } = true;

		public Exception? FailFirstWith { get; init; }

		private bool _failed;

		public bool CanRecycle(string path)
			=> Available;

		public void Move(string path)
		{
			if (FailFirstWith is not null && !_failed)
			{
				_failed = true;

				throw FailFirstWith;
			}

			Moved.Add(path);

			File.Delete(path);
		}
	}
}
