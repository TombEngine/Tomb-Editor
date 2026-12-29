using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using TombIDE.Core.Build;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The builds that extensions ask for, over a whole shell with the pages of the program: what keeps one from starting, and how they are told.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectBuildsTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectBuilds CreateBuilds()
	{
		var dispatcher = UiDispatcher.FromCurrent();

		return new ProjectBuilds(_parts.Shell, new OpenStudios(_parts.Shell, dispatcher), new ProjectOpening(_parts.Shell, _parts.Text), new ExtensionNotices(new OpenProjectsTests.RecordedMessages(), dispatcher), _parts.Messenger, _parts.Text, dispatcher);
	}

	private ProjectSessionViewModel Open()
	{
		ProjectSessionViewModel session = WpfTestHost.Await(_parts.OpenAsync("First", EngineIds.Ten));

		WpfTestHost.Await(session.WhenStartedAsync());

		return session;
	}

	[TestMethod]
	[Timeout(120000)]
	public void ABuildDoesNotStartInAProjectThatWasClosedWhileTheLevelsWereRead() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		ProjectSessionViewModel session = Open();
		Task<LevelBuildOutcome> build = builds.BuildLevelsAsync(new ProjectId(session.Session.Id));

		Assert.IsFalse(build.IsCompleted, "The levels are read.");
		_ = WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session));

		LevelBuildOutcome outcome = WpfTestHost.Await(build);

		Assert.AreEqual((BuildEnd.Refused, 0), (outcome.End, _parts.Builder.Requests.Count));
		Assert.IsTrue(outcome.Refusal is RefusalKind.NothingOpen or RefusalKind.Busy, outcome.ToString());
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildDoesNotStartInAProjectThatGotBusyWhileTheLevelsWereRead() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		ProjectSessionViewModel session = Open();
		Task<LevelBuildOutcome> build = builds.BuildLevelsAsync(new ProjectId(session.Session.Id));

		Assert.IsFalse(build.IsCompleted, "The levels are read.");

		using (session.BeginOperation("Publish"))
			Assert.AreEqual(RefusalKind.Busy, WpfTestHost.Await(build).Refusal);

		Assert.AreEqual(0, _parts.Builder.Requests.Count);
		Assert.AreEqual(BuildEnd.Done, WpfTestHost.Await(builds.BuildLevelsAsync(new ProjectId(session.Session.Id))).End);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildThatTheExtensionEndsIsCancelled_AlsoBeforeItBegan() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		var project = new ProjectId(Open().Session.Id);
		using var cancellation = new CancellationTokenSource();

		_parts.Builder.Gate = new TaskCompletionSource();

		Task<LevelBuildOutcome> build = builds.BuildLevelsAsync(project, cancellationToken: cancellation.Token);

		WpfTestHost.WaitUntil(() => _parts.Builder.Requests.Count > 0, "the build");
		cancellation.Cancel();

		Assert.AreEqual((BuildEnd.Cancelled, null, null), (WpfTestHost.Await(build).End, build.Result.Reason, build.Result.Refusal));
		Assert.AreEqual(BuildEnd.Cancelled, WpfTestHost.Await(builds.BuildLevelsAsync(project, cancellationToken: cancellation.Token)).End);
		Assert.AreEqual(BuildEnd.Cancelled, WpfTestHost.Await(builds.BuildScriptAsync(project, cancellation.Token)).End);
		Assert.AreEqual(1, _parts.Builder.Requests.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildThatTheEndOfTheProgramCancelsIsToldBeforeIt() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		var project = new ProjectId(Open().Session.Id);
		var editor = new TaskCompletionSource();
		List<BuildEnd> told = [];

		builds.LevelBuildEnded += notice =>
		{
			told.Add(notice.Outcome.End);

			return Task.CompletedTask;
		};

		_parts.Builder.Gate = new TaskCompletionSource();
		_parts.Builder.Ending = editor.Task;

		Task<LevelBuildOutcome> build = builds.BuildLevelsAsync(project);

		WpfTestHost.WaitUntil(() => _parts.Builder.Requests.Count > 0, "the build");

		Task<bool> end = _parts.Shell.CloseAllToEndAsync();

		WpfTestHost.WaitUntil(() => _parts.Shell.IsEnding, "the close of the project");
		WpfTestHost.Flush();
		Assert.AreEqual((false, 0), (end.IsCompleted, told.Count), "Tomb Editor has not ended yet.");

		editor.SetResult();
		Assert.IsTrue(WpfTestHost.Await(end));
		Assert.AreEqual(BuildEnd.Cancelled, told.Single());
		Assert.AreEqual(BuildEnd.Cancelled, WpfTestHost.Await(build).End);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildThatDoesNotEndHoldsUpTheEndOfTheProgramOnlyAWhile() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		var project = new ProjectId(Open().Session.Id);

		_parts.Builder.Gate = new TaskCompletionSource();
		_parts.Builder.Ending = new TaskCompletionSource().Task;

		Task<LevelBuildOutcome> build = builds.BuildLevelsAsync(project);

		WpfTestHost.WaitUntil(() => _parts.Builder.Requests.Count > 0, "the build");

		Task<bool> end = _parts.Shell.CloseAllToEndAsync();

		WpfTestHost.WaitUntil(() => end.IsCompleted, "the end of the program", 60000);
		Assert.AreEqual((true, false), (end.Result, build.IsCompleted));
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildThatNoExtensionHearsOf_DoesNotHoldUpTheEndOfTheProgram() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		ProjectSessionViewModel session = Open();

		builds.ScriptBuildEnded += static _ => Task.CompletedTask;
		_ = _parts.Messenger.Send(new BuildStateChangedMessage(session.Session, true));

		Task<bool> end = _parts.Shell.CloseAllToEndAsync();

		WpfTestHost.WaitUntil(() => _parts.Shell.IsEnding, "the close of the project");
		WpfTestHost.Flush();
		Assert.IsTrue(end.IsCompletedSuccessfully);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildIsToldApartFromTheWorkThatItComesFrom() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		ProjectSessionViewModel session = Open();
		var step = new AsyncLocal<string?>();
		List<string?> told = [];

		builds.LevelBuildEnded += _ =>
		{
			told.Add(step.Value);

			return Task.CompletedTask;
		};

		step.Value = "the undo step of the user";
		_ = _parts.Messenger.Send(new LevelsBuiltMessage(session.Session, BuildRequest.ForProject(session.Session.Project)!, new BuildResult(BuildOutcome.Succeeded, 0, [], null)));
		step.Value = null;
		WpfTestHost.WaitUntil(() => told.Count > 0, "the notice");

		Assert.IsNull(told.Single());
	});
}
