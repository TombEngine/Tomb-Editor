using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Accessibility;

/// <summary>
/// The keyboard and screen reader access of the studio: every button that shows only an icon has a name, the Problems filters have names, and the commands that show a pane
/// move the focus into it, so every pane is reachable by keyboard alone.
/// </summary>
[TestClass]
public class AccessibilityTests
{
	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	[TestMethod]
	public void EveryButtonOfTheToolbars_HasTheTitleOfItsCommandAsItsName_AndTheKeysAsItsAccelerator() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();
		int checkedButtons = 0;
		int withKeys = 0;

		foreach (string name in new[] { "Main", "Document" })
		{
			foreach (ButtonBase button in surfaces.CreateToolbar(name)!.Items.OfType<ButtonBase>())
			{
				checkedButtons++;

				string title = AutomationProperties.GetName(button);
				string keys = AutomationProperties.GetAcceleratorKey(button);

				Assert.IsTrue(title.Length > 0, $"A button of the toolbar {name} has no name: {button.ToolTip}");

				// The tooltip is the title and the keys, so a name that is only the title is what the tooltip says first, and the keys are not read as a part of the name.
				Assert.AreEqual(keys.Length == 0 ? title : $"{title} ({keys})", (string?)button.ToolTip);

				if (keys.Length > 0)
					withKeys++;
			}
		}

