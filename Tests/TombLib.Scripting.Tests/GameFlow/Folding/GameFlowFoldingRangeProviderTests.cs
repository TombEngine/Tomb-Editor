using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.GameFlowScript.Folding;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.Tests.GameFlow.Folding;

[TestClass]
public class GameFlowFoldingRangeProviderTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");

	private static async Task<(int Start, int End)[]> GetRangesAsync(string text)
	{
		var provider = new GameFlowFoldingRangeProvider(new GameFlowScriptLineService());
		IReadOnlyList<FoldingRange>? ranges = await provider.GetFoldingRangesAsync(new FoldingRangeRequest(s_uri, text));

		return [.. ranges!.Select(range => (range.StartLine, range.EndLine))];
	}

	[TestMethod]
	public async Task BlockSections_FoldFromTheirHeaderToTheLineBeforeEnd()
	{
		const string text =
			"OPTIONS:\r\n"
			+ "\tCYPHER_CODE: 5\r\n"
			+ "\tSELECT_ANY_LEVEL:\r\n"
			+ "END:\r\n"
			+ "\r\n"
			+ "LEVEL: Caves\r\n"
			+ "\tGAME: data/c.tr2\r\n"
			+ "\tTRACK: 4\r\n"
			+ "END:\r\n";

		CollectionAssert.AreEqual(new[] { (0, 2), (5, 7) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task EmptySections_AreNotFolded()
		=> Assert.AreEqual(0, (await GetRangesAsync("FRONTEND:\r\nEND:\r\nTITLE:\r\nEND:\r\n")).Length);

	[TestMethod]
	public async Task OneLineBody_FoldsThatLine()
		=> CollectionAssert.AreEqual(new[] { (0, 1) }, await GetRangesAsync("TITLE:\r\n\tTRACK: 5\r\nEND:\r\n"));

	[TestMethod]
	public async Task SectionWithoutEnd_FoldsNothingButFinishedSectionsStillFold()
	{
		const string text = "OPTIONS:\r\n\tA: 1\r\n\tB: 2\r\nEND:\r\nLEVEL: Caves\r\n\tGAME: x\r\n\tTRACK: 1\r\n";

		CollectionAssert.AreEqual(new[] { (0, 2) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task StringSections_AreNotBlocks()
		=> Assert.AreEqual(0, (await GetRangesAsync("GAME_STRINGS:\r\n\tFirst\r\n\tSecond\r\n\tThird\r\n")).Length);

	[TestMethod]
	public async Task EmptyDocument_HasNoFolds()
		=> Assert.AreEqual(0, (await GetRangesAsync(string.Empty)).Length);
}
