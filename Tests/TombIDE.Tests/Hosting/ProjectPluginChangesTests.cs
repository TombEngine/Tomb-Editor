using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.Windows.Interop;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Extraction;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The TRNG plugins that extensions install and remove, over a whole shell with the pages of the program and the real plugin service: what the user is asked, what is refused, and what is there afterwards.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectPluginChangesTests
{
	private readonly RecordingScriptRequests _scripts = new();
	private ShellParts _parts = null!;
	private ProjectPluginLists _lists = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectPluginChanges CreatePlugins(IGameProcessProbe? probe = null)
	{
		var dispatcher = UiDispatcher.FromCurrent();
		var opening = new ProjectOpening(_parts.Shell, _parts.Text);

		_lists = new ProjectPluginLists(_parts.Shell, opening, _parts.Plugins, new ExtensionNotices(new OpenProjectsTests.RecordedMessages(), dispatcher), _parts.Messenger, dispatcher);

		return new ProjectPluginChanges(
			new ExtensionManifest("P.Updates", "Plugin Updates", "1.0", "P", string.Empty, "P.dll"), _lists, opening, _parts.Plugins, probe ?? _parts.Probe, _parts.Prompts, _parts.Text, dispatcher);
	}

	private ProjectId Open(string name, out ProjectSessionViewModel session, string engine = EngineIds.Trng)
	{
		session = WpfTestHost.Await(_parts.OpenAsync(name, engine));
		WpfTestHost.Await(session.WhenStartedAsync());

		// The page deploys the plugins and reads its list when it is made, which would come between the changes of a test.
		if (session.GetPage(ShellPageIds.Plugins) is PluginManagerPageViewModel page)
			WpfTestHost.Await(page.Loaded);

		return new ProjectId(session.Session.Id);
	}

	private string MakeZip(string name, params (string Name, string Content)[] entries)
		=> Zips.Write(Path.Combine(_parts.Workspace.Root, "Downloads", name + ".zip"), entries);

	private string MakeLanterns(string version = "one")
		=> MakeZip("lanterns " + version, ("Lanterns/plugin_lanterns.dll", version), ("Lanterns/plugin_lanterns.btn", "NAME#Lantern Light Effects"), ("Readme.txt", "text"));

	private PluginService CreateService(IFolderRecycler recycler)
		=> new(new ToolkitArchiveExtractor(), recycler, new PluginServiceOptions(Path.Combine(_parts.Workspace.Root, "ide", "NGC"), Path.Combine(_parts.Workspace.Root, "ide", "TRNG Plugins")));

	private static string FolderOf(ProjectSessionViewModel session, string plugin)
		=> Path.Combine(session.Session.Project.PluginsDirectory!, plugin);

	private static string InEngine(ProjectSessionViewModel session, string file)
		=> Path.Combine(session.Session.Project.EngineRoot, file);

	private static string[] Installed(ProjectPluginChanges plugins, ProjectId id)
		=> [.. WpfTestHost.Await(plugins.ReadAsync(id))!.Items.Select(static plugin => plugin.ScriptName)];

	private static PluginOutcome Check(string reason, RefusalKind kind, Task<PluginOutcome> refused)
	{
		PluginOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual((OutcomeKind.Refused, kind), (outcome.Kind, outcome.Refusal), outcome.Reason);
		StringAssert.Contains(outcome.Reason, reason);

		return outcome;
	}

	[TestMethod]
	[Timeout(120000)]
	public void APluginIsInstalledFromAZipFile_AndANewerVersionReplacesIt_AfterTheUserAgreed() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string source = MakeLanterns();
		string folder = Path.Combine(session.Session.Project.PluginsDirectory!, "plugin_lanterns");
		int told = 0;

		_ = Open("Second", out _);
		plugins.Changed += Count;

		PluginOutcome checkedFirst = WpfTestHost.Await(plugins.CheckInstallAsync(id, source));

		Assert.AreEqual((OutcomeKind.Done, "plugin_lanterns", null), (checkedFirst.Kind, checkedFirst.ScriptName, checkedFirst.Plugin));
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count, "A check asks nothing.");

		_parts.Prompts.ConfirmAnswer = false;
		Check("NotInstalled(plugin_lanterns)", RefusalKind.Declined, plugins.InstallAsync(id, source));
		Assert.AreSame(session, _parts.Shell.ActiveSession, "The user sees the project that the question is about.");
		Assert.IsFalse(Directory.Exists(folder));
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Plugins.Install(Plugin Updates|plugin_lanterns|" + session.Name + ")");
		StringAssert.Contains(_parts.Prompts.Confirmations[0], source);
		Assert.IsFalse(_parts.Prompts.Confirmations[0].Contains("Replaces", StringComparison.Ordinal));

		_parts.Prompts.ConfirmAnswer = true;

		// The question has the path as it is, however the extension wrote it.
		PluginOutcome installed = WpfTestHost.Await(plugins.InstallAsync(id, Path.Combine(Path.GetDirectoryName(source)!, "Moss", "..", Path.GetFileName(source))));

		StringAssert.Contains(_parts.Prompts.Confirmations[^1], source);
		Assert.AreEqual((OutcomeKind.Done, null, 0), (installed.Kind, installed.Reason, installed.Warnings.Count));
		Assert.AreEqual(("plugin_lanterns", "Lantern Light Effects", folder, true), (installed.ScriptName, installed.Plugin!.Name, installed.Plugin.Folder, installed.Plugin.IsInEngineFolder));
		Assert.AreEqual("one", File.ReadAllText(InEngine(session, "plugin_lanterns.dll")));
		Assert.AreEqual(1, _scripts.Calls.Count(static call => call == "plugin plugin_lanterns"));
		Assert.IsTrue(_scripts.Calls.LastIndexOf("plugins changed") > _scripts.Calls.IndexOf("plugin plugin_lanterns"), string.Join(", ", _scripts.Calls));
		CollectionAssert.Contains(((PluginManagerPageViewModel)session.GetPage(ShellPageIds.Plugins)!).List.AllRows.Select(static row => row.Plugin?.ScriptName).ToArray(), "plugin_lanterns");
		WpfTestHost.WaitUntil(() => told > 0, "the notice");

		string newer = MakeLanterns("newer");

		Assert.AreEqual("Lantern Light Effects", WpfTestHost.Await(plugins.CheckInstallAsync(id, newer)).Plugin!.Name);
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(plugins.InstallAsync(id, newer)).Kind);
		StringAssert.Contains(_parts.Prompts.Confirmations[^1], "Plugins.Replaces(Lantern Light Effects)");
		Assert.AreEqual("newer", File.ReadAllText(InEngine(session, "plugin_lanterns.dll")));
		CollectionAssert.AreEqual(new[] { "plugin_lanterns" }, Installed(plugins, id));
		Assert.IsFalse(session.HasOperation);

		// An extension that ends hears nothing more.
		plugins.Changed -= Count;
		told = 0;
		_ = _parts.Messenger.Send(new PluginsChangedMessage(session.Session));
		WpfTestHost.Flush();
		Assert.AreEqual(0, told);

		Task Count(ProjectPluginsNotice notice)
		{
			told++;

			return Task.CompletedTask;
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatIsNoPluginAndAProjectThatTakesNoneAreRefusedWithoutAQuestion() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string folder = Path.Combine(_parts.Workspace.Root, "Downloads", "Moss");

		_ = Directory.CreateDirectory(folder);
		Refuse(folder, "NoLibrary", RefusalKind.NotPossible);
		File.WriteAllText(Path.Combine(folder, "plugin_moss.dll"), "library");
		File.WriteAllText(Path.Combine(folder, "plugin_fern.dll"), "library");
		Refuse(folder, "SeveralLibraries", RefusalKind.NotPossible);
		Refuse(Path.Combine(folder, "Missing.zip"), "SourceUnreadable", RefusalKind.Failed);
		Refuse(Path.Combine(folder, "plugin_moss.dll"), "SourceUnreadable", RefusalKind.Failed);

		ProjectId other = Open("Second", out _, EngineIds.Ten);

		Check("NotSupported", RefusalKind.NotPossible, plugins.CheckInstallAsync(other, MakeLanterns()));
		Check("NotSupported", RefusalKind.NotPossible, plugins.InstallAsync(other, MakeLanterns()));
		Check("NotSupported", RefusalKind.NotPossible, plugins.RemoveAsync(other, folder));
		Check("NoSuchPlugin", RefusalKind.NotPossible, plugins.RemoveAsync(id, session.Session.Project.EngineRoot));
		Check("NoSuchPlugin", RefusalKind.NotPossible, plugins.RemoveAsync(id, session.Session.Project.PluginsDirectory!));
		Assert.AreEqual((0, 0), (_parts.Prompts.Confirmations.Count, _parts.Recycler.Recycled.Count));

		_ = Assert.ThrowsException<ArgumentException>(() => plugins.InstallAsync(id, "Lanterns.zip"));
		_ = Assert.ThrowsException<ArgumentException>(() => plugins.CheckInstallAsync(id, "Lanterns.zip"));
		_ = Assert.ThrowsException<ArgumentException>(() => plugins.RemoveAsync(id, "plugin_lanterns"));

		_ = WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session));
		Check("NotOpen", RefusalKind.NothingOpen, plugins.CheckInstallAsync(id, MakeLanterns()));
		Check("NotOpen", RefusalKind.NothingOpen, plugins.InstallAsync(id, MakeLanterns()));

		void Refuse(string source, string reason, RefusalKind kind)
		{
			Check(reason, kind, plugins.CheckInstallAsync(id, source));
			Check(reason, kind, plugins.InstallAsync(id, source));
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void NothingIsChangedWhileTheGameRunsOrTheProjectIsBusy_AlsoWhenThatBeginsDuringTheQuestion() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string source = MakeLanterns();

		_parts.Probe.Running.Add("tomb4.exe");
		Assert.AreEqual("plugin_lanterns", Check("GameRuns", RefusalKind.Busy, plugins.InstallAsync(id, source)).ScriptName);
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(plugins.CheckInstallAsync(id, source)).Kind, "A check does not mind the game.");
		_parts.Probe.Running.Clear();

		using (session.BeginOperation("Something else"))
			Check("Busy", RefusalKind.Busy, plugins.InstallAsync(id, source));

		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count);

		_parts.Prompts.WhenAsked = () => _parts.Probe.Running.Add("tomb4.exe");
		Check("GameRuns", RefusalKind.Busy, plugins.InstallAsync(id, source));
		_parts.Probe.Running.Clear();

		IDisposable? work = null;

		_parts.Prompts.WhenAsked = () => work = session.BeginOperation("Something else");
		Check("Busy", RefusalKind.Busy, plugins.InstallAsync(id, source));
		work!.Dispose();

		_parts.Prompts.WhenAsked = () =>
		{
			File.Delete(source);
			_ = Zips.Write(source, [("plugin_other.dll", "library")]);
		};
		Check("SourceChanged", RefusalKind.Changed, plugins.InstallAsync(id, source));

		using var cancellation = new CancellationTokenSource();

		_parts.Prompts.WhenAsked = cancellation.Cancel;

		Task<PluginOutcome> canceled = plugins.InstallAsync(id, source, cancellation.Token);

		WpfTestHost.WaitUntil(() => canceled.IsCompleted, "the canceled install");
		Assert.IsTrue(canceled.IsCanceled);

		Assert.AreEqual(0, Installed(plugins, id).Length);
		Assert.AreEqual(0, _scripts.Calls.Count(static call => call.StartsWith("plugin plugin_", StringComparison.Ordinal)));
		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TwoExtensionsAtOnceAskOneQuestion_AndTheSecondIsRefused() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges first = CreatePlugins();
		ProjectPluginChanges second = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string moss = MakeZip("moss", ("plugin_moss.dll", "moss"));
		string fern = MakeZip("fern", ("plugin_fern.dll", "fern"));

		AskBoth(plugins => plugins.InstallAsync(id, plugins == first ? moss : fern));

		// The one that was refused can be made now.
		Assert.AreEqual(1, Installed(first, id).Length);
		_parts.Prompts.WhenAsked = null;
		_ = WpfTestHost.Await(first.InstallAsync(id, moss));
		_ = WpfTestHost.Await(first.InstallAsync(id, fern));

		AskBoth(plugins => plugins.RemoveAsync(id, FolderOf(session, plugins == first ? "plugin_moss" : "plugin_fern")));
		Assert.AreEqual(1, Installed(first, id).Length);

		void AskBoth(Func<ProjectPluginChanges, Task<PluginOutcome>> change)
		{
			Task<PluginOutcome>[] changes = [];
			int open = 0;
			int most = 0;

			// A message box is a window over the main one, which waits in a loop of its own. This one stays open until the other extension has its answer or has asked too.
			_parts.Prompts.WhenAsked = () =>
			{
				most = Math.Max(most, ++open);
				ComponentDispatcher.PushModal();

				try
				{
					WpfTestHost.WaitUntil(() => most > 1 || changes.Any(static task => task.IsCompleted), "the other extension");
				}
				finally
				{
					ComponentDispatcher.PopModal();
					open--;
				}
			};

			changes = [change(first), change(second)];
			WpfTestHost.WaitUntil(() => changes.All(static task => task.IsCompleted), "both");

			Assert.AreEqual(1, most, "One question at a time.");
			Assert.AreEqual(1, changes.Count(static task => task.Result.Kind == OutcomeKind.Done));

			PluginOutcome refused = changes.Single(static task => task.Result.Kind == OutcomeKind.Refused).Result;

			Assert.AreEqual(RefusalKind.Busy, refused.Refusal);
			StringAssert.Contains(refused.Reason, "WindowOpen");
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void ASourceThatChangesAfterTheQuestionIsNotInstalled() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string source = MakeLanterns();

		_ = WpfTestHost.Await(CreatePlugins().InstallAsync(id, MakeZip("other", ("plugin_other.dll", "mine"))));

		// The games are looked for a second time directly before the install.
		var probe = new HookedProbe(2, () => Zips.Write(source, [("plugin_other.dll", "swapped")]));

		Check("SourceChanged", RefusalKind.Changed, CreatePlugins(probe).InstallAsync(id, source));
		Assert.AreEqual("mine", File.ReadAllText(Path.Combine(FolderOf(session, "plugin_other"), "plugin_other.dll")));
		CollectionAssert.AreEqual(new[] { "plugin_other" }, Installed(CreatePlugins(), id));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFolderWithoutItsLibraryIsNamedInTheQuestion_AndWhenItIsLeftHalfWay() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string settings = Path.Combine(FolderOf(session, "plugin_lanterns"), "settings.txt");
		string source = MakeZip("settings", ("plugin_lanterns.dll", "one"), ("settings.txt", "default"));

		_ = Directory.CreateDirectory(FolderOf(session, "plugin_lanterns"));
		File.WriteAllText(settings, "of the user");

		_parts.Prompts.ConfirmAnswer = false;
		Check("NotInstalled", RefusalKind.Declined, plugins.InstallAsync(id, source));
		StringAssert.Contains(_parts.Prompts.Confirmations.Single(), "Plugins.ReplacesFolder(" + FolderOf(session, "plugin_lanterns") + ")");
		Assert.AreEqual("of the user", File.ReadAllText(settings));

		_parts.Prompts.ConfirmAnswer = true;
		_scripts.Calls.Clear();

		using (new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.None))
			StringAssert.Contains(Check(string.Empty, RefusalKind.Failed, plugins.InstallAsync(id, source)).Reason, "LeftPartly(plugin_lanterns)");

		CollectionAssert.Contains(_scripts.Calls, "plugins changed");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AChangeThatWasMadeIsDone_AlsoWhenTheListCannotBeReadAgain() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string library = InEngine(session, "plugin_lanterns.dll");
		bool isInstalled = true;
		var recipient = new object();

		// The message comes after the change and before the page reads its list again.
		_parts.Messenger.Register<PluginsChangedMessage>(recipient, (_, _) =>
		{
			if (File.Exists(library) == isInstalled)
				_parts.Plugins.ListFailure = new IOException("The network name is no longer available.");
		});

		PluginOutcome installed = WpfTestHost.Await(plugins.InstallAsync(id, MakeLanterns()));

		Assert.IsNotNull(_parts.Plugins.ListFailure);
		Assert.AreEqual((OutcomeKind.Done, "plugin_lanterns"), (installed.Kind, installed.Plugin?.ScriptName), installed.Reason);

		isInstalled = false;
		_parts.Plugins.ListFailure = null;

		PluginOutcome removed = WpfTestHost.Await(plugins.RemoveAsync(id, installed.Plugin!.Folder));

		Assert.IsNotNull(_parts.Plugins.ListFailure);
		Assert.AreEqual(OutcomeKind.Done, removed.Kind, removed.Reason);
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatDidNotWorkAfterTheInstallIsAWarning_AndAFailureSaysWhatIsLeft() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);

		_scripts.PluginFailure = new IOException("No luck.");

		// A folder in the place of the library keeps it from the engine.
		_ = Directory.CreateDirectory(InEngine(session, "plugin_lanterns.dll"));

		PluginOutcome installed = WpfTestHost.Await(plugins.InstallAsync(id, MakeLanterns()));

		Assert.AreEqual((OutcomeKind.Done, false, 2), (installed.Kind, installed.Plugin!.IsInEngineFolder, installed.Warnings.Count));
		StringAssert.Contains(installed.Warnings[0], "InstalledNotDeployed");
		StringAssert.Contains(installed.Warnings[1], "RegisterFailed");
		StringAssert.Contains(installed.Warnings[1], "No luck.");

		using (new FileStream(installed.Plugin.LibraryFile, FileMode.Open, FileAccess.Read, FileShare.None))
			StringAssert.Contains(Check(string.Empty, RefusalKind.Failed, plugins.InstallAsync(id, MakeLanterns("newer"))).Reason, "LeftPartly(Lantern Light Effects)");

		Assert.IsFalse(session.HasOperation);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ARemovedPluginGoesToTheRecycleBin_AfterTheUserAgreed() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string library = InEngine(session, "plugin_lanterns.dll");
		ProjectPlugin plugin = WpfTestHost.Await(plugins.InstallAsync(id, MakeLanterns())).Plugin!;

		_scripts.Calls.Clear();
		_parts.Prompts.ConfirmAnswer = false;

		PluginOutcome kept = Check("NotRemoved(Lantern Light Effects)", RefusalKind.Declined, plugins.RemoveAsync(id, plugin.Folder));

		Assert.AreEqual(plugin, kept.Plugin);
		StringAssert.Contains(_parts.Prompts.Confirmations[^1], "Plugins.Remove(Plugin Updates|" + session.Name + ")");
		StringAssert.Contains(_parts.Prompts.Confirmations[^1], "PluginManager.Remove.Message(Lantern Light Effects)");
		StringAssert.Contains(_parts.Prompts.Confirmations[^1], plugin.Folder, "Two plugins can have one name.");
		Assert.IsTrue(File.Exists(library));

		_parts.Prompts.ConfirmAnswer = true;
		_parts.Probe.Running.Add("tomb4.exe");
		Check("GameRuns", RefusalKind.Busy, plugins.RemoveAsync(id, plugin.Folder));
		_parts.Probe.Running.Clear();

		_parts.Recycler.Fail = true;
		Check("RemoveFailed", RefusalKind.Failed, plugins.RemoveAsync(id, plugin.Folder));
		_parts.Recycler.Fail = false;
		Assert.IsTrue(File.Exists(library));

		PluginOutcome removed = WpfTestHost.Await(plugins.RemoveAsync(id, plugin.Folder + Path.DirectorySeparatorChar));

		Assert.AreEqual((OutcomeKind.Done, plugin, 0), (removed.Kind, removed.Plugin, removed.Warnings.Count), removed.Reason);
		CollectionAssert.AreEqual(new[] { library, plugin.Folder }, _parts.Recycler.Recycled);
		Assert.AreEqual(0, Installed(plugins, id).Length);
		CollectionAssert.Contains(_scripts.Calls, "plugins changed");
		Assert.IsFalse(_scripts.Calls.Contains("plugin plugin_lanterns"), "The scripts keep what they have.");
		Assert.AreEqual(0, ((PluginManagerPageViewModel)session.GetPage(ShellPageIds.Plugins)!).List.AllRows.Count);
		Check("NoSuchPlugin", RefusalKind.NotPossible, plugins.RemoveAsync(id, plugin.Folder));
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheLibraryGoesBackToTheEngineWhenThePluginStays() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string library = InEngine(session, "plugin_lanterns.dll");
		string folder = WpfTestHost.Await(plugins.InstallAsync(id, MakeLanterns())).Plugin!.Folder;

		_parts.Plugins.Inner = CreateService(new FileOnlyRecycler());

		PluginOutcome stayed = Check("RemoveFailed", RefusalKind.Failed, plugins.RemoveAsync(id, folder));

		Assert.IsFalse(stayed.Reason!.Contains("LeftUndeployed", StringComparison.Ordinal));
		Assert.AreEqual("one", File.ReadAllText(library));

		_parts.Plugins.Inner = CreateService(new FileOnlyRecycler { Blocks = library });
		StringAssert.Contains(Check("RemoveFailed", RefusalKind.Failed, plugins.RemoveAsync(id, folder)).Reason, "LeftUndeployed");
		CollectionAssert.AreEqual(new[] { "plugin_lanterns" }, Installed(plugins, id));
	});

	[TestMethod]
	[Timeout(120000)]
	public void ALibraryThatIsBackIsNotToldAsMissing_WhenTheRestOfTheDeployFails() => WpfTestHost.Run(() =>
	{
		ProjectPluginChanges plugins = CreatePlugins();
		ProjectId id = Open("First", out ProjectSessionViewModel session);
		string mnemonics = Path.Combine(_parts.Workspace.Root, "ide", "NGC");

		_ = Directory.CreateDirectory(mnemonics);

		string folder = WpfTestHost.Await(plugins.InstallAsync(id, MakeZip("script", ("plugin_lanterns.dll", "one"), ("plugin_lanterns.script", "script")))).Plugin!.Folder;

		_parts.Plugins.Inner = CreateService(new FileOnlyRecycler());

		using (new FileStream(Path.Combine(mnemonics, "plugin_lanterns.script"), FileMode.Open, FileAccess.Read, FileShare.None))
			Assert.IsFalse(Check("RemoveFailed", RefusalKind.Failed, plugins.RemoveAsync(id, folder)).Reason!.Contains("LeftUndeployed", StringComparison.Ordinal));

		Assert.AreEqual("one", File.ReadAllText(InEngine(session, "plugin_lanterns.dll")));
	});

	// Finds no game, and does something when it is asked for the given time.
	private sealed class HookedProbe(int call, Action action) : IGameProcessProbe
	{
		private int _calls;

		public IReadOnlyList<string> FindRunning(string folder)
		{
			if (++_calls == call)
				action();

			return [];
		}
	}

	// A file in the folder of the plugin is in use.
	private sealed class FileOnlyRecycler : IFolderRecycler
	{
		public string? Blocks { get; init; }

		public void Recycle(string folder)
			=> throw new IOException("A file is in use.");

		public void RecycleFile(string file)
		{
			File.Delete(file);

			if (Blocks is not null)
				_ = Directory.CreateDirectory(Blocks);
		}
	}
}
