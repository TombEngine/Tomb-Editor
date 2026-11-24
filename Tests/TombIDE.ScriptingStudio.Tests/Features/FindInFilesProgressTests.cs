using Microsoft.Extensions.DependencyInjection;
using System.Collections.Specialized;
using System.IO;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The list of Find in Files while a search runs (plan phase 10, performance pass; phase 10 part A review 8 and 9): a show replaces the roots of the list, which resets all its rows. The
/// number of resets is what the UI thread pays for, so it is counted on the rows of the list: a search that finds many files shows once at its end (or a few times for a long one), and a
/// short interval backs off instead of resetting every few milliseconds. The list is the ResultListModel of the feedback 1 branch, so the resets are counted on its rows.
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
		Assert.IsTrue(resets() <= 3, $"The list was reloaded {resets()} times for one search of 800 files: every batch of 25 files would be 32.");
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
		Assert.IsTrue(reloads <= 16, $"The list was reloaded {reloads} times; with a constant 1 ms interval every batch of 25 files (120 of them) would show.");
	});
}
