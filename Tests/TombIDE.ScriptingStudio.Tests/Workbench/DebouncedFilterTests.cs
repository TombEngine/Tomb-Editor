using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The filter boxes of the Explorer and the Outline wait for the end of the typing (phase 10 part A review 10): a filter over 5,000 rows takes about half a second, and one per key made
/// that stall as many times as the user typed letters.
/// </summary>
[TestClass]
public class DebouncedFilterTests
{
	[TestMethod]
	public void FiveKeysInARow_ApplyTheFilterOnce_AfterTheTypingStopped() => WpfTestHost.RunAsync(async () =>
	{
		var applied = new List<string>();
		var filter = new DebouncedFilter(applied.Add, TimeSpan.FromMilliseconds(150));

		foreach (string text in new[] { "n", "ne", "nee", "need", "needl" })
		{
			filter.Change(text);

			await Task.Delay(30);
		}

		Assert.AreEqual(0, applied.Count, "No filter ran while the keys came in.");

		await WpfTestHost.WaitUntilAsync(() => applied.Count > 0, "the filter is applied after the pause");
		await Task.Delay(300);

		CollectionAssert.AreEqual(new[] { "needl" }, applied, "One filter ran, with the last text.");
	});

	[TestMethod]
	public void ClearingTheBox_ShowsEveryRowAtOnce_AndDropsWhatWasWaiting() => WpfTestHost.RunAsync(async () =>
	{
		var applied = new List<string>();
		var filter = new DebouncedFilter(applied.Add, TimeSpan.FromMilliseconds(150));

		filter.Change("a");
		filter.Change(string.Empty);

		CollectionAssert.AreEqual(new[] { string.Empty }, applied, "The clear runs at once.");

		await Task.Delay(400);

		CollectionAssert.AreEqual(new[] { string.Empty }, applied, "The text that was waiting never runs after the clear.");
	});

	[TestMethod]
	public void TheDefaultDelay_IsAboutTwoHundredMilliseconds()
		=> Assert.AreEqual(TimeSpan.FromMilliseconds(200), DebouncedFilter.DefaultDelay);
}
