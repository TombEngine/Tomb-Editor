using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The edits of script files that the user looks at first: what the window shows, the edit that is left of the choice, and what refuses it.
/// </summary>
[TestClass]
public class StudioScriptReviewTests
{
	private const string Script = "[Level]\r\nName= Caves\r\nHorizon= 1\r\nColour= 2\r\nLevel= DATA\\CAVES, 110\r\n";
	private const string Strings = "[Strings]\r\nCaves\r\n";

	private readonly ScriptedChangeReviewPrompt _prompt = new();

	private Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(PathOf(studio, "Script.txt"), Script);
				File.WriteAllText(PathOf(studio, "English.txt"), Strings);
			},
			configure: services => services.AddSingleton<IChangeReviewPrompt>(_prompt));

	private static string PathOf(StudioHarness studio, string file)
		=> Path.Combine(studio.ScriptFolder, file);

	private static DocumentUri UriOf(StudioHarness studio, string file)
		=> DocumentUri.FromLocalPath(PathOf(studio, file));

	private static StudioScripts Scripts(StudioHarness studio)
		=> studio.Services.GetRequiredService<StudioScripts>();

	private static async Task<string> ReadAsync(StudioHarness studio, string file)
		=> (await Scripts(studio).ReadAsync(file))!.Text;

	private static TextPositionRange At(int line, int from, int to)
		=> new(new TextPosition(line, from), new TextPosition(line, to));

	private static StudioScriptEdit Edit(params StudioScriptChange[] changes)
		=> new("Tidy up", changes) { Origin = "tidy" };

	private static StudioScriptEdit TwoPlaces { get; } = Edit(new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioReplaceText("Script.txt", At(4, 12, 17), "TEMPLE"), new StudioSetText("English.txt", "[Strings]\nTemple\n"));

	[TestMethod]
	public void TheUserSeesTheEdit_AndWhatIsChosenIsMadeAsOneStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();

		_prompt.Answer = static model =>
		{
			model.Documents[0].Hunks[1].IsAccepted = false;

			return Task.FromResult(true);
		};

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true }, await Scripts(studio).CheckReviewAsync(TwoPlaces));
		Assert.AreEqual(0, _prompt.Shown.Count);

		StudioScriptReview review = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy (extension)", offersToSave: true);
		ChangeReviewModel shown = _prompt.Shown.Single();

		Assert.AreEqual("Review the change of Tidy (extension)", shown.Texts.Caption);
		Assert.AreEqual("Tidy up", shown.Description);
		Assert.IsTrue(shown.OffersToSave);
		Assert.AreEqual(3, shown.HunkCount);

		Assert.AreEqual(StudioScriptEditProblem.None, review.Report.Problem);
		CollectionAssert.AreEqual(new[] { new StudioReviewedScript(PathOf(studio, "Script.txt"), 1, 1), new StudioReviewedScript(PathOf(studio, "English.txt"), 1, 0) }, review.Files.ToArray());
		Assert.AreEqual(("Tidy up", "tidy", true), (review.Edit!.Title, review.Edit.Origin, review.Edit.LeavesUnsaved), "Nobody said that it is to be saved.");
		Assert.AreEqual(Script, await ReadAsync(studio, "Script.txt"), "The question changes nothing.");

		Assert.IsTrue((await Scripts(studio).EditAsync(review.Edit)).IsChanged);
		Assert.AreEqual(Script.Replace("Name= Caves", "Name= Temple", StringComparison.Ordinal), await ReadAsync(studio, "Script.txt"));
		Assert.AreEqual("[Strings]\r\nTemple\r\n", await ReadAsync(studio, "English.txt"));
		Assert.AreEqual(Script, File.ReadAllText(PathOf(studio, "Script.txt")));

		UndoHistory history = documents.Undo.GetOrCreateHistory(UriOf(studio, "Script.txt"));

		StringAssert.Contains(history.NextUndoDescription, "Tidy up");
		_ = await documents.Undo.UndoAsync(history);
		Assert.AreEqual(Script, await ReadAsync(studio, "Script.txt"));
		Assert.AreEqual(Strings, await ReadAsync(studio, "English.txt"));
	});

	[TestMethod]
	public void TheFilesAreSaved_WhenTheUserSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_prompt.Answer = static model =>
		{
			model.IsSaving = true;

			return Task.FromResult(true);
		};

		StudioScriptReview review = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: true);

		Assert.IsTrue((await Scripts(studio).EditAsync(review.Edit!)).IsChanged);
		Assert.AreEqual(Script.Replace("Caves", "Temple", StringComparison.Ordinal).Replace("CAVES", "TEMPLE", StringComparison.Ordinal), File.ReadAllText(PathOf(studio, "Script.txt")));

		// A model that says so without the offer does not count.
		review = await Scripts(studio).AskToReviewAsync(Edit(new StudioSetText("Script.txt", "")), "Tidy", offersToSave: false);
		Assert.IsTrue(review.Edit!.LeavesUnsaved);
	});

	[TestMethod]
	public void WhatCannotBeShown_IsRefusedWithoutAWindow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();
		var good = new StudioSetText("English.txt", "[Strings]\n");

		await CheckAsync(StudioScriptEditProblem.NotReviewable, 1, good, new StudioCreateScript("New.txt", ""));
		await CheckAsync(StudioScriptEditProblem.NotReviewable, 0, new StudioRenameScript("English.txt", "French.txt"), good);
		await CheckAsync(StudioScriptEditProblem.Missing, 1, good, new StudioSetText("Missing.txt", ""));
		await CheckAsync(StudioScriptEditProblem.Changed, 0, new StudioSetText("Script.txt", "", ExpectedRevision: 1), good);
		await CheckAsync(StudioScriptEditProblem.TooLong, 1, good, new StudioSetText("Script.txt", new string('\n', ChangeReviewer.MaxLinesPerDocument)));

		StudioScriptEdit same = Edit(new StudioSetText("Script.txt", Script));

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None), await Scripts(studio).CheckReviewAsync(same));
		Assert.IsNull((await Scripts(studio).AskToReviewAsync(same, "Tidy", offersToSave: false)).Edit);
		Assert.AreEqual(0, _prompt.Shown.Count);

		async Task CheckAsync(StudioScriptEditProblem problem, int index, params StudioScriptChange[] changes)
		{
			foreach (StudioScriptEditReport report in new[] { await Scripts(studio).CheckReviewAsync(Edit(changes)), (await Scripts(studio).AskToReviewAsync(Edit(changes), "Tidy", offersToSave: false)).Report })
			{
				Assert.AreEqual((problem, index), (report.Problem, report.Change ?? -1), report.ToString());
				Assert.IsFalse(report.IsChanged);
			}
		}
	});

	[TestMethod]
	public void AUserWhoChoosesNothing_HasDeclined() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_prompt.Answer = static _ => Task.FromResult(false);
		Assert.AreEqual(StudioScriptEditProblem.Declined, (await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false)).Report.Problem);

		_prompt.Answer = static model =>
		{
			model.SetAll(false);

			return Task.FromResult(true);
		};

		StudioScriptReview none = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false);

		Assert.AreEqual(StudioScriptEditProblem.Declined, none.Report.Problem);
		Assert.IsNull(none.Edit);
		Assert.AreEqual(Script, await ReadAsync(studio, "Script.txt"));
	});

	[TestMethod]
	public void ATextThatBecomesAnother_KeepsTheWholeEditBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StudioScriptReview review = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false);

		// Something else changes the text after the answer.
		_ = await Scripts(studio).EditAsync(Edit(new StudioSetText("English.txt", "[Strings]\nMine\n")));

		StudioScriptEditReport report = await Scripts(studio).EditAsync(review.Edit!);

		Assert.AreEqual(StudioScriptEditProblem.Changed, report.Problem);
		Assert.AreEqual(Script, await ReadAsync(studio, "Script.txt"), "Nothing of the edit is done.");
		Assert.AreEqual("[Strings]\r\nMine\r\n", await ReadAsync(studio, "English.txt"));
	});

	[TestMethod]
	public void AnExtensionThatCancels_AndAStudioThatStops_EndTheQuestion() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness studio = await StartAsync();

		await using (studio)
		{
			using var cancellation = new CancellationTokenSource();
			TaskCompletionSource<bool> closed = new();

			_prompt.Answer = _ => closed.Task;

			Task<StudioScriptReview> asking = Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false, cancellation.Token);

			await WpfTestHost.WaitUntilAsync(() => _prompt.Shown.Count == 1, "the window");
			cancellation.Cancel();
			closed.SetResult(false);
			_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => asking);

			closed = new();
			asking = Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false);
			await WpfTestHost.WaitUntilAsync(() => _prompt.Shown.Count == 2, "the window");
			await studio.Services.GetRequiredService<ScriptReviewing>().StopAsync(CancellationToken.None);
			closed.SetResult(true);
			Assert.AreEqual(StudioScriptEditProblem.Closed, (await asking).Report.Problem, "An answer that comes too late is none.");
			Assert.AreEqual(Script, await ReadAsync(studio, "Script.txt"));
		}
	});
}
