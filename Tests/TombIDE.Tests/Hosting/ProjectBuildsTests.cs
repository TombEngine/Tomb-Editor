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

		Assert.AreEqual((OutcomeKind.Refused, 0), (outcome.Kind, _parts.Builder.Requests.Count));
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
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(builds.BuildLevelsAsync(new ProjectId(session.Session.Id))).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildIsToldApartFromTheWorkThatItComesFrom() => WpfTestHost.Run(() =>
	{
		ProjectBuilds builds = CreateBuilds();
		ProjectSessionViewModel session = Open();
		var step = new AsyncLocal<string?>();
		List<string?> told = [];

		builds.LevelsBuilt += _ =>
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
