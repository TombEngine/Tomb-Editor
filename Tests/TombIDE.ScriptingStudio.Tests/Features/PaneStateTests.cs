using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Building;
using TombLib.Scripting.Catalogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The panes of the studio (plan phase 7): every pane says what it is for while it has nothing to show, and the lists stay virtualized with ten thousand rows.
/// </summary>
[TestClass]
public class PaneStateTests
{
	private const int Rows = 10000;

	private static IEnumerable<T> Descendants<T>(DependencyObject parent)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);

			if (child is T found)
				yield return found;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	// The texts that a person can read in a pane now: the visible text blocks of its view.
	private static string[] VisibleTexts(DependencyObject view)
		=> [.. Descendants<TextBlock>(view).Where(static block => block.IsVisible && block.Text.Length > 0).Select(static block => block.Text)];

	private static Window Show(UIElement view)
	{
		var window = new Window { Content = view, Width = 600, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();
		window.UpdateLayout();

		return window;
	}

	private static async Task<bool> WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 100 && !condition(); attempt++)
			await Task.Delay(50);

		return condition();
	}

	[TestMethod]
	public void EveryPane_SaysWhatItIsForWhileItHasNothingToShow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static _ => { },
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.TwoLuaBindings)));

		var localization = studio.Services.GetRequiredService<ILocalizationService>();
		var contributors = studio.Services.GetServices<IStudioPaneContributor>().ToDictionary(static contributor => contributor.PaneId);

		await studio.Services.GetRequiredService<ScriptCatalogViewModel>().LoadAsync();

		string[] expected =
		[
			StudioPaneIds.Explorer, "~TombIDE.Explorer.Empty",
			StudioPaneIds.Outline, "~TombIDE.Outline.Empty",
			StudioPaneIds.ScriptCatalog, "~TombIDE.ScriptCatalog.Empty",
			StudioPaneIds.Problems, "~TombIDE.Problems.Empty",
			StudioPaneIds.Output, "~TombIDE.Output.Empty",
			StudioPaneIds.FindInFiles, "~TombIDE.FindInFiles.Empty",
			StudioPaneIds.References, "~TombIDE.References.Empty"
		];

		CollectionAssert.AreEquivalent(StudioPaneIds.All.ToArray(), expected.Where(static (_, index) => index % 2 == 0).ToArray(), "Every pane of the studio is covered.");

		for (int i = 0; i < expected.Length; i += 2)
		{
			Window window = Show(contributors[expected[i]].CreateContent());

			try
			{
				// The references pane names the keys of its command in its text.
				string text = expected[i] == StudioPaneIds.References ? localization.Format(expected[i + 1], "Shift+F12") : localization[expected[i + 1]];

				// The explorer shows its empty state once the folder was read.
				Assert.IsTrue(await WaitAsync(() => VisibleTexts(window).Contains(text)), $"The pane {expected[i]} shows '{text}'; it shows: {string.Join(" | ", VisibleTexts(window))}");
			}
			finally
			{
				window.Content = null;
				window.Close();
			}
		}
	});

	[TestMethod]
	public void TheEmptyStateGoesAway_WhenThePaneHasSomethingToShow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var localization = studio.Services.GetRequiredService<ILocalizationService>();
		var output = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		Window window = Show(output);

		try
		{
			string empty = localization["~TombIDE.Output.Empty"];

			CollectionAssert.Contains(VisibleTexts(window), empty);

			studio.Services.GetRequiredService<OutputService>().Append("Compiling...");
			window.UpdateLayout();

			CollectionAssert.DoesNotContain(VisibleTexts(window), empty);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheExplorerSaysNoFileMatches_WhenTheFilterHidesEverything() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var localization = studio.Services.GetRequiredService<ILocalizationService>();
		var contributor = studio.Services.GetServices<IStudioPaneContributor>().Single(static candidate => candidate.PaneId == StudioPaneIds.Explorer);
		Window window = Show(contributor.CreateContent());

		try
		{
			TextBox filter = Descendants<TextBox>(window).First();

			filter.Text = "zzz-no-such-file";

			Assert.IsTrue(await WaitAsync(() => VisibleTexts(window).Contains(localization["~TombIDE.Explorer.NoMatch"])), string.Join(" | ", VisibleTexts(window)));
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TenThousandLines_OfTheOutput_LayOutOnlyTheLinesInView() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		Window window = Show(view);

		try
		{
			var clock = Stopwatch.StartNew();

			for (int i = 0; i < Rows; i++)
				output.Append("line " + i, i % 7 == 0 ? DiagnosticSeverity.Error : DiagnosticSeverity.Information);

			window.UpdateLayout();
			clock.Stop();

			view.Editor.TextArea.TextView.EnsureVisualLines();

			Assert.AreEqual(Rows, output.Lines.Count);
			Assert.AreEqual(Rows, view.Editor.Document.LineCount);
			Assert.IsTrue(view.Editor.TextArea.TextView.VisualLines.Count < 200, "Only the lines in view are laid out: " + view.Editor.TextArea.TextView.VisualLines.Count);
			Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(30), "Ten thousand lines took " + clock.Elapsed);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TenThousandProblems_RealizeOnlyTheRowsInView() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var service = studio.Services.GetRequiredService<ProblemsService>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		var view = new ProblemsView(viewModel);
		Window window = Show(view);

		try
		{
			string file = Path.Combine(studio.ScriptFolder, "Script.txt");
			ScriptProblem[] problems = [.. Enumerable.Range(0, Rows).Select(i => new ScriptProblem(file, new TextPositionRange(new TextPosition(i, 0), new TextPosition(i, 3)), DiagnosticSeverity.Warning, "Problem " + i, "Test"))];
			var clock = Stopwatch.StartNew();

			viewModel.Scope = ProblemScope.EntireProject;
			service.SetProblems("Test", problems);

			Assert.IsTrue(await WaitAsync(() => viewModel.Rows.Count >= Rows), "The list has the problems: " + viewModel.Rows.Count);

			window.UpdateLayout();
			clock.Stop();

			int realized = Descendants<DataGridRow>(view).Count();

			Assert.IsTrue(realized is > 0 and < 200, "Only the rows in view have a container: " + realized);
			Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(30), "Ten thousand problems took " + clock.Elapsed);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TenThousandRows_OfAScriptCatalogCategory_RealizeOnlyTheRowsInView() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => Directory.CreateDirectory(Path.Combine(studio.Root, "Engine")),
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua)));

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		var big = new TombLib.Scripting.Catalogs.ScriptCatalog(
			"big",
			"Big",
			[new ScriptCatalogColumn("name", "Name", ScriptCatalogColumnKind.Identity, 0), new ScriptCatalogColumn("value", "Value", ScriptCatalogColumnKind.Number, 1)],
			"name",
			false,
			[.. Enumerable.Range(0, Rows).Select(static i => new ScriptCatalogRow(["ITEM_" + i, i.ToString(System.Globalization.CultureInfo.InvariantCulture)]))]);

		var category = new CatalogCategory(big, [.. big.Rows.Select(static row => new CatalogRowItem(row, string.Join('\u0001', row.Values).ToLowerInvariant(), row.Values[0], [row.Values[0].ToLowerInvariant(), row.Values[1].PadLeft(20, '0')]))]);

		var view = new ScriptCatalogView(catalog);
		Window window = Show(view);

		try
		{
			var clock = Stopwatch.StartNew();

			catalog.Categories.Add(category);
			catalog.SelectedCategory = category;
			window.UpdateLayout();
			clock.Stop();

			int realized = Descendants<DataGridRow>(view).Count();

			Assert.AreEqual(Rows, catalog.Rows.Count);
			Assert.IsTrue(realized is > 0 and < 200, "Only the rows in view have a container: " + realized);
			Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(30), "Ten thousand rows took " + clock.Elapsed);

			// The search narrows the ten thousand rows at once.
			catalog.SearchText = "item 99";
			catalog.ApplySearch();

			Assert.IsTrue(catalog.Rows.Count is > 0 and < Rows);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TenThousandResults_OfFindInFiles_AreListedWithoutBuildingARowForEach() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var viewModel = studio.Services.GetRequiredService<FindInFilesViewModel>();

		// The results tree is the shared one: ten thousand matches in one file are ten thousand rows below one root.
		string file = Path.Combine(studio.ScriptFolder, "Big.txt");

		File.WriteAllText(file, string.Concat(Enumerable.Repeat("needle line\r\n", Rows)));

		viewModel.FindText = "needle";

		var view = new FindInFilesView(viewModel);
		Window window = Show(view);

		try
		{
			var clock = Stopwatch.StartNew();

			await viewModel.FindAsync();

			Assert.IsTrue(await WaitAsync(() => viewModel.Results.Roots.Count > 0 && viewModel.Results.Roots[0].Children.Count >= Rows), "The results are listed.");

			window.UpdateLayout();
			clock.Stop();

			Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(60), "Ten thousand results took " + clock.Elapsed);
			Assert.IsTrue(Descendants<UIElement>(view).Count() < 2000, "The tree list control builds the rows in view only, not ten thousand elements.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});
}
