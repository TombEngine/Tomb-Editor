using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.KeyBindings;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Input;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The panels of an extension as panes in the script editors, over the composition of the program with real script editors: things to do of each project, and tips that the extension shows at first.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ExtensionPaneTests
{
	private const string Code = """
		using System.Collections.Generic;
		using System.IO;
		using System.Windows.Controls;
		using TombLib.Extensions.Wpf;
		#pragma warning disable TESUITE005

		public sealed class Entry(IExtensionPanels panels, IExtensionMessages messages) : IExtension
		{
			private readonly List<string> _told = [];
			private int _answers;
			private bool _isSlow;

			public void Register(IExtensionRegistration registration)
			{
				panels.Add(new ExtensionPanel("todo", "To_do", Create));
				panels.Add(new ExtensionPanel("tips", "Tips", _ => new TextBlock { Text = "A tip" }) { Side = PanelSide.Left, Size = new(250, 400), IsShownAtFirst = true });
				Add("Show", async () => { ShowOutcome shown = await panels.ShowAsync("todo"); return shown.Kind + " " + shown.Refusal + " " + panels.IsShown("todo") + " " + shown.Reason; });
				Add("Hide", async () => (await panels.HideAsync("todo")).Kind + " " + panels.IsShown("todo"));
				Add("Slow", () => Task.FromResult((_isSlow = true).ToString()));
				Add("Told", () =>
				{
					string told = _told.Count == 0 ? "nothing" : string.Join(", ", _told);

					_told.Clear();

					return Task.FromResult(told);
				});

				void Add(string name, Func<Task<string>> run)
					=> registration.Add(new ExtensionCommand(name, name, async _ => messages.Show(++_answers + ") " + await run())));
			}

			private Content Create(PanelPlace place)
			{
				string project = Path.GetFileName(place.ProjectFolder)!;

				_told.Add("made " + project);
				place.CancellationToken.Register(() => _told.Add("ended " + project));

				// As with a window of its own, the program goes on meanwhile.
				if (_isSlow)
				{
					var frame = new System.Windows.Threading.DispatcherFrame();

					place.CancellationToken.Register(() => frame.Continue = false);
					System.Windows.Threading.Dispatcher.PushFrame(frame);
				}

				return new Content(what => _told.Add(what + " " + project)) { Uid = place.ProjectFolder! };
			}
		}

		public sealed class Content : StackPanel, IDisposable
		{
			private readonly Action<string> _tell;

			public Content(Action<string> tell)
			{
				_tell = tell;
				Children.Add(new TextBox());
				IsVisibleChanged += (_, _) =>
				{
					tell(IsVisible ? "seen" : "hidden");

					if (Tag as string == "throw")
						throw new FormatException("In IsVisibleChanged.");
				};
			}

			public void Dispose()
				=> _tell("disposed");
		}
		""";

	private const string ToDo = "ext:test.Panels/todo";
	private const string Tips = "ext:test.Panels/tips";

	private readonly FixtureWorkspace _workspace = new();
	private readonly ExtensionFolder _folder = new();

	private string? _id;
	private Ide? _ide;
	private ShellWindow? _window;

	[TestCleanup]
	public void Delete()
	{
		WpfTestHost.Run(End);
		_folder.Dispose();
		_workspace.Dispose();
	}

	private Ide Start(bool isTurnedOn = true, bool isFirst = true)
	{
		_id ??= _folder.AddFor(["TombIDE"], "Panels", "TombIDE", Code, typeof(ExtensionWindow).Assembly.Location);
		_ide = isTurnedOn ? new Ide(_folder, _id) : new Ide(_folder);
		_ = _ide.Start();
		Assert.AreEqual(isTurnedOn ? 1 : 0, _ide.Get<ExtensionHost>().Running.Count, _ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);

		_window = _ide.Get<ShellWindow>();
		_window.ShowExtensionCommands(_ide.Get<ExtensionsMenu>(), _ide.Get<CommandHost>(), _ide.Get<OpenStudios>());

		// Each start has a folder of its own for the settings.
		foreach (ExtensionPanelEntry panel in isFirst ? [] : _ide.Get<ExtensionPanels>().All)
			PanelMemory.Write(_ide.Get<IExtensionWindowSettings>(), panel, isShown: true);

		_ide.Get<StudioPanels>().Attach();
		_window.Left = _window.Top = -10000.0;
		_window.ShowActivated = false;
		_window.Show();
		_ide.Get<ExtensionProgram>().AnnounceReady();

		return _ide;
	}

	private void End()
	{
		_window?.Hide();

		// The window closes the projects before it goes.
		foreach (ProjectSessionViewModel session in _ide?.Get<ShellViewModel>().Sessions.ToArray() ?? [])
			Assert.IsTrue(WpfTestHost.Await(_ide!.Get<ShellViewModel>().CloseSessionAsync(session)));

		_ide?.Dispose();
		_window = null;
		_ide = null;
	}

	private FixtureProject CreateProject(string name, string engine = EngineIds.Trle)
		=> _workspace.CreateProject(engine, new FixtureOptions { WithExternalLevel = false }, name);

	private ProjectSessionViewModel Open(FixtureProject project, bool isScriptShown = true)
	{
		Ide ide = _ide!;
		ProjectSessionViewModel session = WpfTestHost.Await(ide.Get<ShellViewModel>().OpenProjectAsync(project.TrprojPath)).Session ?? throw new AssertFailedException("The project did not open.");

		if (isScriptShown)
		{
			_ = WpfTestHost.Await(ide.Get<OpenStudios>().StartAsync(session, CancellationToken.None));
			session.ShowScriptPage();
			WpfTestHost.Flush();
		}

		return session;
	}

	private static StudioLayoutService GetLayouts(ProjectSessionViewModel session)
	{
		var host = (ScriptingStudioHost)typeof(ScriptingSessionStudio).GetField("_host", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session.Studio)!;

		return host.Services.GetRequiredService<StudioLayoutService>();
	}

	private static StudioDock GetDock(ProjectSessionViewModel session)
		=> GetLayouts(session).Dock!;

	private static LayoutAnchorable GetPane(StudioDock dock, string id)
		=> dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(pane => pane.ContentId == id);

	private static FrameworkElement? GetContent(StudioDock dock, string id)
		=> (GetPane(dock, id).Content as ExtensionContent)?.Child as FrameworkElement;

	// The neighbors of a pane, to tell whether it stands where it stood.
	private static string DescribePlace(StudioDock dock, string id)
	{
		LayoutAnchorable pane = GetPane(dock, id);
		string neighbors = string.Join(" ", pane.Parent!.Children.OfType<LayoutAnchorable>().Select(static neighbor => neighbor.ContentId));

		return pane.IsHidden ? "hidden" : $"{(pane.IsAutoHidden ? "side bar" : pane.IsFloating ? "floating" : "docked")} {neighbors}";
	}

	// The panels as they stand, without the empty places of the panes that are hidden and what holds only one thing.
	private static string DescribeTree(StudioDock dock)
	{
		return Describe(dock.Manager.Layout.RootPanel);

		static string Describe(ILayoutElement element)
		{
			if (element is LayoutAnchorable pane)
				return pane.ContentId;

			if (element is ILayoutDocumentPane)
				return "documents";

			string[] children = [.. ((ILayoutContainer)element).Children.Select(Describe).Where(static child => child.Length > 0)];

			return children.Length < 2 ? string.Concat(children) : $"{(element is ILayoutOrientableGroup group ? group.Orientation : "Tabs")}[{string.Join(" ", children)}]";
		}
	}

	// What the dock does when the user drops a pane at the bottom of the documents or of the whole window.
	private static void DropAtTheBottom(StudioDock dock, string id, bool isBelowEverything)
	{
		LayoutRoot layout = dock.Manager.Layout;
		LayoutAnchorable pane = GetPane(dock, id);

		pane.Parent.RemoveChild(pane);

		var group = new LayoutAnchorablePaneGroup(new LayoutAnchorablePane(pane)) { DockHeight = new GridLength(150.0) };
		ILayoutElement above = isBelowEverything ? layout.RootPanel : layout.RootPanel.Descendents().OfType<LayoutDocumentPaneGroup>().First();
		var column = new LayoutPanel { Orientation = Orientation.Vertical };

		if (isBelowEverything)
			layout.RootPanel = column;
		else
			above.Parent.ReplaceChild(above, column);

		column.Children.Add((ILayoutPanelElement)above);
		column.Children.Add(group);
		layout.CollectGarbage();
		WpfTestHost.Flush();
	}

	private string Ask(string command)
	{
		string answer = _ide!.Ask(command);

		WpfTestHost.Flush();

		return answer;
	}

	[TestMethod]
	[Timeout(180000)]
	public void APanelIsAPaneOfTheScriptEditor_AndABuiltInLayoutHasNone() => WpfTestHost.Run(() =>
	{
		FixtureProject project = CreateProject("First");

		_ = Start();
		StringAssert.StartsWith(Ask("Show"), "Refused NotPossible False The panels of extensions are in the script editor");

		ProjectSessionViewModel session = Open(project);
		StudioDock dock = GetDock(session);
		LayoutAnchorable explorer = GetPane(dock, StudioPaneIds.Explorer);

		Assert.IsTrue(dock.Presenter.IsPanelVisible(Tips), "The extension shows it at first.");
		Assert.IsFalse(dock.Presenter.IsPanelVisible(ToDo));
		Assert.AreEqual(250.0, ((LayoutAnchorablePane)GetPane(dock, Tips).Parent).DockWidth.Value);
		Assert.AreEqual("nothing", Ask("Told"), "Nobody has seen it yet.");

		object? active = dock.Manager.ActiveContent;

		Assert.AreEqual("Done  True", Ask("Show"));
		Assert.AreEqual("docked explorer outline " + ToDo, DescribePlace(dock, ToDo));
		Assert.IsTrue(GetPane(dock, ToDo).IsSelected);
		Assert.AreSame(active, dock.Manager.ActiveContent, "The user goes on where they were.");
		Assert.AreEqual(session.Session.Project.Root, GetContent(dock, ToDo)?.Uid);
		StringAssert.StartsWith(Ask("Told"), "made ");

		Assert.AreEqual("Done False", Ask("Hide"));
		Assert.AreEqual("Unchanged False", Ask("Hide"));
		StringAssert.StartsWith(Ask("Told"), "hidden ");

		// The user has it in the menus of the script editor and of the window.
		CommandHost commands = _ide!.Get<CommandHost>();
		string command = _ide.Get<ExtensionPanels>().Find(ToDo)!.CommandId;

		MenuItem view = VisualTree.FindAll<Menu>((UIElement)GetLayouts(session).Dock!.Manager.FindCommonVisualAncestor(_window!)).SelectMany(static menu => menu.Items.OfType<MenuItem>()).Single(static item => item.Header as string == "_View");
		MenuItem item = view.Items.OfType<MenuItem>().Single(static item => item.Header as string == "To__do");

		Assert.IsFalse(item.IsChecked);

		MenuItem extensions = VisualTree.FindAll<TitleBarView>(_window!).Single().ExtensionsMenuItem;

		Assert.AreEqual(Visibility.Visible, extensions.Visibility);
		Assert.IsTrue(extensions.Items.OfType<MenuItem>().Any(static item => item.Header as string == "To__do"));

		_ = WpfTestHost.Await(commands.RunAsync(new Nickelony.Toolkit.Commands.CommandRunRequest(command)));
		Assert.IsTrue(dock.Presenter.IsPanelVisible(ToDo));

		dock.Presenter.HidePanel(ToDo);
		WpfTestHost.Flush();
		Assert.IsFalse(_ide.Get<ExtensionPanels>().Find(ToDo)!.IsShown, "The user can hide it with its own button.");
		Assert.IsTrue(explorer.IsSelected);

		// A built-in layout takes it away, and one of the user brings it back.
		StudioLayoutService layouts = GetLayouts(session);

		_ = Ask("Show");

		(EditorLayoutState editors, string panels) = layouts.Capture()!.Value;

		Assert.IsTrue(layouts.Layouts.Save("Mine", editors, panels));
		Assert.IsTrue(layouts.Switch("Classic"));
		Assert.IsFalse(dock.Presenter.IsPanelVisible(ToDo));
		Assert.IsFalse(dock.Presenter.IsPanelVisible(Tips));
		Assert.IsFalse(_ide.Get<ExtensionPanels>().Find(ToDo)!.IsShown);
		Assert.IsTrue(layouts.Switch("Mine"));
		Assert.AreEqual("docked explorer outline " + ToDo, DescribePlace(dock, ToDo));
		Assert.IsTrue(_ide.Get<ExtensionPanels>().Find(ToDo)!.IsShown);
		WpfTestHost.Flush();
		Assert.IsNotNull(GetContent(dock, ToDo));
		Assert.IsFalse(Ask("Told").Contains("made", StringComparison.Ordinal), "It is the same content.");
	});

	[TestMethod]
	[Timeout(300000)]
	[DataRow("docked")]
	[DataRow("floating")]
	[DataRow("side bar")]
	[DataRow("hidden")]
	public void ThePlaceIsKept_WhileTheExtensionDoesNotRun(string place) => WpfTestHost.Run(() =>
	{
		FixtureProject project = CreateProject("First");

		_ = Start();

		StudioDock dock = GetDock(Open(project));

		_ = Ask("Show");
		dock.Presenter.HidePanel(Tips);

		LayoutAnchorable pane = GetPane(dock, ToDo);

		switch (place)
		{
			case "floating":
				(pane.FloatingLeft, pane.FloatingTop, pane.FloatingWidth, pane.FloatingHeight) = (100.0, 100.0, 220.0, 230.0);
				pane.Float();
				break;

			case "side bar":
				pane.ToggleAutoHide();
				break;

			case "hidden":
				pane.Hide();
				break;
		}

		WpfTestHost.Flush();

		string before = DescribePlace(dock, ToDo);

		StringAssert.StartsWith(before, place);
		End();

		// Two starts without it: what the first one saves is what the second one reads.
		for (int time = 0; time < 2; time++)
		{
			_ = Start(isTurnedOn: false);

			ProjectSessionViewModel session = Open(project);

			dock = GetDock(session);
			Assert.IsFalse(dock.Presenter.IsPanelVisible(ToDo));
			Assert.AreEqual(0, dock.Manager.FloatingWindows.Count(static window => window.IsVisible));
			Assert.IsTrue(GetPane(dock, StudioPaneIds.Explorer).IsVisible);
			End();
		}

		_ = Start(isFirst: false);
		dock = GetDock(Open(project));
		Assert.AreEqual(before, DescribePlace(dock, ToDo));
		Assert.IsFalse(dock.Presenter.IsPanelVisible(Tips), "The user has hidden it.");

		// The user finds it where it was.
		if (place == "hidden")
		{
			_ = Ask("Show");
			Assert.AreEqual("docked explorer outline " + ToDo, DescribePlace(dock, ToDo));
		}

		if (place == "floating")
			Assert.AreEqual(220.0, dock.Manager.FloatingWindows.Single(static window => window.IsVisible).Width, 1.0);
	});

	[TestMethod]
	[Timeout(300000)]
	[DataRow("Classic", false)]
	[DataRow("Classic", true)]
	[DataRow("Default", false)]
	[DataRow("Default", true)]
	public void ALayoutFromBeforeTheExtension_KeepsItsDirectionAndOrder(string name, bool isBelowEverything) => WpfTestHost.Run(() =>
	{
		FixtureProject project = CreateProject("First");

		_ = Start(isTurnedOn: false);

		StudioLayoutService layouts = GetLayouts(Open(project));

		Assert.IsTrue(layouts.Switch(name));
		WpfTestHost.Flush();
		DropAtTheBottom(layouts.Dock!, StudioPaneIds.Output, isBelowEverything);

		string before = DescribeTree(layouts.Dock!);
		(EditorLayoutState editors, string panels) = layouts.Capture()!.Value;

		StringAssert.StartsWith(before, isBelowEverything || name == "Classic" ? "Vertical[" : "Horizontal[");
		End();
		_ = Start(isFirst: false);

		ProjectSessionViewModel session = Open(project);

		layouts = GetLayouts(session);
		Assert.AreEqual(before, DescribeTree(layouts.Dock!), "The start of the project.");

		// One of the user, which is chosen.
		Assert.IsTrue(layouts.Layouts.Save("Mine", editors, panels));
		Assert.IsTrue(layouts.Switch("Default"));
		Assert.IsTrue(layouts.Switch("Mine"));
		WpfTestHost.Flush();
		Assert.AreEqual(before, DescribeTree(layouts.Dock!), "A layout that is chosen.");

		// Each pane has its default place, and the rest stands as before.
		_ = Ask("Show");
		Assert.IsTrue(layouts.Dock!.Presenter.IsPanelVisible(ToDo));
		layouts.Dock.Presenter.HidePanel(ToDo);
		WpfTestHost.Flush();
		Assert.AreEqual(before, DescribeTree(layouts.Dock));
		layouts.Dock.Presenter.ShowPanel(Tips);
		WpfTestHost.Flush();

		string withTips = DescribeTree(layouts.Dock);

		Assert.AreEqual(before, withTips.Replace($"Horizontal[{Tips} {before}]", before).Replace(Tips + " ", string.Empty).Replace(" " + Tips, string.Empty).Replace("Tabs[outline]", "outline"));

		if (withTips.StartsWith("Horizontal[" + Tips, StringComparison.Ordinal))
			Assert.AreEqual(250.0, ((LayoutAnchorablePane)GetPane(layouts.Dock, Tips).Parent).DockWidth.Value);

		layouts.Dock.Presenter.HidePanel(Tips);
		End();

		// What was saved is good for a start without the extension.
		_ = Start(isTurnedOn: false);
		Assert.AreEqual(before, DescribeTree(GetDock(Open(project))));
	});

	[TestMethod]
	[Timeout(180000)]
	public void ALayoutThatCannotBeRead_LeavesTheDirectionOfTheDock() => WpfTestHost.Run(() =>
	{
		_ = Start();

		StudioLayoutService layouts = GetLayouts(Open(CreateProject("First")));

		DropAtTheBottom(layouts.Dock!, StudioPaneIds.Output, isBelowEverything: true);

		string before = DescribeTree(layouts.Dock!);

		Assert.IsFalse(layouts.Apply(new EditorLayoutState(), "<LayoutRoot", "broken"));
		Assert.AreEqual(before, DescribeTree(layouts.Dock!));
	});

	[TestMethod]
	[Timeout(300000)]
	[DataRow("column", "on")]
	[DataRow("column", "hidden")]
	[DataRow("column", "off")]
	[DataRow("column", "not installed")]
	[DataRow("tab", "on")]
	[DataRow("tab", "hidden")]
	[DataRow("tab", "off")]
	[DataRow("tab", "not installed")]
	public void TheScriptCatalogStaysInALayoutOfTheUser_WhenOnlyAPanelStandsBesideIt(string place, string there) => WpfTestHost.Run(() =>
	{
		FixtureProject with = CreateProject("First");
		FixtureProject without = CreateProject("Second", EngineIds.Ten);

		_ = Start();

		StudioLayoutService layouts = GetLayouts(Open(with));
		StudioDock dock = layouts.Dock!;

		_ = Ask("Show");
		dock.Presenter.HidePanel(Tips);

		LayoutAnchorable catalog = GetPane(dock, StudioPaneIds.ScriptCatalog);
		LayoutAnchorable panel = GetPane(dock, ToDo);
		var group = new LayoutAnchorablePaneGroup { Orientation = Orientation.Vertical, DockWidth = new GridLength(300.0) };

		catalog.Parent.RemoveChild(catalog);
		panel.Parent.RemoveChild(panel);
		group.Children.Add(new LayoutAnchorablePane(catalog));

		if (place == "tab")
			((LayoutAnchorablePane)group.Children[0]).Children.Add(panel);
		else
			group.Children.Add(new LayoutAnchorablePane(panel));

		dock.Manager.Layout.RootPanel.Children.Insert(0, group);
		dock.Manager.Layout.CollectGarbage();
		WpfTestHost.Flush();

		string before = DescribeTree(dock);
		string withoutPanel = before.Replace($"Vertical[{StudioPaneIds.ScriptCatalog} {ToDo}]", StudioPaneIds.ScriptCatalog).Replace($"Tabs[{StudioPaneIds.ScriptCatalog} {ToDo}]", StudioPaneIds.ScriptCatalog);
		(EditorLayoutState editors, string panels) = layouts.Capture()!.Value;

		Assert.AreNotEqual(before, withoutPanel);

		if (there is "off" or "not installed")
		{
			End();

			if (there == "not installed")
				Directory.Delete(Path.Combine(_folder.Path, "Panels"), recursive: true);

			_ = Start(isTurnedOn: false);
		}

		// The other project uses the layout and changes nothing else in it, more than once.
		StudioLayoutService others = GetLayouts(Open(without));

		Assert.IsTrue(others.Layouts.Save("Mine", editors, panels));

		for (int time = 0; time < 2; time++)
		{
			Assert.IsTrue(others.Switch("Mine"));
			WpfTestHost.Flush();
			Assert.IsFalse(others.Dock!.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Any(static pane => pane.ContentId == StudioPaneIds.ScriptCatalog));

			if (there == "hidden")
				others.Dock.Presenter.HidePanel(ToDo);

			Assert.IsTrue(others.Switch("Default"));
		}

		string kept = others.Layouts.Find("Mine")!.Panels;

		if (there == "off")
		{
			End();
			_ = Start(isFirst: false);
		}

		layouts = GetLayouts(Open(with));
		Assert.IsTrue(layouts.Layouts.Save("Mine", editors, kept));
		Assert.IsTrue(layouts.Switch("Mine"));
		WpfTestHost.Flush();
		Assert.AreEqual(there is "on" or "off" ? before : withoutPanel, DescribeTree(layouts.Dock!));

		if (there == "hidden")
		{
			layouts.Dock!.Presenter.ShowPanel(ToDo);
			Assert.AreEqual(before, DescribeTree(layouts.Dock));
		}
	});

	[TestMethod]
	[Timeout(180000)]
	public void ThePaneOfAnExtensionThatIsNotInstalledAnyMoreGoes() => WpfTestHost.Run(() =>
	{
		FixtureProject project = CreateProject("First");

		_ = Start();
		_ = Open(project);
		_ = Ask("Show");
		End();
		Directory.Delete(Path.Combine(_folder.Path, "Panels"), recursive: true);
		_ = Start(isTurnedOn: false);

		StudioDock dock = GetDock(Open(project));

		Assert.IsFalse(dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Any(static pane => pane.ContentId.StartsWith("ext:", StringComparison.Ordinal)));
		Assert.AreEqual("docked explorer outline", DescribePlace(dock, StudioPaneIds.Explorer));
	});

	[TestMethod]
	[Timeout(300000)]
	public void EachOpenProjectHasItsOwnContent_WhichEndsWithIt() => WpfTestHost.Run(() =>
	{
		FixtureProject first = CreateProject("First");
		FixtureProject second = CreateProject("Second", EngineIds.Ten);

		_ = Start();

		ProjectSessionViewModel one = Open(first);

		_ = Ask("Show");

		ProjectSessionViewModel two = Open(second);
		ShellViewModel shell = _ide!.Get<ShellViewModel>();
		ExtensionPanelEntry panel = _ide.Get<ExtensionPanels>().Find(ToDo)!;

		Assert.IsFalse(panel.IsShown, "The project in front does not show it.");
		Assert.IsFalse(GetDock(two).Presenter.IsPanelVisible(Tips), "Only the first project shows it at first.");
		Assert.AreEqual("Done  True", Ask("Show"));

		Assert.AreEqual(two.Session.Project.Root, ReadProjectOfContent(two));

		_ = Ask("Hide");
		shell.SwitchTo(one);
		WpfTestHost.Flush();
		Assert.IsTrue(panel.IsShown);
		Assert.AreEqual(one.Session.Project.Root, ReadProjectOfContent(one));

		string told = Ask("Told");

		StringAssert.Contains(told, "made " + Path.GetFileName(one.Session.Project.Root));
		StringAssert.Contains(told, "made " + Path.GetFileName(two.Session.Project.Root));

		string name = Path.GetFileName(one.Session.Project.Root);
		WeakReference content = Close(shell, one);

		told = Ask("Told");
		StringAssert.Contains(told, "ended " + name + ", disposed " + name);
		Assert.IsFalse(told.Contains("ended " + Path.GetFileName(two.Session.Project.Root), StringComparison.Ordinal));
		WpfTestHost.WaitUntil(
			() =>
			{
				WpfTestHost.Flush();
				GC.Collect();
				GC.WaitForPendingFinalizers();

				return !content.IsAlive;
			},
			"the end of the content of the closed project");
	});

	[TestMethod]
	[Timeout(180000)]
	public void TheProgramEndsWithAnOpenPanel() => WpfTestHost.Run(() =>
	{
		Ide ide = Start();
		StudioDock dock = GetDock(Open(CreateProject("First")));

		_ = Ask("Show");
		Assert.IsNotNull(GetContent(dock, ToDo));

		// As ExtensionStartup and the end of the program do it when a project is still open.
		_window!.Hide();
		ide.Get<ExtensionContents>().EndAll();
		Assert.IsNull(GetContent(dock, ToDo));
		Assert.IsTrue(ide.Provider.DisposeAtExit(TimeSpan.FromSeconds(30)), "Every service ended in time.");
		ide.Dispose();
		(_ide, _window) = (null, null);
	});

	// Methods of their own, so that the test itself holds no content.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static string? ReadProjectOfContent(ProjectSessionViewModel session)
		=> GetContent(GetDock(session), ToDo)?.Uid;

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference Close(ShellViewModel shell, ProjectSessionViewModel session)
	{
		var content = new WeakReference(GetContent(GetDock(session), ToDo));

		Assert.IsTrue(content.IsAlive);
		_ = WpfTestHost.Await(shell.CloseSessionAsync(session));
		WpfTestHost.Flush();

		return content;
	}

	[TestMethod]
	[Timeout(180000)]
	public void AContentThatThrowsWhileItIsHidden_LeavesTheLayoutWhole() => WpfTestHost.Run(() =>
	{
		_ = Start();

		ProjectSessionViewModel session = Open(CreateProject("First"));
		StudioDock dock = GetDock(session);
		StudioLayoutService layouts = GetLayouts(session);

		_ = Ask("Show");
		(EditorLayoutState editors, string panels) = layouts.Capture()!.Value;
		_ = layouts.Layouts.Save("Mine", editors, panels);
		GetContent(dock, ToDo)!.Tag = "throw";

		Assert.IsTrue(layouts.Switch("Classic"));
		WpfTestHost.Flush();
		Assert.IsFalse(dock.Presenter.IsPanelVisible(ToDo));
		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer));
		Assert.IsTrue(_ide!.Messages.Errors.Concat([_ide.Get<StatusBarViewModel>().Message]).Any(static message => message.Contains("Panels", StringComparison.Ordinal)), "The user hears which extension it was.");

		// It throws again and again, and is taken out.
		for (int time = 0; time < 2; time++)
		{
			Assert.IsTrue(layouts.Switch("Mine"));
			WpfTestHost.Flush();
			Assert.IsTrue(layouts.Switch("Classic"));
			WpfTestHost.Flush();
		}

		Assert.IsTrue(layouts.Switch("Mine"));
		WpfTestHost.Flush();
		Assert.IsNull(GetContent(dock, ToDo)?.Tag, "A text with a button stands there instead.");
		Assert.IsNotNull(VisualTree.FindAll<Button>((ExtensionContent)GetPane(dock, ToDo).Content).FirstOrDefault());
	});

	[TestMethod]
	[Timeout(180000)]
	public void WhatIsTypedInAPanelStaysThere() => WpfTestHost.Run(() =>
	{
		_ = Start();

		ProjectSessionViewModel session = Open(CreateProject("First"));
		StudioDock dock = GetDock(session);

		_ = Ask("Show");

		TextBox box = VisualTree.FindAll<TextBox>(GetContent(dock, ToDo)!).First();

		_ = Keyboard.Focus(box);
		Assert.IsTrue(box.IsKeyboardFocused);

		// F6 goes to the next part of the script editor from everywhere else.
		foreach (Key key in new[] { Key.F6, Key.A, Key.Delete, Key.F3, Key.Escape })
			Assert.IsFalse(IsTakenByTheProgram(box, key, ModifierKeys.None), key.ToString());

		foreach (Key key in new[] { Key.A, Key.C, Key.X, Key.V, Key.Z })
			Assert.IsFalse(IsTakenByTheProgram(box, key, ModifierKeys.Control), "Ctrl+" + key);

		Assert.IsTrue(box.IsKeyboardFocused);
		Assert.IsTrue(IsTakenByTheProgram(box, Key.M, ModifierKeys.Control | ModifierKeys.Shift), "The keys of the whole script editor work.");

		dock.FocusPane(StudioPaneIds.Explorer);
		WpfTestHost.Flush();
		Assert.IsTrue(IsTakenByTheProgram((UIElement)Keyboard.FocusedElement, Key.F6, ModifierKeys.None));

		static bool IsTakenByTheProgram(UIElement focused, Key key, ModifierKeys modifiers)
		{
			KeyEventArgs e = SyntheticKeyEvents.KeyDown(PresentationSource.FromVisual(focused)!, key, modifiers);

			focused.RaiseEvent(e);
			WpfTestHost.Flush();

			return e.Handled;
		}
	});

	[TestMethod]
	[Timeout(180000)]
	public void AKeyThatAPanelLeavesUnused_IsNoKeyOfTheProgramEither() => WpfTestHost.Run(() =>
	{
		Ide ide = Start();
		StudioDock dock = GetDock(Open(CreateProject("First")));
		var ran = new List<string>();
		using var host = new CommandHost();

		_ = host.Register("test", [Create("launch"), Create("extension"), Create("switch")]);

		WorkbenchKeyBindings keys = WpfTestHost.Await(WorkbenchKeyBindings.CreateAsync(
			host,
			[Bind("launch", KeyCode.F4, KeyModifiers.None), Bind("extension", KeyCode.F9, KeyModifiers.None), Bind("switch", KeyCode.P, KeyModifiers.Control | KeyModifiers.Alt)],
			Path.Combine(_folder.Path, "keys.json"),
			new NoEditor()));
		using IDisposable fallThrough = StudioKeyFallThrough.Attach(_window!, keys, ide.Get<StudioFocus>());

		_ = Ask("Show");

		TextBox box = VisualTree.FindAll<TextBox>(GetContent(dock, ToDo)!).First();

		_ = Keyboard.Focus(box);
		Assert.IsTrue(box.IsKeyboardFocused);
		Assert.AreEqual("switch", Press());

		dock.FocusPane(StudioPaneIds.Explorer);
		WpfTestHost.Flush();
		Assert.IsNull(ExtensionContent.Find(Keyboard.FocusedElement as DependencyObject));
		Assert.IsTrue(ide.Get<StudioFocus>().IsInStudio);
		Assert.AreEqual("launch, extension, switch", Press());

		string Press()
		{
			var focused = (UIElement)Keyboard.FocusedElement;

			ran.Clear();
			_ = SyntheticKeyEvents.Press(focused, Key.F4);
			_ = SyntheticKeyEvents.Press(focused, Key.F9);
			_ = SyntheticKeyEvents.Press(focused, Key.P, ModifierKeys.Control | ModifierKeys.Alt);
			WpfTestHost.Flush();

			return string.Join(", ", ran);
		}

		CommandDescriptor Create(string id)
			=> CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) => { ran.Add(id); return Task.CompletedTask; }).WithTitle(id);

		static WorkbenchKeyBinding Bind(string id, KeyCode key, KeyModifiers modifiers)
			=> WorkbenchKeyBinding.Create(id, KeyScope.Global, new KeyStroke(key, modifiers));
	});

	[TestMethod]
	[Timeout(180000)]
	public void AContentWhoseProjectClosesWhileItIsMade_IsDisposedOnce() => WpfTestHost.Run(() =>
	{
		_ = Start();

		ProjectSessionViewModel session = Open(CreateProject("First"));
		ShellViewModel shell = _ide!.Get<ShellViewModel>();
		var place = (ExtensionContent)GetPane(GetDock(session), ToDo).Content;
		string name = Path.GetFileName(session.Session.Project.Root);
		Task<bool>? closing = null;

		_ = Ask("Slow");
		_ = Ask("Told");
		_ = System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() => closing = shell.CloseSessionAsync(session));
		Assert.IsFalse(place.Make());
		Assert.IsTrue(WpfTestHost.Await(closing!));
		Assert.AreEqual($"made {name}, ended {name}, disposed {name}", Ask("Told"));
		Assert.IsNull(place.Child);
		Assert.IsFalse(place.Make());
	});

	[TestMethod]
	[Timeout(180000)]
	public void AContentThatIsThrownAwayWhileItIsMade_IsNeverShown() => WpfTestHost.Run(() =>
	{
		Ide ide = Start();
		ExtensionContents contents = ide.Get<ExtensionContents>();
		ExtensionManifest extension = ide.Get<ExtensionHost>().Running[0].Manifest;
		ExtensionContent place = null!;
		int made = 0, disposed = 0;
		CancellationToken life = default;

		place = contents.Add(extension, token =>
		{
			life = token;
			made++;
			Assert.IsFalse(place.Make(), "It is made once.");
			place.End();

			return new Counted(() => disposed++);
		});

		Assert.IsFalse(place.Make());
		Assert.IsTrue(life.IsCancellationRequested);
		Assert.AreEqual((1, 1), (made, disposed));
		place.End();
		Assert.IsNull(place.Child);
		Assert.AreEqual((1, 1), (made, disposed));

		// Stopping because of the token is no fault.
		place = contents.Add(extension, token =>
		{
			place.End();
			token.ThrowIfCancellationRequested();

			return new Border();
		});
		ide.Messages.Errors.Clear();
		Assert.IsFalse(place.Make());
		Assert.AreEqual(0, ide.Messages.Errors.Count);
	});

	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	private sealed class Counted(Action dispose) : Border, IDisposable
	{
		public void Dispose()
			=> dispose();
	}

	[TestMethod]
	[Timeout(180000)]
	public void ShowingAPanelOpensThePageOfTheScriptEditor() => WpfTestHost.Run(() =>
	{
		_ = Start();

		ProjectSessionViewModel session = Open(CreateProject("First"), isScriptShown: false);

		_ = WpfTestHost.Await(_ide!.Get<OpenStudios>().StartAsync(session, CancellationToken.None));
		Assert.AreNotSame(session.GetPage(ShellPageIds.Script), session.CurrentPage);
		Assert.AreEqual("Done  True", Ask("Show"));
		Assert.AreSame(session.GetPage(ShellPageIds.Script), session.CurrentPage);
		WpfTestHost.WaitUntil(() => GetContent(GetDock(session), ToDo) is not null, "the content");
	});

	[TestMethod]
	[Timeout(180000)]
	public void WithoutAScriptEditorNoPanelIsShown() => WpfTestHost.Run(() =>
	{
		// The projects of this shell have none.
		using var parts = new ShellParts();
		Ide ide = Start();
		var panels = new StudioPanels(ide.Get<ExtensionPanels>(), new OpenStudios(parts.Shell), parts.Shell, ide.Get<IExtensionWindowSettings>(), parts.Text);

		panels.Attach();

		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Without a studio", EngineIds.Ten));

		Assert.AreEqual($"Refused NotPossible False TombIDE.Shell.Extensions.NoScriptEditor({session.Name})", Ask("Show"));
		StringAssert.StartsWith(Ask("Hide"), "Refused");
		Assert.IsFalse(ide.Get<CommandHost>().CanRun(ide.Get<ExtensionPanels>().Find(ToDo)!.CommandId));
	});
}
