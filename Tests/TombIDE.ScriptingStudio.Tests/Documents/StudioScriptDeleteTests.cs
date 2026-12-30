using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.RecycleBin;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The delete of a script file for the host: what is refused before the question, the question itself, and what is left when it fails.
/// </summary>
[TestClass]
public class StudioScriptDeleteTests
{
	private const string Text = "[Strings]\r\nCaves\r\n";

	private readonly ScriptedMessageBox _messages = new();
	private readonly TestBin _bin = new();

	private Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				foreach (string file in new[] { "Script.txt", "English.txt", "Extra.txt" })
					File.WriteAllText(Path.Combine(studio.ScriptFolder, file), Text);
			},
			configure: services => services.AddSingleton<IRecycleBin>(_bin).AddSingleton<IMessageBoxService>(_messages),
			gameVersion: TRVersion.Game.TRNG,
			mainScriptName: "Script.txt",
			hasLanguageFile: true);

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string path)
		=> DocumentSession.GetView(await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(path, editorId: TextStudioEditor.Id)) ?? throw new AssertFailedException(path + " did not open.");

	[TestMethod]
	public void AFileGoesWithItsTab_AndTheNoticeNamesWhoDidIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StudioScripts scripts = studio.Services.GetRequiredService<StudioScripts>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Extra.txt");
		object origin = new();
		List<object?> told = [];

		scripts.Changed += (_, e) =>
		{
			if (e.Path == path)
				told.Add(e.Origin);
		};

		_ = await OpenAsync(studio, path);
		_messages.Enqueue(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		StudioScriptEditReport kept = await scripts.AskToDeleteAsync("Extra.txt");

		Assert.AreEqual((StudioScriptEditProblem.Declined, "Extra.txt"), (kept.Problem, kept.Path));
		Assert.AreEqual(StudioScriptEditProblem.None, (await scripts.AskToDeleteAsync("Extra.txt")).Problem);
		Assert.AreEqual(2, _messages.Questions.Count);
		StringAssert.Contains(_messages.Questions[0].Message, "Extra.txt");
		Assert.IsTrue(File.Exists(path), "The question deletes nothing.");

		Assert.IsTrue((await scripts.DeleteAsync("Extra.txt", origin)) is { Problem: StudioScriptEditProblem.None, IsChanged: true, IsRecycled: true });
		CollectionAssert.AreEqual(new[] { path }, _bin.Moved);
		Assert.IsFalse(File.Exists(path));
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)));
		await WpfTestHost.WaitUntilAsync(() => told.Count > 0, "the delete was told");
		Assert.IsTrue(told.All(notice => ReferenceEquals(notice, origin)));

		// A new file under the name is nothing of the delete.
		told.Clear();
		File.WriteAllText(path, Text);
		await WpfTestHost.WaitUntilAsync(() => told.Count > 0, "the new file was told");
		Assert.IsTrue(told.All(static notice => notice is null));
	});

	[TestMethod]
	public void WhatCannotBeDeletedIsNotAskedAbout() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StudioScripts scripts = studio.Services.GetRequiredService<StudioScripts>();
		ScriptEditorView view = await OpenAsync(studio, Path.Combine(studio.ScriptFolder, "Extra.txt"));

		view.Editor.Document.Insert(0, "; mine\r\n");

		foreach ((string file, StudioScriptEditProblem problem) in new[]
		{
			("Script.txt", StudioScriptEditProblem.RequiredByEngine),
			("Extra.txt", StudioScriptEditProblem.Unsaved),
			("Missing.txt", StudioScriptEditProblem.Missing),
			(@"..\Notes.txt", StudioScriptEditProblem.NoScript),
			(string.Empty, StudioScriptEditProblem.NoScript)
		})
		{
			Assert.AreEqual(problem, scripts.CheckDelete(file).Problem, file);
			Assert.AreEqual(problem, (await scripts.AskToDeleteAsync(file)).Problem, file);
			Assert.AreEqual(problem, (await scripts.DeleteAsync(file, null)).Problem, file);
		}

		Assert.AreEqual(0, _messages.Questions.Count);
		Assert.AreEqual(0, _bin.Moved.Count);
	});

	[TestMethod]
	public void AFileThatTheBinDoesNotTakeStays() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StudioScripts scripts = studio.Services.GetRequiredService<StudioScripts>();
		string path = Path.Combine(studio.ScriptFolder, "Extra.txt");
		ScriptEditorView view = await OpenAsync(studio, path);

		_bin.Failure = new IOException("The bin is full.");

		StudioScriptEditReport report = await scripts.DeleteAsync(path, new object());

		Assert.AreEqual((StudioScriptEditProblem.Failed, false, "Extra.txt"), (report.Problem, report.IsChanged, report.Path));
		StringAssert.Contains(report.Detail, "The bin is full.");
		Assert.AreEqual(Text, File.ReadAllText(path));
		Assert.AreEqual(Text, view.Editor.Text);

		// The studio stops, and what waits is refused.
		_bin.Failure = null;
		await studio.Services.GetRequiredService<ScriptEditing>().StopAsync(CancellationToken.None);
		Assert.AreEqual(StudioScriptEditProblem.Closed, (await scripts.DeleteAsync(path, null)).Problem);
		Assert.IsTrue(File.Exists(path));
	});

	[TestMethod]
	public void ADriveWithoutABinIsNamedInTheQuestion_AndTheFileStays() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_messages.Enqueue(MessageBoxOutcome.No, MessageBoxOutcome.No);

		StudioScripts scripts = studio.Services.GetRequiredService<StudioScripts>();

		_ = await scripts.AskToDeleteAsync("Extra.txt");
		_bin.HasBin = false;
		_ = await scripts.AskToDeleteAsync("Extra.txt");

		Assert.AreEqual(2, _messages.Questions.Count);
		Assert.AreNotEqual(_messages.Questions[0].Message, _messages.Questions[1].Message);

		StudioScriptEditReport report = await scripts.DeleteAsync("Extra.txt", null);

		Assert.AreEqual((StudioScriptEditProblem.Failed, false, false), (report.Problem, report.IsChanged, report.IsRecycled));
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Extra.txt")));
	});

	// Wine has no recycle bin. As the one of Windows, it refuses what it could only delete for good.
	private sealed class TestBin : IRecycleBin
	{
		public List<string> Moved { get; } = [];

		public bool HasBin { get; set; } = true;

		public Exception? Failure { get; set; }

		public bool CanRecycle(string path)
			=> HasBin;

		public void Move(string path)
		{
			if (Failure is not null)
				throw Failure;

			WindowsRecycleBin.ThrowUnlessMoved(path, new RecycleResult(HasBin ? RecycleOutcome.Recycled : RecycleOutcome.Refused));

			File.Delete(path);
			Moved.Add(path);
		}
	}
}
