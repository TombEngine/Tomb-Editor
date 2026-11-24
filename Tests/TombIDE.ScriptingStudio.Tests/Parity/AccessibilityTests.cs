using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The keyboard and screen reader pass of phase 10: every button that shows only an icon has a name, the Problems filters have names, and the commands that show a pane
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
}
