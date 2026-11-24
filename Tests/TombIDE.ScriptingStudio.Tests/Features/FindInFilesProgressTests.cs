using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The list of Find in Files while a search runs (plan phase 10, performance pass; phase 10 part A review 8 and 9): the tree list has no change that adds roots, so every show reloads all
/// rows. The number of reloads is what the UI thread pays for, so it is counted: a search that finds many files shows once at its end (or a few times for a long one), and a short
/// interval backs off instead of reloading every few milliseconds. This is the part of Find in Files that the feedback 1 branch may change; recheck after that merge.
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

	[TestMethod]
	public void ASearchOfManyFiles_ShowsItsListOnceAtTheEnd_NotForEveryBatchOfFiles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(800);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";

		int before = search.Results.RootsSetCount;

		await search.FindAsync();

		Assert.AreEqual(800, search.Results.Roots.Count);
		Assert.IsTrue(search.Results.RootsSetCount - before <= 3, $"The list was reloaded {search.Results.RootsSetCount - before} times for one search of 800 files: every batch of 25 files would be 32.");
		CollectionAssert.AreEqual(search.Results.Roots.Select(static root => root.Label).Order(StringComparer.OrdinalIgnoreCase).ToArray(), search.Results.Roots.Select(static root => root.Label).ToArray(), "The list is in the order of the paths at the end.");
	});

	[TestMethod]
	public void AShortInterval_BacksOff_SoTheReloadsGrowWithTheLogarithmOfTheTime() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(3000);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ProgressInterval = TimeSpan.FromMilliseconds(1);

		int before = search.Results.RootsSetCount;

		await search.FindAsync();

		int reloads = search.Results.RootsSetCount - before;

		Assert.AreEqual(3000, search.Results.Roots.Count);
		Assert.IsTrue(reloads <= 16, $"The list was reloaded {reloads} times; with a constant 1 ms interval every batch of 25 files (120 of them) would show.");
	});
}
