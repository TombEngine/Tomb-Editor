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
}
