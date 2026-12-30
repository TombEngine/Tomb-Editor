using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.IO.Compression;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The release archives that extensions make, over a whole shell with the pages of the program.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectPublishingTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectPublishing CreatePublishing()
		=> new(new ProjectOpening(_parts.Shell, _parts.Text), _parts.Publisher, new PublishSteps(_parts.Publisher, _parts.StatusBar, _parts.Text), _parts.Prompts, _parts.Text, UiDispatcher.FromCurrent());

	private ProjectId Open(out ProjectSessionViewModel session)
	{
		FixtureProject fixture = _parts.Workspace.CreateProject(EngineIds.Ten, name: "First");

		FixtureContent.AddGameFiles(fixture);
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Data/moss_garden.ten", "level");
		session = WpfTestHost.Await(_parts.Shell.OpenProjectAsync(fixture.TrprojPath)).Session!;
		WpfTestHost.Await(session.WhenStartedAsync());

		return new ProjectId(session.Session.Id);
	}

	private static void Check(string reason, RefusalKind kind, Task<PublishOutcome> refused)
	{
		PublishOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual((OutcomeKind.Refused, kind, null), (outcome.Kind, outcome.Refusal, outcome.FileName), outcome.Reason);
		StringAssert.Contains(outcome.Reason, reason);
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheContentIsWhatTheArchiveGets() => WpfTestHost.Run(() =>
	{
		ProjectPublishing publishing = CreatePublishing();
		ProjectId id = Open(out ProjectSessionViewModel session);
		ReleaseContent content = WpfTestHost.Await(publishing.ReadContentAsync(id))!;
		var seen = new List<double>();
		PublishOutcome outcome = WpfTestHost.Await(publishing.PublishAsync(id, new Release { ReadmeText = "Have fun." }, new Listener(seen.Add)));

		Assert.IsNull(content.Obstacle);
		Assert.AreEqual((OutcomeKind.Done, content.SuggestedFileName, new FileInfo(content.SuggestedFileName).Length), (outcome.Kind, outcome.FileName, outcome.Size), outcome.Reason);
		Assert.IsTrue(content.Files.Any(static file => file.IsLevel && File.Exists(file.SourceFile)) && content.Files.Any(static file => !file.IsLevel));
		Assert.AreEqual(content.Files.Sum(static file => file.Size), content.Size);

		using ZipArchive archive = ZipFile.OpenRead(outcome.FileName!);

		CollectionAssert.AreEquivalent(content.Files.Select(static file => file.Path).Append("README.txt").ToArray(), archive.Entries.Select(static entry => entry.FullName).ToArray());
		Assert.AreEqual((archive.Entries.Count, 1.0), (outcome.FileCount, seen[^1]));
		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFileThatIsThereIsReplacedOnlyWhenTheUserAgrees() => WpfTestHost.Run(() =>
	{
		ProjectPublishing publishing = CreatePublishing();
		ProjectId id = Open(out _);
		string file = Path.Combine(_parts.Workspace.Root, "Release.zip");
		var release = new Release { FileName = file };

		File.WriteAllText(file, "old");
		_parts.Prompts.ConfirmAnswer = false;
		Check("Publish.Kept", RefusalKind.Declined, publishing.PublishAsync(id, release));
		Assert.AreEqual("old", File.ReadAllText(file));

		_parts.Prompts.ConfirmAnswer = true;
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(publishing.PublishAsync(id, release, new Listener(static _ => throw new InvalidOperationException("The bar is gone.")))).Kind);
		Assert.AreEqual(2, _parts.Prompts.Confirmations.Count(question => question.Contains("Publish.Replace", StringComparison.Ordinal) && question.Contains(file, StringComparison.Ordinal)), "The user did not choose the folder, so the question names it.");
		Assert.IsTrue(new FileInfo(file).Length > 3);

		File.SetAttributes(file, FileAttributes.ReadOnly);
		Check("NotReplaceable", RefusalKind.NotPossible, publishing.PublishAsync(id, release));
		File.SetAttributes(file, FileAttributes.Normal);
		Assert.AreEqual(2, _parts.Prompts.Confirmations.Count, "What is not possible is not asked.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatIsNotPossibleOrFailsIsAReason_AndTheOldFileStays() => WpfTestHost.Run(() =>
	{
		ProjectPublishing publishing = CreatePublishing();
		ProjectId id = Open(out ProjectSessionViewModel session);
		string file = Path.Combine(_parts.Workspace.Root, "Release.zip");

		Check("NotZip", RefusalKind.NotPossible, publishing.PublishAsync(id, new Release { FileName = Path.ChangeExtension(file, ".rar") }));
		Check("FolderMissing", RefusalKind.NotPossible, publishing.PublishAsync(id, new Release { FileName = Path.Combine(_parts.Workspace.Root, "none", "Release.zip") }));
		_ = Assert.ThrowsException<ArgumentException>(() => { _ = publishing.PublishAsync(id, new Release { FileName = "Release.zip" }); });

		using (session.BeginOperation("Update"))
			Check("Busy.Message", RefusalKind.Busy, publishing.PublishAsync(id));

		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(publishing.PublishAsync(id, cancellationToken: new CancellationToken(canceled: true))));

		File.WriteAllText(file, "old");
		_parts.Publisher.Inner = new BrokenPublisher(_parts.Publisher.Inner);
		Check("Error.Write", RefusalKind.Failed, publishing.PublishAsync(id, new Release { FileName = file }));
		Assert.AreEqual("old", File.ReadAllText(file));
		Assert.IsFalse(session.HasOperation);

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		Check("NotOpen", RefusalKind.NothingOpen, publishing.PublishAsync(id));
		Assert.IsNull(WpfTestHost.Await(publishing.ReadContentAsync(id)));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFileThatComesWhileTheArchiveIsWrittenStays() => WpfTestHost.Run(() =>
	{
		ProjectPublishing publishing = CreatePublishing();
		ProjectId id = Open(out _);
		string file = Path.Combine(_parts.Workspace.Root, "Release.zip");

		Check("Publish.Error.Write", RefusalKind.Failed, publishing.PublishAsync(id, new Release { FileName = file }, new Listener(_ => File.WriteAllText(file, "another file"))));
		Assert.AreEqual("another file", File.ReadAllText(file));
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count);
	});

	private sealed class Listener(Action<double> report) : IProgress<double>
	{
		public void Report(double value)
			=> report(value);
	}

	private sealed class BrokenPublisher(IPublishService inner) : IPublishService
	{
		public string SuggestFileName(Project project)
			=> inner.SuggestFileName(project);

		public Task<PublishPlan> PlanAsync(Project project, CancellationToken cancellationToken = default)
			=> inner.PlanAsync(project, cancellationToken);

		public Task<PublishPlan> PlanAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> inner.PlanAsync(currentProject, cancellationToken);

		public Task<PublishResult> PublishAsync(Project project, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
			=> throw new PublishException(PublishProblem.WriteFailed, request.OutputPath, "No luck.");

		public Task<PublishResult> PublishAsync(Func<Project> currentProject, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
			=> throw new PublishException(PublishProblem.WriteFailed, request.OutputPath, "No luck.");
	}
}
