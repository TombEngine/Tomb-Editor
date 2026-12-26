using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The options of the documents slice refuse a value that would stop the start of the studio.
/// </summary>
[TestClass]
public class StudioDocumentOptionsTests
{
	[TestMethod]
	public void TheRootRetry_DefaultsToFiveSeconds_AndTakesAPositiveValue()
	{
		Assert.AreEqual(TimeSpan.FromSeconds(5.0), StudioDocumentOptions.Default.WatchRootRetry);
		Assert.AreEqual(TimeSpan.FromMilliseconds(200), (StudioDocumentOptions.Default with { WatchRootRetry = TimeSpan.FromMilliseconds(200) }).WatchRootRetry);
	}

	[TestMethod]
	[DataRow(0)]
	[DataRow(-1)]
	public void AZeroOrNegativeRootRetry_IsRefusedByTheOptions_NotByTheStartOfTheStudio(int milliseconds)
		=> _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => StudioDocumentOptions.Default with { WatchRootRetry = TimeSpan.FromMilliseconds(milliseconds) });

	[TestMethod]
	[DataRow(0)]
	[DataRow(-1)]
	public void AZeroOrNegativeAutosaveDelayOrDebounce_IsRefused(int milliseconds)
	{
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => StudioDocumentOptions.Default with { AutosaveDelay = TimeSpan.FromMilliseconds(milliseconds) });
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => StudioDocumentOptions.Default with { WatchDebounce = TimeSpan.FromMilliseconds(milliseconds) });
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => new StudioDocumentOptions("drafts", TimeSpan.Zero, TimeSpan.FromMilliseconds(milliseconds), TimeSpan.FromSeconds(1.0)));
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => new StudioDocumentOptions("drafts", TimeSpan.Zero, TimeSpan.FromSeconds(1.0), TimeSpan.FromMilliseconds(milliseconds)));
	}

	[TestMethod]
	public void ANegativeDraftDelayIsRefused_AndZeroIsTaken()
	{
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => StudioDocumentOptions.Default with { DraftDelay = TimeSpan.FromMilliseconds(-1) });
		_ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => new StudioDocumentOptions("drafts", TimeSpan.FromMilliseconds(-1), TimeSpan.FromSeconds(1.0), TimeSpan.FromSeconds(1.0)));

		Assert.AreEqual(TimeSpan.Zero, (StudioDocumentOptions.Default with { DraftDelay = TimeSpan.Zero }).DraftDelay);
	}

	[TestMethod]
	public void TheDefaultsAreTheValuesOfTheApplication()
	{
		Assert.AreEqual(TimeSpan.FromMilliseconds(500), StudioDocumentOptions.Default.DraftDelay);
		Assert.AreEqual(TimeSpan.FromSeconds(2.0), StudioDocumentOptions.Default.AutosaveDelay);
		Assert.AreEqual(TimeSpan.FromMilliseconds(250), StudioDocumentOptions.Default.WatchDebounce);
	}
}
