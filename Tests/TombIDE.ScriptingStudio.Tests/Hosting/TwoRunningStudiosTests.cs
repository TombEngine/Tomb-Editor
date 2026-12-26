using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.LevelData;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// Two studios that really run at once, the way the new TombIDE runs the sessions of two open projects: each project has a container of its own, so each has its own commands,
/// documents and close question, and the settings and the named layouts of the user are the one thing they share. The studio is composed the way the application composes it, over a temporary
/// configuration folder.
/// </summary>
[TestClass]
public class TwoRunningStudiosTests
{
	private const string Script = "[Language]\r\nFile= 0,English.txt\r\n";

	private static string ScriptFolderOf(ScriptingStudioHost host)
		=> host.Services.GetRequiredService<IScriptingStudioProjectSource>().ScriptFolder;

	[TestMethod]
	public void TheAgentsOfEachStudio_AreInTheOneListOfTheWindow_WithTheNameOfTheProject_UntilTheStudioCloses() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost first = rig.AddStudio("First", TRVersion.Game.TR4);
		ScriptingStudioHost second = rig.AddStudio("Second", TRVersion.Game.TR4);

		await first.Startup;
		await second.Startup;

		var firstAgents = first.Services.GetRequiredService<AgentStatusViewModel>();
		var secondAgents = second.Services.GetRequiredService<AgentStatusViewModel>();

		Assert.AreEqual(0, rig.AgentStatuses.Connected.Count, "No agent is connected.");

		firstAgents.IsVisible = true;

		CollectionAssert.AreEqual(new[] { firstAgents }, rig.AgentStatuses.Connected.ToArray());
		Assert.AreEqual(string.Empty, firstAgents.Source, "The one status needs no name.");

		secondAgents.IsVisible = true;

		CollectionAssert.AreEqual(new[] { firstAgents, secondAgents }, rig.AgentStatuses.Connected.ToArray());
		Assert.AreEqual("Scripts of First", firstAgents.Source);
		StringAssert.StartsWith(secondAgents.Text, "Scripts of Second: ");

		await rig.StopAsync(first);