		Assert.IsTrue(checkedButtons >= 15, "The buttons of the two toolbars were checked.");
		Assert.IsTrue(withKeys >= 8, "Most of the commands have a key.");
	});

	[TestMethod]
	public void TheCloseButtonAndThePinOfATab_HaveTheNamesOfTheCloseAndUnpinCommands() => WpfTestHost.RunAsync(async () =>
	{
		// The texts differ from the defaults of the library ("Close" is the one of AvalonDock), so only a label that the host gave can pass.
		Dictionary<string, string> texts = new()
		{
			["~TombIDE.Commands.tab.close"] = "Close this tab",
			["~TombIDE.Commands.tab.unpin"] = "Release this tab"
		};

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<ILocalizationService>(new OverridingLocalization(new LocalizationService(), texts)));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		foreach (string name in new[] { "A.txt", "B.txt" })
		{
			string path = Path.Combine(studio.Root, name);

			await File.WriteAllTextAsync(path, name + "\r\n");
			await documents.OpenAsync(path);
		}

		WpfTestHost.Flush();

		Button[] closeButtons = [.. Descendants<Button>(studio.View.Dock.Manager).Where(static button => AutomationProperties.GetAutomationId(button) == "Close")];
		Button[] pins = [.. Descendants<Button>(studio.View.Dock.Manager).Where(static button => AutomationProperties.GetAutomationId(button) == "Pin")];

		Assert.IsTrue(closeButtons.Length >= 3, "Every tab has a close button of its own.");
		Assert.AreEqual(closeButtons.Length, pins.Length, "Every tab has a pin of its own.");

		foreach (Button close in closeButtons)
		{
			Assert.AreEqual("Close this tab", AutomationProperties.GetName(close), "The close button of a tab is named after the Close command of the host.");
			Assert.AreEqual("Close this tab", close.ToolTip);
		}

		foreach (Button pin in pins)
		{
			Assert.AreEqual("Release this tab", AutomationProperties.GetName(pin), "The pin of a tab is named after the Unpin Tab command of the host.");
			Assert.AreEqual("Release this tab", pin.ToolTip);
		}
	});

	[TestMethod]
	public void TheFiltersOfTheProblemsList_HaveNames() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		ProblemsView view = Descendants<ProblemsView>(studio.View).First();
		Control[] controls = [.. Descendants<ComboBox>(view).Cast<Control>().Concat(Descendants<TextBox>(view)).Concat(Descendants<ToggleButton>(view))];

		Assert.IsTrue(controls.Length >= 6, "The two combo boxes, the search box and the toggles.");

		foreach (Control control in controls.Where(static candidate => candidate.IsVisible && candidate.TemplatedParent is null))
			Assert.IsTrue(AutomationProperties.GetName(control).Length > 0 || control is ToggleButton { Content: string }, $"{control.GetType().Name} {control.ToolTip} has no name");
	});

	[TestMethod]
	public void TheCommandThatShowsAPane_MovesTheFocusIntoIt_AndTheBuildOnlySelectsTheOutputTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		// The Problems and the Compiler Output are tabs of one group: selecting the output brings it to the front, and nothing moves the focus.
		dock.Presenter.ShowPanel(StudioPaneIds.Problems);
		_ = dock.SelectPane(StudioPaneIds.Problems);

		AvalonDock.Layout.LayoutAnchorable output = dock.SelectPane(StudioPaneIds.Output)!;

		Assert.IsTrue(output.IsSelected);
		Assert.IsFalse(output.IsActive, "The editor keeps the focus.");

		dock.FocusPane(StudioPaneIds.Problems);
		WpfTestHost.Flush();

		AvalonDock.Layout.LayoutAnchorable problems = dock.SelectPane(StudioPaneIds.Problems)!;

		Assert.IsTrue(problems.IsSelected && problems.IsActive, "The pane that a command shows is the active one.");
	});

	[TestMethod]
	public void ThePaneCommands_MoveTheFocusIntoThePaneTheyShow_AndAHiddenPaneIsTheOneThatTakesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		foreach (string id in new[] { StudioPaneIds.Problems, StudioPaneIds.Explorer })
		{
			// The View menu entry of a pane and its key: the path of the person who works with the keyboard.
			dock.Presenter.HidePanel(id);

			Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest("view.pane." + id))).Outcome);
			WpfTestHost.Flush();

			LayoutAnchorable pane = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(candidate => candidate.ContentId == id);

			Assert.IsTrue(pane.IsSelected && pane.IsActive, $"The pane {id} that the command showed is the active one.");
			Assert.IsTrue(((UIElement)pane.Content).IsKeyboardFocusWithin, $"The keyboard focus is inside the pane {id}.");

			// The same command hides it again, and does not move the focus into a pane that is gone.
			_ = await commands.RunAsync(new CommandRunRequest("view.pane." + id));

			Assert.IsFalse(dock.Presenter.IsPanelVisible(id));
		}
	});

	private static LayoutAnchorable PaneOf(StudioDock dock, string id)
		=> dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(candidate => candidate.ContentId == id);

	[TestMethod]
	public void FindInFiles_ShowsThePaneThatWasBehindAnotherTab_AndPutsTheFocusOnTheBox_EachTimeItIsAsked() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		dock.Presenter.ShowPanel(StudioPaneIds.FindInFiles);

		for (int round = 0; round < 2; round++)
		{
			// The Problems come to the front, so the Find in Files pane is unloaded: the request that shows it comes before it is loaded again.
			_ = dock.SelectPane(StudioPaneIds.Problems);
			WpfTestHost.Flush();

			Assert.IsFalse(PaneOf(dock, StudioPaneIds.FindInFiles).IsSelected);
			Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.SearchFindInFiles))).Outcome);
			WpfTestHost.Flush();

			LayoutAnchorable pane = PaneOf(dock, StudioPaneIds.FindInFiles);
			TextBox box = (TextBox)Descendants<FindInFilesView>(studio.View).Single().FindName("FindBox");

			Assert.IsTrue(pane.IsSelected && pane.IsActive, $"Round {round}: the pane is in front and active.");
			Assert.IsTrue(box.IsKeyboardFocusWithin, $"Round {round}: the focus is on the find box.");
		}
	});

	[TestMethod]
	public void TheClickOnTheErrorCountOfTheStatusBar_ShowsTheProblemsAndMovesTheFocusIntoThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		dock.Presenter.HidePanel(StudioPaneIds.Problems);

		studio.Services.GetRequiredService<ProblemsViewModel>().ShowOnly(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error);
		WpfTestHost.Flush();

		LayoutAnchorable pane = PaneOf(dock, StudioPaneIds.Problems);

		Assert.IsTrue(pane.IsSelected && pane.IsActive);
		Assert.IsTrue(((UIElement)pane.Content).IsKeyboardFocusWithin);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void RevealInTheExplorer_ShowsThePaneAndMovesTheFocusIntoIt_AndANewFileOnlyBringsItToTheFront() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		dock.Presenter.HidePanel(StudioPaneIds.Explorer);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerRevealActiveFile))).Outcome);
		WpfTestHost.Flush();

		LayoutAnchorable pane = PaneOf(dock, StudioPaneIds.Explorer);

		Assert.IsTrue(pane.IsSelected && pane.IsActive, "Reveal shows the pane and activates it.");
		Assert.IsTrue(((UIElement)pane.Content).IsKeyboardFocusWithin);

		// The box of a new file takes the focus itself: the pane is shown and in front, and nothing queues a move of the focus that would take the box's focus away.
		dock.Presenter.HidePanel(StudioPaneIds.Explorer);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerNewFile))).Outcome);
		WpfTestHost.Flush();

		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer));
		Assert.IsTrue(PaneOf(dock, StudioPaneIds.Explorer).IsSelected);
	});

	[TestMethod]
	public void ANewFile_BringsAnExplorerThatSitsBehindAnotherPaneToTheFront_AndTheFocusStaysInTheNameBox() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		// The Explorer is visible, but another tab of its group is in front of it.
		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Explorer));
		Assert.IsNotNull(dock.SelectPane(StudioPaneIds.Outline));
		WpfTestHost.Flush();

		LayoutAnchorable explorer = PaneOf(dock, StudioPaneIds.Explorer);

		Assert.IsFalse(explorer.IsSelected, "The Outline is in front of the Explorer.");
		Assert.IsTrue(PaneOf(dock, StudioPaneIds.Outline).IsSelected);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerNewFile))).Outcome);
		WpfTestHost.Flush();

		Assert.IsTrue(explorer.IsSelected, "New File brings the Explorer to the front, so the name box can be seen.");
		Assert.IsFalse(PaneOf(dock, StudioPaneIds.Outline).IsSelected);

		// The box takes the focus itself, which is why the pane is selected and not focused: a move of the focus into the pane would take it from the box.
		await WpfTestHost.WaitUntilAsync(() => Keyboard.FocusedElement is TextBox box && ((UIElement)explorer.Content).IsAncestorOf(box), "the name box of the new file has the keyboard focus");
	});

	// The localization of the studio with some texts replaced, for a test that must tell a text of the host from a default of a library.
	private sealed class OverridingLocalization(ILocalizationService inner, IReadOnlyDictionary<string, string> overrides) : ILocalizationService
	{
		public string? NamespaceName => inner.NamespaceName;

		public string? ComponentName => inner.ComponentName;

		public string this[string key]
			=> overrides.TryGetValue(key, out string? text) ? text : inner[key];

		public ILocalizationService WithKeysFor(INotifyPropertyChanged viewModel)
		{
			_ = inner.WithKeysFor(viewModel);

			return this;
		}

		public bool TryGet(string key, [NotNullWhen(true)] out string? value)
		{
			if (overrides.TryGetValue(key, out value))
				return true;

			return inner.TryGet(key, out value);
		}

		public string Format(string key, params object[] args)
			=> string.Format(this[key], args);
	}
}
