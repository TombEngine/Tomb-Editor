using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions.Hosting;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The TRNG plugins of a project as extensions read them, over a whole shell with the pages of the program.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectPluginListsTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectPluginLists CreateLists()
	{
		var dispatcher = UiDispatcher.FromCurrent();

		return new ProjectPluginLists(
			_parts.Shell,
			new ProjectOpening(_parts.Shell, _parts.Text),
			_parts.Plugins,
			new ExtensionNotices(new OpenProjectsTests.RecordedMessages(), dispatcher),
			_parts.Messenger,
			dispatcher);
	}

	private ProjectId Open(string engine, string name, out ProjectSessionViewModel session)
	{
		FixtureProject fixture = _parts.Workspace.CreateProject(engine, name: name);

		session = WpfTestHost.Await(_parts.Shell.OpenProjectAsync(fixture.TrprojPath)).Session!;
		WpfTestHost.Await(session.WhenStartedAsync());

		return new ProjectId(session.Session.Id);
	}

	[TestMethod]
	[Timeout(120000)]
	public void ThePluginsAreReadAsThePageListsThem_AndAChangeIsTold() => WpfTestHost.Run(() =>
	{
		ProjectPluginLists lists = CreateLists();
		ProjectId id = Open(EngineIds.Trng, "First", out ProjectSessionViewModel session);
		string plugins = session.Session.Project.PluginsDirectory!;
		string folder = Path.Combine(plugins, "Lanterns");
		int before = Read(lists, id).Items.Count;

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "plugin_lanterns.dll"), "library");
		File.WriteAllText(Path.Combine(folder, "plugin_lanterns.btn"), "NAME#Lantern Light Effects");
		File.WriteAllText(Path.Combine(folder, "plugin_lanterns.md"), "A **lantern** effect.");

		List<ProjectPluginsNotice> told = [];

		lists.Changed += notice =>
		{
			told.Add(notice);

			return Task.CompletedTask;
		};

		ProjectPlugins read = Read(lists, id);
		ProjectPlugin lantern = read.Items.Single(static plugin => plugin.ScriptName == "plugin_lanterns");

		Assert.AreEqual(before + 1, read.Items.Count);
		Assert.AreEqual(plugins, read.Folder);
		Assert.AreEqual(("Lantern Light Effects", Path.Combine(folder, "plugin_lanterns.dll"), folder), (lantern.Name, lantern.LibraryFile, lantern.Folder));
		Assert.AreEqual(("A **lantern** effect.", true, false), (lantern.Description, lantern.IsMarkdown, lantern.IsInEngineFolder));
		Assert.AreEqual(0, told.Count, "To read is no change.");

		_ = WpfTestHost.Await(_parts.Plugins.DeployAsync(session.Session.Project));
		WpfTestHost.Await(PluginSteps.TellChangedAsync(session));
		_ = _parts.Messenger.Send(new PluginsChangedMessage(session.Session));
		WpfTestHost.WaitUntil(() => told.Count > 0, "the notice");
		WpfTestHost.Flush();

		CollectionAssert.AreEqual(new[] { new ProjectPluginsNotice(id) }, told, "Changes of one moment are one notice.");
		Assert.IsTrue(Read(lists, id).Items.Single(static plugin => plugin.ScriptName == "plugin_lanterns").IsInEngineFolder);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AProjectWithoutPluginsHasNone_AndAClosedOneIsNotRead() => WpfTestHost.Run(() =>
	{
		ProjectPluginLists lists = CreateLists();
		ProjectId id = Open(EngineIds.Ten, "First", out ProjectSessionViewModel session);
		ProjectPlugins none = Read(lists, id);
		int told = 0;

		lists.Changed += _ =>
		{
			told++;

			return Task.CompletedTask;
		};

		Assert.AreEqual((0, null), (none.Items.Count, none.Folder));

		// The list goes while the notice waits.
		_ = _parts.Messenger.Send(new PluginsChangedMessage(session.Session));
		_ = WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session));
		WpfTestHost.Flush();
		_ = _parts.Messenger.Send(new PluginsChangedMessage(session.Session));
		WpfTestHost.Flush();

		Assert.IsTrue(told <= 1, "A closed project tells nothing.");
		Assert.IsNull(WpfTestHost.Await(lists.ReadAsync(id)));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFolderThatCannotBeReadIsNoEmptyList() => WpfTestHost.Run(() =>
	{
		ProjectPluginLists lists = CreateLists();
		ProjectId id = Open(EngineIds.Trng, "First", out _);

		_parts.Plugins.ListFailure = new UnauthorizedAccessException("No luck.");
		Assert.IsNull(WpfTestHost.Await(lists.ReadAsync(id)));
	});

	private static ProjectPlugins Read(ProjectPluginLists lists, ProjectId id)
		=> WpfTestHost.Await(lists.ReadAsync(id)) ?? throw new AssertFailedException("The list was not read.");
}
