using Microsoft.Extensions.DependencyInjection;
using System.Collections.Specialized;
using System.IO;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The list of Find in Files while a search runs (plan phase 10, performance pass; phase 10 part A review 8 and 9; owner feedback merge): the first show of a search replaces the list and
/// every later show appends the rows of the new files (ResultListModel.AppendRoots), so no show resets the rows that are in view. A reset costs every row, so the resets are counted on the
/// rows of the list: a search of many files resets them once at most for the first show and once for the sort at its end, and a short interval still backs off instead of showing every batch.
/// </summary>
[TestClass]
public class FindInFilesProgressTests
{
	// The files are in a folder; with outOfOrder a file lies beside the folder whose path sorts after every file of the folder, and the walk reaches the files of the folder
	// that holds it before the files of the folders below it, so the files arrive out of path order and the sort at the end of the search has work.
	private static Task<StudioHarness> StartAsync(int files, bool outOfOrder = false)
		=> StudioHarness.StartAsync(seed: studio =>
		{
			string folder = Path.Combine(studio.ScriptFolder, "Many");

			_ = Directory.CreateDirectory(folder);

			for (int i = 0; i < files; i++)
				File.WriteAllText(Path.Combine(folder, $"File{i:D4}.txt"), "a needle here\r\nand another needle\r\n");

			if (outOfOrder)
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Zlast.txt"), "the last needle by path\r\n");
		});

	// Counts the resets of the rows of the list: each one rebuilds every row that the view shows.
	private static Func<int> CountResets(FindInFilesViewModel search)
	{
		int resets = 0;

		search.Results.Rows.CollectionChanged += (_, e) =>
		{
			if (e.Action == NotifyCollectionChangedAction.Reset)
				resets++;
		};

		return () => resets;
	}

	[TestMethod]
	public void ASearchOfManyFiles_ShowsItsListOnceAtTheEnd_NotForEveryBatchOfFiles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(800);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";

		Func<int> resets = CountResets(search);

		await search.FindAsync();

		Assert.AreEqual(800, search.Results.Roots.Count);
		Assert.IsTrue(resets() <= 2, $"The list was reloaded {resets()} times for one search of 800 files: every batch of 25 files would be 32.");
		CollectionAssert.AreEqual(search.Results.Roots.Select(static root => root.Label).Order(StringComparer.OrdinalIgnoreCase).ToArray(), search.Results.Roots.Select(static root => root.Label).ToArray(), "The list is in the order of the paths at the end.");
	});

	[TestMethod]
	public void AShortInterval_BacksOff_SoTheReloadsGrowWithTheLogarithmOfTheTime() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(3000);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		Func<int> resets = CountResets(search);

		await search.FindAsync();

		int reloads = resets();

		Assert.AreEqual(3000, search.Results.Roots.Count);
		Assert.IsTrue(reloads <= 2, $"The list was reloaded {reloads} times; with a constant 1 ms interval every batch of 25 files (120 of them) would show, and a show that reset the rows would reset 120 times.");
	});

	[TestMethod]
	public void TheFilesThatArriveLater_AreAppendedBehindTheRowsInView_WithoutReplacingThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(1500);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		ResultRow? firstRow = null;
		int appended = 0;
		int shownAtFirstAppend = 0;

		search.Results.Rows.CollectionChanged += (_, e) =>
		{
			if (e.Action == NotifyCollectionChangedAction.Add)
			{
				appended++;

				if (appended == 1)
					shownAtFirstAppend = search.Results.GroupCount;
			}
			else if (e.Action == NotifyCollectionChangedAction.Reset && search.Results.Rows.Count > 0)
			{
				firstRow ??= search.Results.Rows[0];
			}
		};

		await search.FindAsync();

		Assert.AreEqual(1500, search.Results.GroupCount);
		Assert.IsTrue(appended > 0, "The files that arrived after the first show were appended row by row.");
		Assert.IsTrue(shownAtFirstAppend < 1500, "The first append came before the end of the search.");
		Assert.AreSame(firstRow, search.Results.Rows[0], "The first row of the first show is still the first row at the end: no later show replaced it.");
		Assert.AreEqual(1500 * 3, search.Results.Rows.Count, "A header and two matches for each file.");
	});

	[TestMethod]
	public void FilesThatArriveOutOfPathOrder_AreSortedByPathAtTheEnd_WithOneResetForTheSort() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(1500, outOfOrder: true);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		Func<int> resets = CountResets(search);

		await search.FindAsync();

		string[] paths = [.. search.Results.Roots.Select(static root => root.Tooltip!)];

		Assert.AreEqual(1501, paths.Length);
		CollectionAssert.AreEqual(paths.Order(StringComparer.OrdinalIgnoreCase).ToArray(), paths, "The list is in the order of the paths at the end, whatever the order of arrival.");
		StringAssert.EndsWith(paths[^1], "Zlast.txt", "The file that arrived first is last by path.");
		Assert.IsTrue(resets() <= 2, $"The list was reset {resets()} times: once for the first show and once for the sort at the end.");
	});

	[TestMethod]
	public void AResultThatTheUserDismissedWhileTheSearchRuns_StaysDismissed_ThroughTheSortAtTheEnd() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(1500, outOfOrder: true);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		int shows = 0;
		string? dismissed = null;

		search.ListShown += (_, _) =>
		{
			shows++;

			// The second show appended the first files behind the ones that the first show put in; the user removes the file at the head of the list while the search goes on.
			if (shows == 2)
			{
				dismissed = search.Results.Rows[0].Key;
				search.Results.Select(search.Results.Rows[0]);
				search.Results.Dismiss();
			}
		};

		await search.FindAsync();

		Assert.IsTrue(shows >= 3, $"The search showed its list {shows} times: the file was dismissed before the show at its end.");
		Assert.IsNotNull(dismissed);
		Assert.IsNull(search.Results.Find(dismissed), "The file stays out of the list through the sort at the end.");
		Assert.AreEqual(1500, search.Results.GroupCount, "The 1501 files without the dismissed one.");
	});

	[TestMethod]
	public void TheWalkOfF4_StaysValid_WhileTheRowsOfARunningSearchAreAppended() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(1500, outOfOrder: true);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
		var navigator = studio.Services.GetRequiredService<ResultNavigator>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		int shows = 0;
		int walked = 0;
		bool takenWhileSearching = true;
		bool onlyKnownRows = true;

		search.ListShown += (_, _) =>
		{
			shows++;

			// Every show but the last happens while the search runs: F4 takes the key and walks what has arrived, and the rows of the next show join the list behind it.
			if (shows >= 2 && walked < 40)
			{
				takenWhileSearching &= navigator.TakesTheResultKeys;

				for (int i = 0; i < 5; i++)
				{
					navigator.Next();
					walked++;

					onlyKnownRows &= search.Results.SelectedRow is { } selected && search.Results.Rows.Contains(selected);
				}
			}
		};

		await search.FindAsync();

		Assert.IsTrue(shows >= 3, $"The search showed its list {shows} times: the walk did not run before the show at its end.");
		Assert.IsTrue(walked > 0);
		Assert.IsTrue(takenWhileSearching, "While the search runs, the rows that arrived are walked by F4.");
		Assert.IsTrue(onlyKnownRows, "Every step of the walk selected a row of the list as it was then.");

		navigator.Next();

		Assert.IsNotNull(search.Results.SelectedRow, "The walk goes on after the sort at the end.");
		Assert.IsTrue(search.Results.Rows.Contains(search.Results.SelectedRow));
	});
}
