using Nickelony.Toolkit.FileSearch;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Agent;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The search of the agent command <c>search.query</c> stops at its cap (phase 9 review 15; phase 10 part A review 8): the walk and the reading of the files end at the match after the 200th,
/// they do not run on through a large folder only to be thrown away.
/// </summary>
[TestClass]
public class FindInFilesCapTests
{
	private string _root = string.Empty;

	[TestInitialize]
	public void Initialize()
		=> _root = Path.Combine(Path.GetTempPath(), "find-cap-" + Guid.NewGuid().ToString("N"));

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	[TestMethod]
	public async Task TheSearch_StopsReadingFiles_OnceItHasOneMatchMoreThanTheCap()
	{
		const int Files = 3000;

		_ = Directory.CreateDirectory(_root);

		for (int i = 0; i < Files; i++)
			File.WriteAllText(Path.Combine(_root, $"File{i:D4}.txt"), "needle\r\n");

		int asked = 0;
		var query = new FileSearchQuery("needle") { MatchCase = true, PathComparison = LocalPathComparisonPolicy.CaseInsensitive };

		FindInFilesResult result = await AgentCommands.SearchAsync(_root, query, path =>
		{
			_ = Interlocked.Increment(ref asked);

			return (string?)null;
		}, CancellationToken.None);

		Assert.AreEqual(AgentCommands.MaxSearchResults, result.Matches.Count);
		Assert.IsTrue(result.HasMore);
		Assert.IsTrue(asked < Files / 2, $"The search listed {asked} of {Files} files: it ran on after the cap.");
	}

	[TestMethod]
	public async Task ACancellationByTheCaller_StillPropagates_AndTheCapIsNotMistakenForOne()
	{
		_ = Directory.CreateDirectory(_root);
		File.WriteAllText(Path.Combine(_root, "A.txt"), "needle\r\n");

		using var cancelled = new CancellationTokenSource();

		await cancelled.CancelAsync();

		try
		{
			_ = await AgentCommands.SearchAsync(_root, new FileSearchQuery("needle"), static _ => null, cancelled.Token);
		}
		catch (OperationCanceledException)
		{
			return;
		}

		Assert.Fail("The cancellation of the caller was swallowed.");
	}
}
