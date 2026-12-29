using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Building;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The filters of the Problems list: the scope, the Errors / Warnings / Messages toggles with their counts, the source, the text, the grouping by
/// file, the choices kept per project, and the counts of the status bar that open the list limited to a kind.
/// </summary>
[TestClass]
public class ProblemsFilterTests
{
	private static Task<StudioHarness> StartAsync(string? existingRoot = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc.txt"), "; an include that no tab shows\r\n");
			},
			existingRoot: existingRoot);

	// Two sources, as the studio has them: the build, and the language (the tracker names each list after its source).
	private static (ScriptProblem[] Build, ScriptProblem[] Language) Problems(StudioHarness studio)
	{
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string include = Path.Combine(studio.ScriptFolder, "Inc.txt");

		return (
			[
				new ScriptProblem(script, new(new(1, 0), new(1, 3)), DiagnosticSeverity.Error, "error in the script", "Build"),
				new ScriptProblem(include, new(new(4, 0), new(4, 3)), DiagnosticSeverity.Hint, "hint in the include", "Build")
			],
			[
				new ScriptProblem(script, new(new(2, 0), new(2, 3)), DiagnosticSeverity.Warning, "warning in the script", "IrisScript"),
				new ScriptProblem(include, new(new(1, 0), new(1, 3)), DiagnosticSeverity.Error, "error in the include", "IrisScript"),
				new ScriptProblem(include, new(new(3, 0), new(3, 3)), DiagnosticSeverity.Information, "message in the include", "IrisScript")
			]);
	}

	private static async Task<ProblemsViewModel> FillAsync(StudioHarness studio)
	{
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		var service = studio.Services.GetRequiredService<ProblemsService>();
		(ScriptProblem[] build, ScriptProblem[] language) = Problems(studio);

		service.SetProblems("Build", build);
		service.SetProblems("IrisScript", language);

		await WpfTestHost.WaitUntilAsync(() => viewModel.ErrorCount > 1, "the rows are refreshed");

		return viewModel;
	}

	private static string[] Messages(ProblemsViewModel viewModel)
		=> [.. viewModel.Rows.Select(static row => row.Message).Order(StringComparer.Ordinal)];

	[TestMethod]
	public void EveryCombinationOfTheThreeToggles_ShowsExactlyTheKindsThatAreOn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);

		for (int mask = 0; mask < 8; mask++)
		{
			viewModel.ShowErrors = (mask & 1) != 0;
			viewModel.ShowWarnings = (mask & 2) != 0;
			viewModel.ShowMessages = (mask & 4) != 0;

			int expected = ((mask & 1) != 0 ? 2 : 0) + ((mask & 2) != 0 ? 1 : 0) + ((mask & 4) != 0 ? 2 : 0);

			Assert.AreEqual(expected, viewModel.Rows.Count, "mask " + mask);
			Assert.IsTrue(viewModel.Rows.All(row => row.Entry.Severity switch
			{
				DiagnosticSeverity.Error => viewModel.ShowErrors,
				DiagnosticSeverity.Warning => viewModel.ShowWarnings,
				_ => viewModel.ShowMessages
			}), "mask " + mask + ": no row of a kind that is off");
		}
	});

	[TestMethod]
	public void TheCounts_FollowTheScope_AndIgnoreTheToggles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);

		Assert.AreEqual((2, 1, 2), (viewModel.ErrorCount, viewModel.WarningCount, viewModel.MessageCount));
		StringAssert.Contains(viewModel.ErrorsText, "2");

		viewModel.ShowErrors = false;
		viewModel.ShowMessages = false;

		Assert.AreEqual((2, 1, 2), (viewModel.ErrorCount, viewModel.WarningCount, viewModel.MessageCount), "A kind that is switched off still says how many it holds.");
		Assert.AreEqual(1, viewModel.Rows.Count);
	});

	[TestMethod]
	public void TheScope_FollowsTheActiveDocumentAndTheOpenTabs_AndAnUnopenedIncludeIsInTheProjectOnly() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ProblemsViewModel viewModel = await FillAsync(studio);
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string include = Path.Combine(studio.ScriptFolder, "Inc.txt");

		_ = await documents.OpenAsync(script);

		viewModel.Scope = ProblemScope.CurrentDocument;

		CollectionAssert.AreEqual(new[] { "error in the script", "warning in the script" }, Messages(viewModel));
		Assert.AreEqual((1, 1, 0), (viewModel.ErrorCount, viewModel.WarningCount, viewModel.MessageCount), "The counts are of the scope.");

		viewModel.Scope = ProblemScope.OpenDocuments;

		CollectionAssert.AreEqual(new[] { "error in the script", "warning in the script" }, Messages(viewModel), "The include has no tab, so it is not an open document.");

		viewModel.Scope = ProblemScope.EntireProject;

		Assert.AreEqual(5, viewModel.Rows.Count);
		CollectionAssert.Contains(Messages(viewModel), "error in the include", "The error of the unopened include shows in the project.");

		// Opening the include brings it into the open documents; making it active moves the current document.
		_ = await documents.OpenAsync(include);

		viewModel.Scope = ProblemScope.OpenDocuments;

		Assert.AreEqual(5, viewModel.Rows.Count);

		viewModel.Scope = ProblemScope.CurrentDocument;

		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.All(static row => row.File == "Inc.txt"), "the include is the current document");
		Assert.AreEqual(3, viewModel.Rows.Count);
	});

	[TestMethod]
	public void TheSourceAndTheText_NarrowTheList() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);

		// One source list for the whole call in this test: the problems of both sources came in through the build list, and each entry names its own source.
		CollectionAssert.IsSubsetOf(new[] { string.Empty, "Build", "IrisScript" }, viewModel.Sources.Select(static source => source.Value).ToArray(), string.Join("|", viewModel.Sources.Select(static source => source.Value)));

		viewModel.SourceFilter = "IrisScript";

		Assert.AreEqual(3, viewModel.Rows.Count);

		viewModel.SearchText = "include";

		CollectionAssert.AreEqual(new[] { "error in the include", "message in the include" }, Messages(viewModel));

		viewModel.SearchText = "inc.txt";

		Assert.AreEqual(2, viewModel.Rows.Count, "The text searches the file too.");

		viewModel.SearchText = "nothing like this";

		Assert.IsTrue(viewModel.IsEmpty);
		StringAssert.Contains(viewModel.EmptyText, "filters");
	});

	[TestMethod]
	public void ASourceFilterThatNoListHasAnyMore_FiltersNothing_InsteadOfHidingEveryProblem() => WpfTestHost.RunAsync(async () =>
	{
		// A saved filter of "NG_Scripter.NET" after the source became "IrisScript".
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);
		int all = viewModel.Rows.Count;

		viewModel.SourceFilter = "NG_Scripter.NET";

		Assert.AreEqual(all, viewModel.Rows.Count, "An absent source hides nothing.");
		Assert.IsFalse(viewModel.IsEmpty);

		viewModel.SourceFilter = "IrisScript";

		Assert.AreEqual(3, viewModel.Rows.Count, "A source that exists still filters.");
	});

	[TestMethod]
	public void TheChoices_ArePersistedPerProject_AndComeBackAfterAReopen() => WpfTestHost.RunAsync(async () =>
	{
		string root;

		await using (StudioHarness first = await StartAsync())
		{
			ProblemsViewModel viewModel = await FillAsync(first);

			viewModel.Scope = ProblemScope.OpenDocuments;
			viewModel.ShowMessages = false;
			viewModel.SourceFilter = "Build";
			viewModel.SearchText = "script";
			viewModel.GroupByFile = true;

			await viewModel.SaveStateAsync();

			root = await first.StopAsync();
		}

		Assert.IsTrue(File.Exists(Path.Combine(root, ".tide", "state", "problems.json")));

		await using StudioHarness second = await StartAsync(root);

		var restored = second.Services.GetRequiredService<ProblemsViewModel>();

		await WpfTestHost.WaitUntilAsync(() => restored.Scope == ProblemScope.OpenDocuments, "the choices come back");

		Assert.IsFalse(restored.ShowMessages);
		Assert.IsTrue(restored.ShowErrors);
		Assert.AreEqual("Build", restored.SourceFilter);
		Assert.AreEqual("script", restored.SearchText);
		Assert.IsTrue(restored.GroupByFile);
	});

	[TestMethod]
	public void ARowKnowsItsCodeItsColumnAndTheIconOfItsSeverity_AndTheTextSearchesTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		var service = studio.Services.GetRequiredService<ProblemsService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		service.SetProblems("Build", [new ScriptProblem(script, new(new(1, 4), new(1, 7)), DiagnosticSeverity.Warning, "undefined global", "Lua", "undefined-global")]);

		await WpfTestHost.WaitUntilAsync(() => viewModel.WarningCount == 1, "the row is listed");

		ProblemRow row = viewModel.Rows.Single();

		Assert.AreEqual("undefined-global", row.Code);
		Assert.AreEqual((2, 5), (row.Row, row.Column), "One-based line and column.");
		Assert.AreEqual(StudioIcon.Warning, row.Icon);

		viewModel.SearchText = "undefined-glo";

		Assert.AreEqual(1, viewModel.Rows.Count, "The text searches the code too.");

		viewModel.SearchText = "no such code";

		Assert.IsTrue(viewModel.IsEmpty);
	});

	[TestMethod]
	public void TheSelectedRow_IsSelectedAgain_WhenTheFiltersShowIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);
		var window = new Window { Content = new ProblemsView(viewModel), Width = 600, Height = 240, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			WpfTestHost.Flush();

			ProblemRow chosen = viewModel.Rows.Single(static row => row.Message == "warning in the script");

			viewModel.SelectedRow = chosen;
			viewModel.SearchText = "script";
			Assert.AreEqual(chosen, viewModel.SelectedRow);

			viewModel.SearchText = "include";
			Assert.IsNull(viewModel.SelectedRow, "The search hides the row.");

			viewModel.SearchText = string.Empty;
			viewModel.ShowWarnings = false;
			viewModel.ShowWarnings = true;
			WpfTestHost.Flush();
			Assert.AreEqual(chosen, viewModel.SelectedRow);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void ACountOfTheStatusBar_OpensTheListLimitedToThatKind() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);
		var bar = studio.Services.GetRequiredService<StatusBarService>();
		var panel = (StackPanel)bar.Segments.Single(static segment => segment.Id == "problems").Content;
		Button[] counts = [.. panel.Children.OfType<Button>()];
		bool shown = false;

		viewModel.ShowRequested += (_, _) => shown = true;
		viewModel.Scope = ProblemScope.CurrentDocument;

		Assert.AreEqual(2, counts.Length, "The errors and the warnings are two buttons.");
		Assert.AreEqual("2 errors", AutomationProperties.GetName(counts[0]));
		Assert.AreEqual("1 warnings", AutomationProperties.GetName(counts[1]));

		counts[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		Assert.IsTrue(shown, "The list is shown.");
		Assert.AreEqual(ProblemScope.EntireProject, viewModel.Scope, "The count is of the project, so the list is too.");
		Assert.IsFalse(viewModel.ShowErrors);
		Assert.IsTrue(viewModel.ShowWarnings);
		Assert.IsFalse(viewModel.ShowMessages);
		CollectionAssert.AreEqual(new[] { "warning in the script" }, Messages(viewModel));

		// The commands do the same, for the palette and the keys.
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ProblemsShowErrors))).Outcome);
		CollectionAssert.AreEqual(new[] { "error in the include", "error in the script" }, Messages(viewModel));
	});

	[TestMethod]
	public void TheRows_GroupByFile_WhenTheTogglesIsOn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);
		var view = new ProblemsView(viewModel);

		viewModel.GroupByFile = true;

		await WpfTestHost.WaitUntilAsync(() => CollectionViewSource.GetDefaultView(view.Grid.ItemsSource)?.Groups?.Count == 2, "the rows are grouped by file");

		viewModel.GroupByFile = false;

		await WpfTestHost.WaitUntilAsync(() => CollectionViewSource.GetDefaultView(view.Grid.ItemsSource)?.Groups is null or { Count: 0 }, "the groups are gone");
	});

	[TestMethod]
	public void ADoubleClick_OpensTheRowUnderIt_AndNothingOnTheHeaderOfAGroupOrBesideTheRows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ProblemsViewModel viewModel = await FillAsync(studio);
		var view = new ProblemsView(viewModel);
		var window = new Window { Content = view, Width = 900, Height = 600, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			WpfTestHost.Flush();
			viewModel.SelectedRow = viewModel.Rows[0];

			Assert.AreSame(viewModel.OpenCommand, RowDoubleClick.GetCommand(view.Grid));

			List<object?> opened = [];

			RowDoubleClick.SetCommand(view.Grid, new CommunityToolkit.Mvvm.Input.RelayCommand<object?>(opened.Add));

			foreach (bool isGrouped in new[] { false, true })
			{
				viewModel.GroupByFile = isGrouped;
				WpfTestHost.Flush();
				view.UpdateLayout();

				ResultGroupHeader[] headers = [.. Descendants<ResultGroupHeader>(view.Grid)];
				DataGridRow row = Descendants<DataGridRow>(view.Grid).Last();

				Assert.AreEqual(isGrouped, headers.Length > 0);
				opened.Clear();

				foreach (ResultGroupHeader header in headers)
					DoubleClick(view.Grid, Descendants<TextBlock>(header).First());

				DoubleClick(view.Grid, Descendants<ScrollViewer>(view.Grid).First());
				DoubleClick(view.Grid, Descendants<System.Windows.Controls.Primitives.DataGridColumnHeader>(view.Grid).First());
				Assert.AreEqual(0, opened.Count);

				DoubleClick(view.Grid, Descendants<TextBlock>(row).First());
				Assert.AreSame(row.Item, opened.Single());
			}
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	private static void DoubleClick(DataGrid grid, DependencyObject under)
		=> grid.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = under });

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
}
