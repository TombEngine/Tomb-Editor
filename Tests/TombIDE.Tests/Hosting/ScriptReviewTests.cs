using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TestSupport;
using TombIDE.Core.Projects;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// Reviews of several edits at once and those that end early, over the composition of the program with real script editors and the real window.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ScriptReviewTests
{
	private const string Script = "; one\r\n; two\r\n";

	private readonly FixtureWorkspace _workspace = new();
	private readonly ExtensionFolder _folder = new();
	private readonly List<string> _shown = [];

	private Ide _ide = null!;
	private int _mostOpen;
	private bool _opensLate;

	/// <summary>What the user does with the window as soon as it is there.</summary>
	private Action<ChangeReviewModel> _answer = static model => model.ApplyCommand.Execute(null);

	/// <summary>What happens when a review has its turn and compares the texts next.</summary>
	private Action _beforeComparison = static () => { };

	[TestCleanup]
	public void Delete()
	{
		WpfTestHost.Run(() => _ide?.Dispose());
		_folder.Dispose();
		_workspace.Dispose();
	}

	[TestMethod]
	[Timeout(180000)]
	public void TwoProjectsAtOnce_HaveOneWindowAfterTheOther_AndBothEditsAreMade() => WpfTestHost.Run(() =>
	{
		ScriptEdits edits = Start();
		ProjectSessionViewModel first = Open("First");
		ProjectSessionViewModel second = Open("Second");
		List<string> seen = [];

		_answer = model =>
		{
			seen.Add($"{model.Description} over {_ide.Get<ShellViewModel>().ActiveSession!.Name}, {ReadBoth()}");
			model.ApplyCommand.Execute(null);
		};

		Task<ScriptReviewOutcome> one = edits.ReviewAsync(Review(first, "First", "; one", "; 1"));
		Task<ScriptReviewOutcome> two = edits.ReviewAsync(Review(second, "Second", "; one", "; 1"));

		ScriptReviewOutcome[] outcomes = WpfTestHost.Await(Task.WhenAll(one, two));

		Assert.AreEqual("Done, Done", string.Join(", ", outcomes.Select(static outcome => outcome.Kind + outcome.Reason)));

		// Which one is first depends on how fast each script editor starts.
		string other = seen[0].StartsWith("First", StringComparison.Ordinal) ? "Second" : "First";
		string front = other == "First" ? "Second" : "First";

		CollectionAssert.AreEqual(new[] { $"{front} over {front}, 0 made", $"{other} over {other}, 1 made" }, seen);
		Assert.AreEqual(1, _mostOpen);
		Assert.IsFalse(_opensLate, "The window is there as soon as it is asked for, so another question sees it.");

		string ReadBoth()
			=> new[] { first, second }.Count(session => ReadText(session).Contains("; 1", StringComparison.Ordinal)) + " made";
	});

	[TestMethod]
	[Timeout(180000)]
	public void TwoEditsOfOneProjectAtOnce_AreBothMade_OrTheSecondOneIsRefusedWithoutAWindow() => WpfTestHost.Run(() =>
	{
		ScriptEdits edits = Start();
		ProjectSessionViewModel session = Open("First");
		string file = PathOf(session);
		string? shownBefore = null;

		_answer = model =>
		{
			shownBefore = model.Documents.Single().OldText;
			model.ApplyCommand.Execute(null);
		};

		// Each puts a line in, so both can be made whichever text they find.
		ScriptReviewOutcome[] outcomes = WpfTestHost.Await(Task.WhenAll(
			edits.ReviewAsync(new ScriptReview(IdOf(session), "Top", [new ReplaceText(file, new TextRange(new TextPlace(1, 1), new TextPlace(1, 1)), "; top\r\n")])),
			edits.ReviewAsync(new ScriptReview(IdOf(session), "Other", [new ReplaceText(file, new TextRange(new TextPlace(1, 1), new TextPlace(1, 1)), "; other\r\n")]))));

		Assert.AreEqual("Done, Done", string.Join(", ", outcomes.Select(static outcome => outcome.Kind + outcome.Reason)));
		Assert.AreEqual(2, _shown.Count);
		Assert.AreEqual(_shown[0] == "Top" ? "; top\r\n" + Script : "; other\r\n" + Script, shownBefore, "The second one is about the text that the first one left.");

		// Two edits that name the text that they were made for cannot both be made.
		long revision = WpfTestHost.Await(StudioOf(session).Scripts.ReadAsync(file))!.Revision;

		outcomes = WpfTestHost.Await(Task.WhenAll(
			edits.ReviewAsync(new ScriptReview(IdOf(session), "A", [new SetText(file, "; a\r\n") { ExpectedRevision = revision }])),
			edits.ReviewAsync(new ScriptReview(IdOf(session), "B", [new SetText(file, "; b\r\n") { ExpectedRevision = revision }]))));

		Assert.AreEqual("Changed, ", string.Join(", ", outcomes.OrderBy(static outcome => outcome.Kind == OutcomeKind.Done).Select(static outcome => outcome.Refusal)));
		Assert.AreEqual(OutcomeKind.Done, outcomes.Single(static outcome => outcome.Refusal is null).Kind);
		Assert.AreEqual(3, _shown.Count, "Nobody is asked about an edit that cannot be made.");
	});

	[TestMethod]
	[Timeout(180000)]
	public void AWindowThatOpensDuringTheComparison_RefusesTheReview_AndNoneOpensOverIt() => WpfTestHost.Run(() =>
	{
		ScriptEdits edits = Start();
		ProjectSessionViewModel session = Open("First");

		// This is what every dialog does when it opens and when it closes.
		_beforeComparison = ComponentDispatcher.PushModal;

		ScriptReviewOutcome outcome = WpfTestHost.Await(edits.ReviewAsync(Review(session, "First", "; one", "; 1")));

		ComponentDispatcher.PopModal();
		Assert.AreEqual($"{RefusalKind.Busy} Close the window that is open over the main window of TombIDE first.", $"{outcome.Refusal} {outcome.Reason}");
		Assert.AreEqual(0, _shown.Count);

		_beforeComparison = static () => { };
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(edits.ReviewAsync(Review(session, "First", "; one", "; 1"))).Kind);
	});

	[TestMethod]
	[Timeout(180000)]
	public void ACancelOrACloseBeforeTheWindow_EndsAsSuch_AndTheNextReviewHasItsTurn() => WpfTestHost.Run(() =>
	{
		ScriptEdits edits = Start();
		ProjectSessionViewModel first = Open("First");
		ProjectSessionViewModel second = Open("Second");
		using var cancellation = new CancellationTokenSource();

		_beforeComparison = cancellation.Cancel;

		Task<ScriptReviewOutcome> canceled = edits.ReviewAsync(Review(first, "First", "; one", "; 1"), cancellation.Token);

		WpfTestHost.WaitUntil(() => canceled.IsCompleted, "the cancel");
		Assert.IsTrue(canceled.IsCanceled, canceled.Exception?.ToString());

		Task<bool>? closing = null;

		_beforeComparison = () => closing ??= _ide.Get<ShellViewModel>().CloseSessionAsync(first);

		ScriptReviewOutcome closed = WpfTestHost.Await(edits.ReviewAsync(Review(first, "First", "; one", "; 1")));

		// The review can see that the project closes, or that its script editor has ended.
		Assert.IsTrue(closed.Refusal is RefusalKind.Busy or RefusalKind.NothingOpen, closed.Refusal + closed.Reason);
		Assert.IsTrue(WpfTestHost.Await(closing!));
		Assert.AreEqual(0, _shown.Count);

		_beforeComparison = static () => { };
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(edits.ReviewAsync(Review(second, "Second", "; one", "; 1"))).Kind);
		CollectionAssert.AreEqual(new[] { "Second" }, _shown);
	});

	[TestMethod]
	[Timeout(180000)]
	public void ACloseOfAProjectWhoseReviewWaits_IsNotHeldUpByTheReviewOfAnother() => WpfTestHost.Run(() =>
	{
		ScriptEdits edits = Start();
		ProjectSessionViewModel first = Open("First");
		ProjectSessionViewModel second = Open("Second");
		Task<ScriptReviewOutcome>? waiting = null;
		bool isClosed = false;

		// The second review has the turn when the first one is asked for, and its project closes meanwhile.
		_beforeComparison = () =>
		{
			_beforeComparison = static () => { };
			waiting = edits.ReviewAsync(Review(first, "First", "; one", "; 1"));
			isClosed = WpfTestHost.Await(_ide.Get<ShellViewModel>().CloseSessionAsync(first));
		};

		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(edits.ReviewAsync(Review(second, "Second", "; one", "; 1"))).Kind);
		Assert.IsTrue(isClosed);
		Assert.AreEqual(RefusalKind.NothingOpen, WpfTestHost.Await(waiting!).Refusal);
		CollectionAssert.AreEqual(new[] { "Second" }, _shown);
	});

	private ScriptEdits Start()
	{
		_ide = new Ide(_folder, services => Ide.ConfigureStudio(services, studio => studio
			.AddScoped<IChangeReviewPrompt>(provider => new AnsweredWindow(ActivatorUtilities.CreateInstance<WpfChangeReviewPrompt>(provider), this))
			.AddScoped<IChangeReviewer>(provider => new WatchedReviewer(ActivatorUtilities.CreateInstance<ChangeReviewer>(provider), this))));

		return ActivatorUtilities.CreateInstance<ScriptEdits>(_ide.Provider, new ExtensionManifest("P.Tidy", "Tidy", "1.0", "P", "", "P.dll"));
	}

	private ProjectSessionViewModel Open(string name)
	{
		FixtureProject project = _workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false }, name);

		File.WriteAllText(Path.Combine(project.Root, project.ScriptFolder, "Script.txt"), Script);

		ProjectSessionViewModel session = WpfTestHost.Await(_ide.Get<ShellViewModel>().OpenProjectAsync(project.TrprojPath)).Session!;

		_ = StudioOf(session);

		return session;
	}

	private IStudioAccess StudioOf(ProjectSessionViewModel session)
		=> WpfTestHost.Await(_ide.Get<OpenStudios>().StartAsync(session, CancellationToken.None))!;

	private string ReadText(ProjectSessionViewModel session)
		=> WpfTestHost.Await(StudioOf(session).Scripts.ReadAsync(PathOf(session)))!.Text;

	private static ProjectId IdOf(ProjectSessionViewModel session)
		=> new(session.Session.Id);

	private static string PathOf(ProjectSessionViewModel session)
		=> Path.Combine(session.Session.Project.ScriptDirectory, "Script.txt");

	private static ScriptReview Review(ProjectSessionViewModel session, string title, string from, string to)
		=> new(IdOf(session), title, [new SetText(PathOf(session), Script.Replace(from, to, StringComparison.Ordinal))]);

	// Tells that the texts are compared next, which is after the second time that they are read.
	private sealed class WatchedReviewer(ChangeReviewer reviewer, ScriptReviewTests test) : IChangeReviewer
	{
		public Task<ChangeChoice> ChooseAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
		{
			int reads = 0;

			return reviewer.ChooseAsync(proposal, async (uri, token) =>
			{
				string? text = await readText(uri, token);

				if (++reads == 2)
					test._beforeComparison();

				return text;
			}, cancellationToken);
		}

		public Task<ChangeChoice> ReviewAsync(ChangeProposal proposal, Func<DocumentUri, CancellationToken, Task<string?>> readText, CancellationToken cancellationToken)
			=> throw new NotSupportedException();
	}

	// The real window, which is answered when it waits for the user.
	private sealed class AnsweredWindow(WpfChangeReviewPrompt window, ScriptReviewTests test) : IChangeReviewPrompt
	{
		public bool IsBlocked => window.IsBlocked;

		public Task<bool> ShowAsync(ChangeReviewModel model, CancellationToken cancellationToken)
		{
			test._shown.Add(model.Description);

			_ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
			{
				test._mostOpen = Math.Max(test._mostOpen, Application.Current.Windows.OfType<ChangeReviewWindow>().Count());
				test._answer(model);
			});

			Task<bool> answer = window.ShowAsync(model, cancellationToken);

			test._opensLate |= !answer.IsCompleted;

			return answer;
		}
	}
}
