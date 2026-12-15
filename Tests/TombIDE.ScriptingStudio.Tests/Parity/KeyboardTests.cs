using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.TreeList.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The keyboard pass of phase 10 part C, in process: where the focus lands when a command or F6 moves it into a pane, that Tab leaves a toolbar and a data grid (one stop each, the
/// arrow keys move inside), and that a row of the Problems list is read by its words and not by the text of its record.
/// </summary>
[TestClass]
public class KeyboardTests
{
	private static bool IsInside(DependencyObject? element, DependencyObject ancestor)
	{
		for (DependencyObject? current = element; current is not null; current = current is Visual ? VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
		{
			if (ReferenceEquals(current, ancestor))
				return true;
		}

		return false;
	}

	private static T? FindDescendant<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				return match;

			if (FindDescendant<T>(child) is { } inner)
				return inner;
		}

		return null;
	}

	[TestMethod]
	public void TheFocusOfAPane_LandsOnItsListOrTree_NotOnTheFirstToolbarButton() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		dock.FocusPane(StudioPaneIds.Explorer);
		WpfTestHost.Flush();

		TreeListView tree = FindDescendant<TreeListView>(studio.View)!;

		Assert.IsTrue(IsInside(Keyboard.FocusedElement as DependencyObject, tree), "The Explorer takes the focus on its tree: " + Keyboard.FocusedElement);

		dock.FocusPane(StudioPaneIds.Problems);
		WpfTestHost.Flush();

		DataGrid problems = (DataGrid)FindDescendant<ProblemsView>(studio.View)!.FindName("Grid");

		Assert.IsTrue(IsInside(Keyboard.FocusedElement as DependencyObject, problems), "The Problems take the focus on their list: " + Keyboard.FocusedElement);
	});

	[TestMethod]
	public void InsideAPane_TabLeavesTheToolbarForTheBoxAndTheTree_AndTheToolbarIsOneStop() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		dock.FocusPane(StudioPaneIds.Explorer);
		WpfTestHost.Flush();

		ExplorerView view = FindDescendant<ExplorerView>(studio.View)!;
		var filter = (TextBox)view.FindName("Filter");
		ToolBar toolbar = FindDescendant<ToolBar>(view)!;
		Button first = toolbar.Items.OfType<Button>().First();

		Assert.IsTrue(first.Focus());

		// One Tab from the first button of the toolbar is the filter box, not the second button.
		Assert.IsTrue(first.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
		Assert.AreSame(filter, Keyboard.FocusedElement, "The toolbar is one tab stop: Tab goes on to the filter box.");

		Assert.IsTrue(filter.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
		Assert.IsTrue(IsInside(Keyboard.FocusedElement as DependencyObject, FindDescendant<TreeListView>(view)!), "and then to the tree.");
	});

	[TestMethod]
	public void ARowOfTheProblemsList_IsReadByItsWords_NotByTheTextOfItsRecord() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		problems.SetProblems("Build", [
			new ScriptProblem(script, new(new(4, 2), new(4, 8)), DiagnosticSeverity.Warning, "careful", "Build"),
			new ScriptProblem(null, null, DiagnosticSeverity.Error, "no place", "Build")]);

		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.Count(static row => row.Entry.Source == "Build") == 2, "the rows are refreshed");

		ProblemRow warning = viewModel.Rows.Single(static row => row.Message == "careful");
		ProblemRow none = viewModel.Rows.Single(static row => row.Message == "no place");

		Assert.AreEqual("Warning: careful. Script.txt, line 5, column 3.", warning.ToString());
		Assert.AreEqual("Error: no place. Script.txt.".Replace("Script.txt", none.File), none.ToString());
		Assert.IsFalse(warning.ToString().Contains("ProblemEntry", StringComparison.Ordinal));
	});

	[TestMethod]
	public void F6IntoAPane_AndThenTheCommandThatShowsIt_LandOnTheSameControl() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WpfTestHost.Flush();

		var parts = studio.Services.GetRequiredService<StudioParts>();
		StudioPart explorer = parts.GetParts().First(static part => part.Id == StudioPaneIds.Explorer);

		explorer.Focus();
		WpfTestHost.Flush();

		Assert.IsTrue(IsInside(Keyboard.FocusedElement as DependencyObject, FindDescendant<TreeListView>(studio.View)!), "F6 lands on the tree of the Explorer too.");

		LayoutAnchorable pane = studio.Services.GetRequiredService<StudioLayoutService>().Dock!.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static candidate => candidate.ContentId == StudioPaneIds.Explorer);

		Assert.IsTrue(pane.IsActive);
	});
}
