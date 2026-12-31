using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Hosting;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Dialogs;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The questions about a project that several extensions ask at the same time, over a whole shell: one question is there at a time, and what the user agreed to is done.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectQuestionsTests
{
	private ShellParts _parts = null!;

	// All extensions share it, as in the program.
	private ProjectOpening _opening = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = static studio => studio.ScriptRequests = new RecordingScriptRequests();
		_opening = new ProjectOpening(_parts.Shell, _parts.Text);
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectPluginChanges CreatePlugins(IShellPrompts? prompts = null, IGameProcessProbe? probe = null)
	{
		var dispatcher = UiDispatcher.FromCurrent();
		var lists = new ProjectPluginLists(_parts.Shell, _opening, _parts.Plugins, new ExtensionNotices(new OpenProjectsTests.RecordedMessages(), dispatcher), _parts.Messenger, dispatcher);

		return new ProjectPluginChanges(
			new ExtensionManifest("P.Updates", "Plugin Updates", "1.0", "P", string.Empty, "P.dll"), lists, _opening, _parts.Plugins, probe ?? _parts.Probe, prompts ?? _parts.Prompts, _parts.Text, dispatcher);
	}

	private ProjectLevels CreateLevels(IShellPrompts prompts)
	{
		LevelManagerServices services = _parts.LevelServices;

		return new ProjectLevels(_opening, new LevelSteps(services.Creator, services.Importer, services.Levels, services.Renamer), prompts, _parts.Text, UiDispatcher.FromCurrent());
	}

	private ProjectId Open(out ProjectSessionViewModel session, string name = "First")
	{
		session = WpfTestHost.Await(_parts.OpenAsync(name, EngineIds.Trng));
		WpfTestHost.Await(session.WhenStartedAsync());

		if (session.GetPage(ShellPageIds.Plugins) is PluginManagerPageViewModel page)
			WpfTestHost.Await(page.Loaded);

		return new ProjectId(session.Session.Id);
	}

	private ProjectRenaming CreateRenaming(IProjectRenamer renamer)
		=> new(_parts.Shell, _opening, new ProjectRenameSteps(renamer, _parts.Recents), _parts.Probe, _parts.Text);

	private OpenProjects CreateProjects()
	{
		var dispatcher = UiDispatcher.FromCurrent();

		return new OpenProjects(
			_parts.Shell,
			_opening,
			CreateRenaming(new ProjectRenamer()),
			_parts.EngineStatus,
			_parts.Recents,
			new RecentProjectSummaryReader(EngineCatalog.BuiltIn),
			new ExtensionNotices(new OpenProjectsTests.RecordedMessages(), dispatcher),
			dispatcher);
	}

	private string MakeZip(string plugin)
		=> Zips.Write(Path.Combine(_parts.Workspace.Root, "Downloads", plugin + ".zip"), [(plugin + ".dll", "library")]);

	[TestMethod]
	[Timeout(120000)]
	[DataRow("install", "install")]
	[DataRow("remove", "remove")]
	[DataRow("install", "remove")]
	[DataRow("delete", "install")]
	public void TwoExtensionsAtOnceOpenOneBox_AndTheOtherIsRefused(string one, string two) => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);
		ProjectPluginChanges before = CreatePlugins();
		string[] installed = [.. new[] { "plugin_moss", "plugin_fern" }.Select(plugin => WpfTestHost.Await(before.InstallAsync(id, MakeZip(plugin))).Plugin!.Folder)];
		var owner = new Window { Width = 300, Height = 200, ShowInTaskbar = false };
		Task<(OutcomeKind Kind, RefusalKind? Refusal, string? Reason)>[] changes = [];
		int most = 0;

		owner.Show();

		// The user answers when the other extension has its answer, or has a box too.
		var user = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Normal, (_, _) =>
		{
			Window[] boxes = [.. PresentationSource.CurrentSources.OfType<HwndSource>().Select(static source => source.RootVisual).OfType<Window>().Where(window => window.IsVisible && window != owner)];

			most = Math.Max(most, boxes.Length);

			if (boxes.Length > 1 || (boxes.Length == 1 && changes.Any(static change => change.IsCompleted)))
				Agree(boxes[^1]);
		}, Dispatcher.CurrentDispatcher);

		try
		{
			var prompts = new LateBox(new WpfShellPrompts(new WorkbenchMessageBoxService()), () => changes.Any(static change => change.IsCompleted));

			changes = [BeginAsync(one, 0), BeginAsync(two, 1)];
			WpfTestHost.WaitUntil(() => changes.All(static change => change.IsCompleted), "both");

			Assert.AreEqual(1, most, "One box at a time.");

			// The one that has less to look at asks first.
			int refused = changes[0].Result.Kind == OutcomeKind.Refused ? 0 : 1;

			Assert.AreEqual((OutcomeKind.Done, null, null), changes[1 - refused].Result);
			Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Busy, "TombIDE.Shell.Extensions.WindowOpen"), changes[refused].Result);
			Assert.IsFalse(session.HasOperation);

			// The one that was refused can be made now.
			Task<(OutcomeKind Kind, RefusalKind? Refusal, string? Reason)> again = BeginAsync(refused == 0 ? one : two, refused);

			changes = [Task.FromResult((OutcomeKind.Done, (RefusalKind?)null, (string?)null)), again];
			WpfTestHost.WaitUntil(() => again.IsCompleted, "the other one");
			Assert.AreEqual((OutcomeKind.Done, null, null), again.Result);

			async Task<(OutcomeKind Kind, RefusalKind? Refusal, string? Reason)> BeginAsync(string change, int index)
			{
				if (change == "delete")
				{
					LevelOutcome level = await CreateLevels(prompts).DeleteAsync(id, session.Session.Project.ListLevels()[0].Directory);

					return (level.Kind, level.Refusal, level.Reason);
				}

				ProjectPluginChanges plugins = CreatePlugins(prompts);
				PluginOutcome plugin = await (change == "install" ? plugins.InstallAsync(id, MakeZip("plugin_new" + index)) : plugins.RemoveAsync(id, installed[index]));

				return (plugin.Kind, plugin.Refusal, plugin.Reason);
			}
		}
		finally
		{
			user.Stop();
			owner.Close();
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatTheUserAgreedToIsDone_AlsoWhenSomethingElseWantsToBeginBeforeTheGamesAreFound() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);
		Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
		int looks = 0;
		int begun = 0;
		var probe = new HookedProbe(() =>
		{
			// The games are looked for once before the question and once after it.
			if (++looks % 2 == 0)
				dispatcher.Invoke(BeginOther);
		});

		IDisposable? other = null;
		PluginOutcome installed = WpfTestHost.Await(CreatePlugins(probe: probe).InstallAsync(id, MakeZip("plugin_moss")));

		other?.Dispose();
		Assert.AreEqual((OutcomeKind.Done, null), (installed.Kind, installed.Reason));

		PluginOutcome removed = WpfTestHost.Await(CreatePlugins(probe: probe).RemoveAsync(id, installed.Plugin!.Folder));

		other?.Dispose();
		Assert.AreEqual((OutcomeKind.Done, null), (removed.Kind, removed.Reason));
		Assert.AreEqual((4, 0, false), (looks, begun, session.HasOperation));

		void BeginOther()
		{
			if (!session.CanLeaveCurrentPage)
				return;

			begun++;
			other = session.BeginOperation("Something else");
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void AQuestionIsOver_WhenItFailsOrIsCanceled() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);

		foreach (Exception exception in new Exception[] { new InvalidOperationException("No box."), new OperationCanceledException() })
		{
			string? during = null;

			_parts.Prompts.WhenAsked = () =>
			{
				during = _opening.GetWindowReason();

				throw exception;
			};

			Task<PluginOutcome> failed = CreatePlugins().InstallAsync(id, MakeZip("plugin_moss"));

			WpfTestHost.WaitUntil(() => failed.IsCompleted, "the failed question");
			Assert.IsFalse(failed.IsCompletedSuccessfully);
			StringAssert.Contains(during, "WindowOpen");
			Assert.AreEqual((null, false), (_opening.GetWindowReason(), session.HasOperation));
		}

		_parts.Prompts.WhenAsked = null;
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(CreatePlugins().InstallAsync(id, MakeZip("plugin_moss"))).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheOtherQuestionsAboutAProjectKeepExtensionsFromAskingToo() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);
		FakeStudio studio = _parts.Studios.Studios["First"];
		var publishing = new ProjectPublishing(_opening, _parts.Publisher, new PublishSteps(_parts.Publisher, _parts.StatusBar, _parts.Text), _parts.Prompts, _parts.Text, UiDispatcher.FromCurrent());
		ProjectRenaming renaming = CreateRenaming(new ProjectRenamer());
		string archive = Path.Combine(_parts.Workspace.Root, "Release.zip");
		string? during = null;

		Directory.CreateDirectory(Path.Combine(session.Session.Project.EngineRoot, "data"));
		File.WriteAllText(Path.Combine(session.Session.Project.EngineRoot, "data", "moss.tr4"), "level");
		File.WriteAllText(archive, "older");
		_parts.Prompts.WhenAsked = Look;
		studio.WhenAsked = Look;
		studio.HasUnsavedWork = true;

		PublishOutcome published = WpfTestHost.Await(publishing.PublishAsync(id, new Release { FileName = archive }));

		Check("the archive", published.Kind, published.Reason);

		ProjectOutcome renamed = WpfTestHost.Await(renaming.RenameAsync(id, new ProjectRename("Second") { RenamesFolder = true }, CancellationToken.None));

		Check("the rename", renamed.Kind, renamed.Reason);

		_parts.Studios.Studios["Second"].WhenAsked = Look;
		_parts.Studios.Studios["Second"].HasUnsavedWork = true;

		ProjectOutcome closed = WpfTestHost.Await(_opening.CloseAsync(id, CancellationToken.None));

		Check("the close", closed.Kind, closed.Reason);

		void Look()
			=> during = _opening.GetWindowReason() ?? "nothing";

		void Check(string question, OutcomeKind kind, string? reason)
		{
			Assert.AreEqual((OutcomeKind.Done, null), (kind, reason), question);
			Assert.IsTrue(during?.Contains("WindowOpen", StringComparison.Ordinal), question + ": " + during);
			Assert.IsNull(_opening.GetWindowReason(), question);
			during = null;
		}
	});

	[TestMethod]
	[Timeout(120000)]
	[DataRow(false)]
	[DataRow(true)]
	public void TheNextProjectCanBeOpened_WhenAnExtensionHearsThatOneClosed(bool isUnsaved) => WpfTestHost.Run(() =>
	{
		OpenProjects projects = CreateProjects();
		ProjectId id = Open(out ProjectSessionViewModel session);
		string next = _parts.CreateProject("Second");
		Task<ProjectOutcome>? closing = null;
		Task<ProjectOutcome>? opening = null;

		// What a page or the script editor does at its end takes a moment.
		session.RegisterPendingWork(static () => Task.Delay(100));
		_parts.Studios.Studios["First"].HasUnsavedWork = isUnsaved;
		projects.Closed += async _ => await (opening = projects.OpenAsync(next));

		// A command of an extension runs in an ordinary turn of the dispatcher. What follows on the turn of a test comes before everything else.
		_ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Normal, () => closing = projects.CloseAsync(id));
		WpfTestHost.WaitUntil(() => closing is { IsCompleted: true } && opening is { IsCompleted: true }, "both");

		Assert.AreEqual((OutcomeKind.Done, null), (closing!.Result.Kind, closing.Result.Reason));
		Assert.AreEqual((OutcomeKind.Done, null), (opening!.Result.Kind, opening.Result.Reason));
	});

	[TestMethod]
	[Timeout(120000)]
	[DataRow(false)]
	[DataRow(true)]
	public void AnotherProjectCanBeChanged_WhileOneThatAgreedToCloseStops(bool isUnsaved) => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);
		ProjectId other = Open(out _, "Second");
		FakeStudio studio = _parts.Studios.Studios["First"];
		var end = new TaskCompletionSource();

		session.RegisterPendingWork(() => end.Task);
		studio.HasUnsavedWork = isUnsaved;

		Task<ProjectOutcome> closing = _opening.CloseAsync(id, CancellationToken.None);

		WpfTestHost.WaitUntil(() => studio.CloseRequests == 1, "the answer");
		WpfTestHost.Flush();

		PluginOutcome installed = WpfTestHost.Await(CreatePlugins().InstallAsync(other, MakeZip("plugin_moss")));

		Assert.IsFalse(closing.IsCompleted);
		end.SetResult();
		Assert.AreEqual((OutcomeKind.Done, null), (installed.Kind, installed.Reason));
		Assert.AreEqual(OutcomeKind.Done, WpfTestHost.Await(closing).Kind);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ARenameThatLeavesTheFolderAsksNothing() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open(out ProjectSessionViewModel session);
		FakeStudio studio = _parts.Studios.Studios["First"];
		string? during = "not renamed";

		studio.HasUnsavedWork = true;

		// A folder has no dot at its end, so this one has the name already.
		string name = Path.GetFileName(session.Root) + ".";
		ProjectOutcome renamed = WpfTestHost.Await(CreateRenaming(new WatchedRenamer(() => during = _opening.GetWindowReason())).RenameAsync(id, new ProjectRename(name) { RenamesFolder = true }, CancellationToken.None));

		Assert.AreEqual((OutcomeKind.Done, null, 0), (renamed.Kind, renamed.Reason, studio.CloseRequests));
		Assert.IsNull(during);
	});

	private static void Agree(Window box)
	{
		Button? button = VisualTree.FindAll<Button>(box).FirstOrDefault(static button => button.Content is string content && (content.Contains("InstallButton", StringComparison.Ordinal) || content.Contains("Confirm", StringComparison.Ordinal)));

		button?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
		button?.Command?.Execute(button.CommandParameter);
	}

	// The message box of the program opens a moment after it was asked for. Here that moment lasts until the other extension has its answer, or has asked too.
	private sealed class LateBox(IShellPrompts box, Func<bool> hasAnswer) : IShellPrompts
	{
		private int _asked;

		public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
		{
			_asked++;

			while (_asked < 2 && !hasAnswer())
				await Task.Delay(10);

			return await box.ConfirmAsync(title, message, confirmText, cancelText);
		}

		public Task ShowErrorAsync(string title, string message) => box.ShowErrorAsync(title, message);

		public Task ShowInformationAsync(string title, string message) => box.ShowInformationAsync(title, message);

		public Task<bool?> ChooseAsync(string title, string message, string firstText, string secondText, string cancelText) => box.ChooseAsync(title, message, firstText, secondText, cancelText);

		public void ShowAbout() => box.ShowAbout();
	}

	// Does something before it renames.
	private sealed class WatchedRenamer(Action action) : IProjectRenamer
	{
		private readonly ProjectRenamer _renamer = new();

		public Task<ProjectRenameResult> RenameAsync(Project project, string newName, bool renameFolder, CancellationToken cancellationToken = default)
		{
			action();

			return _renamer.RenameAsync(project, newName, renameFolder, cancellationToken);
		}
	}

	// Finds no game, and does something each time.
	private sealed class HookedProbe(Action action) : IGameProcessProbe
	{
		public IReadOnlyList<string> FindRunning(string folder)
		{
			action();

			return [];
		}
	}
}
