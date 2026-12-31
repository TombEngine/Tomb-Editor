using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System.IO;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF.Services.Abstract;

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

	private Task<StudioHarness> StartAsync(Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(PathOf(studio, "Script.txt"), Script);
				File.WriteAllText(PathOf(studio, "English.txt"), Strings);
			},
			configure: services =>
			{
				_ = services.AddSingleton<IChangeReviewPrompt>(_prompt);
				configure?.Invoke(services);
			});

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
	public void ADescriptionIsForTheWindow_AndTheTitleForUndo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();
		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();

		_prompt.Answer = static _ => Task.FromResult(true);

		foreach (string blank in new[] { "", "  " })
			_ = await Scripts(studio).AskToReviewAsync(TwoPlaces with { Description = blank }, "Tidy", offersToSave: false);

		StudioScriptReview review = await Scripts(studio).AskToReviewAsync(TwoPlaces with { Description = "The caves are a temple now,\nin every text." }, "Tidy", offersToSave: false);

		CollectionAssert.AreEqual(new[] { "Tidy up", "Tidy up", "The caves are a temple now, in every text." }, _prompt.Shown.Select(static model => model.Description).ToArray());

		_ = await Scripts(studio).EditAsync(review.Edit!);
		StringAssert.Contains(documents.Undo.GetOrCreateHistory(UriOf(studio, "Script.txt")).NextUndoDescription, "Tidy up");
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

		StudioReviewedScript[] shown = [new(PathOf(studio, "Script.txt"), 0, 2), new(PathOf(studio, "English.txt"), 0, 1)];

		_prompt.Answer = static _ => Task.FromResult(false);

		StudioScriptReview rejected = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false);

		Assert.AreEqual(StudioScriptEditProblem.Declined, rejected.Report.Problem);
		CollectionAssert.AreEqual(shown, rejected.Files.ToArray());

		_prompt.Answer = static model =>
		{
			model.SetAll(false);

			return Task.FromResult(true);
		};

		StudioScriptReview none = await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false);

		Assert.AreEqual(StudioScriptEditProblem.Declined, none.Report.Problem);
		CollectionAssert.AreEqual(shown, none.Files.ToArray());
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

			Task<StudioScriptReview> asking = Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false, cancellationToken: cancellation.Token);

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

	[TestMethod]
	public void TheNextReview_HasItsTurnWhenTheEditIsMade_AndIsAboutTheTextOfThen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();
		StudioScripts scripts = Scripts(studio);
		TaskCompletionSource<bool> answer = new();
		TaskCompletionSource made = new();

		_prompt.Answer = _ => answer.Task;

		Task<StudioScriptReview> first = scripts.AskToReviewAsync(Edit(new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple")), "One", offersToSave: false, makeEdit: async review =>
		{
			await made.Task;
			Assert.IsTrue((await scripts.EditAsync(review.Edit!)).IsChanged);
		});

		await WpfTestHost.WaitUntilAsync(() => _prompt.Shown.Count == 1, "the window");

		Task<StudioScriptReview> second = scripts.AskToReviewAsync(Edit(new StudioReplaceText("Script.txt", At(3, 8, 9), "3")), "Two", offersToSave: false, makeEdit: async review => Assert.IsTrue((await scripts.EditAsync(review.Edit!)).IsChanged));
		Task<StudioScriptReview> outdated = scripts.AskToReviewAsync(Edit(new StudioSetText("Script.txt", "", TextRevision.Of(Script))), "Three", offersToSave: false);

		// Another caller, which makes the change itself, waits for the same turn.
		Task<ChangeChoice> other = studio.Services.GetRequiredService<IChangeReviewer>().ReviewAsync(
			new ChangeProposal("Four", "Tidy", [new ProposedText(UriOf(studio, "English.txt"), "[Strings]\r\nTemple\r\n")]),
			async (uri, cancellationToken) => (await scripts.ReadAsync(uri.LocalPath!, cancellationToken))?.Text,
			CancellationToken.None);

		answer.SetResult(true);
		await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
		Assert.AreEqual(1, _prompt.Shown.Count, "What the user agreed to is not made yet.");
		made.SetResult();

		Assert.AreEqual(StudioScriptEditProblem.None, (await first).Report.Problem);
		Assert.AreEqual(StudioScriptEditProblem.None, (await second).Report.Problem);
		Assert.AreEqual(StudioScriptEditProblem.Changed, (await outdated).Report.Problem, "It named the text that it was made for.");
		Assert.IsTrue((await other).IsAccepted);

		string temple = Script.Replace("Name= Caves", "Name= Temple", StringComparison.Ordinal);

		CollectionAssert.AreEqual(new[] { "Script.txt", "Script.txt", "English.txt" }, _prompt.Shown.Select(static model => model.Documents.Single().DisplayPath).ToArray());
		Assert.AreEqual(temple, _prompt.Shown[1].Documents.Single().OldText);
		Assert.AreEqual(temple.Replace("Colour= 2", "Colour= 3", StringComparison.Ordinal), await ReadAsync(studio, "Script.txt"));
		Assert.AreEqual("[Strings]\r\nTemple\r\n", await ReadAsync(studio, "English.txt"));
	});

	[TestMethod]
	public void AWaitForTheTurnThatEnds_KeepsNobodyWaiting_AndAnAnswerIsNotTakenBack() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness studio = await StartAsync();

		await using (studio)
		{
			StudioScripts scripts = Scripts(studio);
			StudioScriptEdit edit = Edit(new StudioSetText("English.txt", "[Strings]\nTemple\n"));
			using var cancellation = new CancellationTokenSource();
			using var late = new CancellationTokenSource();
			TaskCompletionSource<bool> answer = new();
			bool isMade = false;

			_prompt.Answer = _ => answer.Task;

			Task<StudioScriptReview> asking = scripts.AskToReviewAsync(edit, "One", offersToSave: false, cancellationToken: late.Token, makeEdit: async review => isMade = (await scripts.EditAsync(review.Edit!)).IsChanged);

			await WpfTestHost.WaitUntilAsync(() => _prompt.Shown.Count == 1, "the window");

			Task<StudioScriptReview> gone = scripts.AskToReviewAsync(edit, "Two", offersToSave: false, cancellationToken: cancellation.Token);

			cancellation.Cancel();
			await AssertCanceledAsync(gone);

			// The user has agreed when the cancel comes.
			late.Cancel();
			answer.SetResult(true);
			Assert.AreEqual(StudioScriptEditProblem.None, (await asking).Report.Problem);
			Assert.IsTrue(isMade);

			// An edit that fails with an exception gives its turn back too.
			_ = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => scripts.AskToReviewAsync(TwoPlaces, "Three", offersToSave: false, makeEdit: static _ => throw new InvalidOperationException()));

			// A studio that stops ends the wait of its reviews behind one of another project.
			using IDisposable turn = await studio.Services.GetRequiredService<ChangeReviewTurn>().TakeAsync(CancellationToken.None);

			gone = scripts.AskToReviewAsync(TwoPlaces, "Four", offersToSave: false);
			await studio.StopAsync();
			Assert.AreEqual(StudioScriptEditProblem.Closed, (await gone).Report.Problem);
			Assert.AreEqual(2, _prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void AWindowDoesNotOpenOverAnother_NorWhenTheHostSaysNo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_prompt.IsBlocked = true;
		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.NotShown), (await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false)).Report);

		InvalidOperationException refused = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => studio.Services.GetRequiredService<IChangeReviewer>().ReviewAsync(
			new ChangeProposal("Tidy", "Tidy", [new ProposedText(UriOf(studio, "English.txt"), "")]),
			async (uri, cancellationToken) => (await Scripts(studio).ReadAsync(uri.LocalPath!, cancellationToken))?.Text,
			CancellationToken.None));

		Assert.AreEqual(studio.Services.GetRequiredService<ILocalizationService>()["~TombIDE.ChangeReview.WindowOpen"], refused.Message);

		_prompt.IsBlocked = false;
		Assert.AreEqual(StudioScriptEditProblem.NotShown, (await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false, mayShow: static () => false)).Report.Problem);
		Assert.AreEqual(0, _prompt.Shown.Count);
		Assert.AreEqual(StudioScriptEditProblem.None, (await Scripts(studio).AskToReviewAsync(TwoPlaces, "Tidy", offersToSave: false, mayShow: static () => true)).Report.Problem);
	});

	[TestMethod]
	public void ACancelOrAStopDuringTheComparison_EndsAsSuch_WithoutAWindow() => WpfTestHost.RunAsync(async () =>
	{
		Action end = static () => { };
		StudioHarness studio = await StartAsync(services =>
		{
			_ = services.AddScoped<ChangeReviewer>();
			_ = services.AddScoped<IChangeReviewer>(provider => new WatchedReviewer(provider.GetRequiredService<ChangeReviewer>(), () => end()));
		});

		await using (studio)
		{
			// Every line differs, which is the slowest case.
			File.WriteAllText(PathOf(studio, "English.txt"), string.Concat(Enumerable.Range(0, 30000).Select(static i => "old " + i + "\r\n")));

			StudioScriptEdit edit = Edit(new StudioSetText("English.txt", string.Concat(Enumerable.Range(0, 30000).Select(static i => "new " + (i * 7) + "\r\n"))));
			using var cancellation = new CancellationTokenSource();

			end = cancellation.Cancel;
			await AssertCanceledAsync(Scripts(studio).AskToReviewAsync(edit, "Tidy", offersToSave: false, cancellationToken: cancellation.Token));

			end = () => _ = studio.Services.GetRequiredService<ScriptReviewing>().StopAsync(CancellationToken.None);
			Assert.AreEqual(StudioScriptEditProblem.Closed, (await Scripts(studio).AskToReviewAsync(edit, "Tidy", offersToSave: false)).Report.Problem);
			Assert.AreEqual(0, _prompt.Shown.Count);
		}
	});

	// Tells when the comparison begins, which is right after the second read of the text. What is told is posted then, so it comes before anything that the comparison posts at its end.
	private sealed class WatchedReviewer(ChangeReviewer reviewer, Action begins) : IChangeReviewer
	{
		public Task<ChangeChoice> ChooseAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
		{
			int reads = 0;

			return reviewer.ChooseAsync(proposal, async (uri, token) =>
			{
				string? text = await readText(uri, token);

				if (++reads == 2)
					_ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.Send, begins);

				return text;
			}, cancellationToken);
		}

		public Task<ChangeChoice> ReviewAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
			=> reviewer.ReviewAsync(proposal, readText, cancellationToken);
	}

	private static async Task AssertCanceledAsync(Task task)
	{
		try
		{
			await task;
		}
		catch (OperationCanceledException)
		{
			return;
		}

		Assert.Fail("It was not canceled.");
	}
}
