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
	private static Task<StudioHarness> StartAsync(int files)
		=> StudioHarness.StartAsync(seed: studio =>
		{
			string folder = Path.Combine(studio.ScriptFolder, "Many");

			_ = Directory.CreateDirectory(folder);

			for (int i = 0; i < files; i++)
				File.WriteAllText(Path.Combine(folder, $"File{i:D4}.txt"), "a needle here\r\nand another needle\r\n");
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
}