		CollectionAssert.AreEqual(new[] { secondAgents }, rig.AgentStatuses.Connected.ToArray(), "The project closed, and the status of its studio is gone.");
		Assert.AreEqual(string.Empty, secondAgents.Source);
	});

	[TestMethod]
	public void TwoProjects_OpenEditAndSaveAtTheSameTime_EachInItsOwnStudio() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost first = rig.AddStudio("First", TRVersion.Game.TR4);
		ScriptingStudioHost second = rig.AddStudio("Second", TRVersion.Game.TRNG);

		await first.Startup;
		await second.Startup;

		var firstDocuments = first.Services.GetRequiredService<DocumentSession>();
		var secondDocuments = second.Services.GetRequiredService<DocumentSession>();

		Assert.AreNotSame(firstDocuments, secondDocuments, "A document session for each project.");
		Assert.IsNotNull(firstDocuments.Layout.ActiveTab, "The main script of the first project is open.");
		Assert.IsNotNull(secondDocuments.Layout.ActiveTab, "The main script of the second project is open.");

		// The same command id in both studios: each runs on the documents of its own project.
		var firstCommands = first.Services.GetRequiredService<CommandHost>();
		var secondCommands = second.Services.GetRequiredService<CommandHost>();

		Assert.AreNotSame(firstCommands, secondCommands);

		DocumentSession.GetView(firstDocuments.Layout.ActiveTab)!.Editor.Document.Insert(0, "one ");
		DocumentSession.GetView(secondDocuments.Layout.ActiveTab)!.Editor.Document.Insert(0, "two ");

		await WpfTestHost.WaitUntilAsync(() => firstCommands.CanRun(StudioCommandIds.FileSave) && secondCommands.CanRun(StudioCommandIds.FileSave), "Save becomes available in both studios");

		// The second studio saves first: the first studio's text is still unsaved, and the file of the first project is as it was.
		Assert.AreEqual(CommandRunOutcome.Completed, (await secondCommands.RunAsync(new CommandRunRequest(StudioCommandIds.FileSave))).Outcome);

		Assert.AreEqual(Script, File.ReadAllText(Path.Combine(ScriptFolderOf(first), "Script.txt")));
		Assert.AreEqual("two " + Script, File.ReadAllText(Path.Combine(ScriptFolderOf(second), "Script.txt")));
		Assert.IsTrue(first.HasUnsavedWork);
		Assert.IsFalse(second.HasUnsavedWork);

		Assert.AreEqual(CommandRunOutcome.Completed, (await firstCommands.RunAsync(new CommandRunRequest(StudioCommandIds.FileSave))).Outcome);

		Assert.AreEqual("one " + Script, File.ReadAllText(Path.Combine(ScriptFolderOf(first), "Script.txt")));
		Assert.AreEqual("two " + Script, File.ReadAllText(Path.Combine(ScriptFolderOf(second), "Script.txt")));
		Assert.IsFalse(first.HasUnsavedWork);
	});

	[TestMethod]
	public void TheStudioMakesAPlainTextEditorInItsOwnFontThatFollowsTheSettings() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost studio = rig.AddStudio("Readme", TRVersion.Game.TR4);

		// The editor of the README of the Publish page: the studio starts for it and takes its settings from its own scope.
		using IStudioTextEditor editor = await studio.CreateTextEditorAsync();

		var surface = (ICSharpCode.AvalonEdit.TextEditor)editor.View;
		var settings = studio.Services.GetRequiredService<EditorSettingsService>();

		Assert.IsFalse(surface.ShowLineNumbers, "Plain text mode has no line numbers.");
		Assert.AreEqual(settings.Current.FontFamily, surface.FontFamily.Source);
		Assert.AreEqual(settings.Current.FontSize, surface.FontSize);
		Assert.AreEqual(string.Empty, editor.Text);

		int changes = 0;

		editor.TextChanged += (_, _) => changes++;
		editor.Text = "Verdant Temple";

		Assert.AreEqual("Verdant Temple", surface.Text);
		Assert.AreEqual(1, changes, "Setting the text raises the change once.");

		surface.Document.Insert(0, "The ");

		Assert.AreEqual("The Verdant Temple", editor.Text);
		Assert.AreEqual(2, changes, "A change of the user raises it too.");
	});

	[TestMethod]
	public void TheHostIsToldTheFontOfTheEditorsWhenTheUserChangesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost studio = rig.AddStudio("Font", TRVersion.Game.TR4);
		StudioEditorFont? told = null;

		studio.EditorFontChanged += (_, _) => told = studio.EditorFont;

		await studio.Startup;

		_ = await studio.Services.GetRequiredService<ISettings>().SetValueAsync(EditorSettings.FontFamily, "Courier New");
		_ = await studio.Services.GetRequiredService<ISettings>().SetValueAsync(EditorSettings.FontSize, 18.0);

		await WpfTestHost.WaitUntilAsync(() => told == new StudioEditorFont("Courier New", 18.0), "The font of the settings");
	});

	[TestMethod]
	public void TheSettingsTheAgentSettingsAndTheNamedLayoutsAreTheOneThingThatTheStudiosShare() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost first = rig.AddStudio("First", TRVersion.Game.TR4);
		ScriptingStudioHost second = rig.AddStudio("Second", TRVersion.Game.TR4);

		Assert.AreSame(first.Services.GetRequiredService<UserSettingsStore>(), second.Services.GetRequiredService<UserSettingsStore>(), "One store over one settings file: two would write each other's changes away.");
		Assert.AreSame(first.Services.GetRequiredService<SuiteAgentSettingsStore>(), second.Services.GetRequiredService<SuiteAgentSettingsStore>(), "One store over the agent settings of the suite, for the same reason.");
		Assert.AreSame(first.Services.GetRequiredService<NamedLayoutStore>(), second.Services.GetRequiredService<NamedLayoutStore>());
		Assert.AreNotSame(first.Services.GetRequiredService<CommandHost>(), second.Services.GetRequiredService<CommandHost>());
		Assert.AreNotSame(first.Services.GetRequiredService<ProjectScope>(), second.Services.GetRequiredService<ProjectScope>());

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ALayoutSwitchedInOneStudio_ChangesNothingInTheOther_AndEachLayoutKeepsItsOwnArrangement() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost first = rig.AddStudio("First", TRVersion.Game.TR4);
		ScriptingStudioHost second = rig.AddStudio("Second", TRVersion.Game.TR4);

		await first.Startup;
		await second.Startup;

		var firstLayouts = first.Services.GetRequiredService<StudioLayoutService>();
		var secondLayouts = second.Services.GetRequiredService<StudioLayoutService>();
		NamedLayoutStore store = firstLayouts.Layouts;

		// The first studio works in a layout of the user that hides the outline.
		(EditorLayoutState editors, string panels) = firstLayouts.Capture()!.Value;

		Assert.IsTrue(store.Save("Mine", editors, panels));
		Assert.IsTrue(firstLayouts.Switch("Mine"));
		firstLayouts.Dock!.Presenter.HidePanel(StudioPaneIds.Outline);

		Assert.AreEqual("Default", secondLayouts.ActiveName, "The other studio keeps its own layout.");

		// The second studio switches: the arrangement of its dock belongs to no layout of the first.
		Assert.IsTrue(secondLayouts.Switch("Classic"));
		Assert.AreEqual("Mine", firstLayouts.ActiveName);
		Assert.AreEqual(panels, store.Find("Mine")!.Panels, "The switch of the second studio wrote nothing into the layout of the first.");

		// The first studio leaves its layout and comes back: it holds what the user arranged there.
		Assert.IsTrue(firstLayouts.Switch("Default"));
		Assert.IsTrue(firstLayouts.Dock.Presenter.IsPanelVisible(StudioPaneIds.Outline));
		Assert.IsTrue(firstLayouts.Switch("Mine"));
		Assert.IsFalse(firstLayouts.Dock.Presenter.IsPanelVisible(StudioPaneIds.Outline), "The layout kept what the user arranged in it.");
		Assert.AreEqual("Classic", secondLayouts.ActiveName);

		// A layout that another studio deletes is not made again by the studio it was in force in.
		Assert.IsTrue(store.Delete("Mine"));
		Assert.AreEqual("Default", firstLayouts.ActiveName);
		Assert.IsTrue(firstLayouts.Switch("Classic"));
		Assert.AreEqual(0, store.UserNames.Count);
	});

	[TestMethod]
	public void TheCloseQuestionOfAStudioWithUnsavedTextIsItsOwn_AndTheOtherStudioIsNotAsked() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost clean = rig.AddStudio("Clean", TRVersion.Game.TR4);
		ScriptingStudioHost unsaved = rig.AddStudio("Unsaved", TRVersion.Game.TRNG);

		await clean.Startup;
		await unsaved.Startup;

		DocumentSession.GetView(unsaved.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)!.Editor.Document.Insert(0, "edit ");

		await WpfTestHost.WaitUntilAsync(() => unsaved.HasUnsavedWork, "The edit is unsaved");

		Assert.IsFalse(clean.HasUnsavedWork);

		// The user cancels the question of the studio that has unsaved text: the project stays open.
		rig.Messages.Enqueue(MessageBoxOutcome.Cancel);

		Assert.IsFalse(await unsaved.RequestCloseAsync());
		Assert.AreEqual(1, rig.Messages.Questions.Count);

		// The other studio has nothing to ask.
		Assert.IsTrue(await clean.RequestCloseAsync());
		Assert.AreEqual(1, rig.Messages.Questions.Count, "The studio with nothing unsaved asks nothing.");

		// Saving answers the question: the text reaches the file and the project can close.
		rig.Messages.Enqueue(MessageBoxOutcome.Yes);

		Assert.IsTrue(await unsaved.RequestCloseAsync());
		StringAssert.StartsWith(File.ReadAllText(Path.Combine(ScriptFolderOf(unsaved), "Script.txt")), "edit ");
	});

	[TestMethod]
	public void AStudioThatIsTakenOutOfItsContainerAndPutIntoAnother_KeepsItsDocumentsAndItsUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost studio = rig.AddStudio("Moving", TRVersion.Game.TR4);

		await studio.Startup;

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "kept ");

		var other = new Border();

		studio.Unmount();

		Assert.IsNull(rig.Surfaces[0].Child);

		studio.Mount(other, rig.Window);

		Assert.IsInstanceOfType(other.Child, typeof(WorkbenchView), "The workbench that was built is the child of the new container.");
		Assert.AreSame(tab, documents.Layout.ActiveTab, "The same tab: nothing was opened again.");
		Assert.AreEqual("kept " + Script, DocumentSession.GetView(tab)!.Editor.Text);
		Assert.IsTrue(studio.HasUnsavedWork);

		other.Child = null;
		await Task.CompletedTask;
	});

	[TestMethod]
	public void AStudioStoppedWhileTheOtherRuns_LeavesTheOtherRunning() => WpfTestHost.RunAsync(async () =>
	{
		await using Rig rig = Rig.Create();

		ScriptingStudioHost first = rig.AddStudio("First", TRVersion.Game.TR4);
		ScriptingStudioHost second = rig.AddStudio("Second", TRVersion.Game.TRNG);

		await first.Startup;
		await second.Startup;

		await rig.StopAsync(first);

		var secondCommands = second.Services.GetRequiredService<CommandHost>();
		var documents = second.Services.GetRequiredService<DocumentSession>();

		DocumentSession.GetView(documents.Layout.ActiveTab)!.Editor.Document.Insert(0, "still ");

		await WpfTestHost.WaitUntilAsync(() => secondCommands.CanRun(StudioCommandIds.FileSave), "Save becomes available in the studio that is left");

		Assert.AreEqual(CommandRunOutcome.Completed, (await secondCommands.RunAsync(new CommandRunRequest(StudioCommandIds.FileSave))).Outcome);
		StringAssert.StartsWith(File.ReadAllText(Path.Combine(ScriptFolderOf(second), "Script.txt")), "still ");
	});

	/// <summary>The studios of a test: the containers of the application's composition over a temporary configuration folder, and one window that holds their surfaces.</summary>
	private sealed class Rig : IAsyncDisposable
	{
		private readonly string _root;
		private readonly StudioContainers _containers;
		private readonly List<(StudioContainer Container, ScriptingStudioHost Host)> _studios = [];

		private Rig(string root, StudioContainers containers, ScriptedMessageBox messages, AgentStatusList agentStatuses)
		{
			AgentStatuses = agentStatuses;
			_root = root;
			_containers = containers;
			Messages = messages;
			// The studios share the window in rows of equal height. A stack panel would measure each workbench without a limit, and the docking sizes its auto-hide host window from the workbench:
			// a host window taller than 32767 px reaches WPF as a negative WM_SIZE height, and HwndSource throws "Width and Height must be non-negative" on the dispatcher.
			Window = new Window { Content = new UniformGrid { Columns = 1 }, Width = 800, Height = 600, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
			Window.Show();
		}

		public Window Window { get; }

		public AgentStatusList AgentStatuses { get; }

		public ScriptedMessageBox Messages { get; }

		public List<Border> Surfaces { get; } = [];

		public static Rig Create()
		{
			string root = Path.Combine(Path.GetTempPath(), "studio-two-tests", Guid.NewGuid().ToString("N"));
			string user = Path.Combine(root, "user");
			var messages = new ScriptedMessageBox();
			var agentStatuses = new AgentStatusList();

			_ = Directory.CreateDirectory(user);

			var containers = new StudioContainers(services =>
			{
				services.AddSingleton<ILocalizationService, LocalizationService>();
				services.AddSingleton(WpfTestHost.Themes);
				services.AddSingleton(UiDispatcher.FromCurrent());
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton(agentStatuses);
				services.AddSingleton(new StudioSettingsOptions(Path.Combine(user, "settings.json"), Path.Combine(user, "agents.json")));
				services.AddSingleton(new StudioWorkbenchOptions(Path.Combine(user, "keys.json"), Path.Combine(user, "layouts.json")));
				services.AddSingleton(new StudioDocumentOptions(Path.Combine(user, "drafts"), TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)));
			});

			return new Rig(root, containers, messages, agentStatuses);
		}

		public ScriptingStudioHost AddStudio(string name, TRVersion.Game game)
		{
			string project = Path.Combine(_root, name);
			string script = Path.Combine(project, "Script");

			_ = Directory.CreateDirectory(script);

			File.WriteAllText(Path.Combine(script, "Script.txt"), Script);
			File.WriteAllText(Path.Combine(script, "English.txt"), "[Strings]\r\n");

			var source = new FakeProjectSource
			{
				DisplayName = name,
				ProjectRoot = project,
				ScriptFolder = script,
				EngineFolder = Path.Combine(project, "Engine"),
				GameVersion = game,
				MainScriptFile = Path.Combine(script, "Script.txt"),
				DefaultLanguageFile = Path.Combine(script, "English.txt"),
				PluginsFolder = game == TRVersion.Game.TRNG ? Path.Combine(project, "Plugins") : null
			};

			StudioContainer container = _containers.Create();
			var host = (ScriptingStudioHost)container.Hosts.Create(source);
			var surface = new Border();

			((UniformGrid)Window.Content).Children.Add(surface);
			Surfaces.Add(surface);

			host.Mount(surface, Window);

			_studios.Add((container, host));

			return host;
		}

		public async Task StopAsync(ScriptingStudioHost host)
		{
			(StudioContainer container, _) = _studios.Single(studio => ReferenceEquals(studio.Host, host));

			await host.StopAsync();
			await container.DisposeAsync();

			_ = _studios.RemoveAll(studio => ReferenceEquals(studio.Host, host));
		}

		public async ValueTask DisposeAsync()
		{
			foreach ((StudioContainer container, ScriptingStudioHost host) in _studios.ToArray())
			{
				await host.StopAsync();
				await container.DisposeAsync();
			}

			// The content goes before the window, as the harness of the other studio tests does: a window that is closed with a layout root still in it can get a size message afterwards that the root cannot take.
			Window.Content = null;
			Window.Close();

			await _containers.DisposeAsync();

			try
			{
				Directory.Delete(_root, recursive: true);
			}
			catch (IOException)
			{
				// A writer that finishes late leaves a file behind for a moment; the folder is in the temp folder of the tests.
			}
		}
	}
}
