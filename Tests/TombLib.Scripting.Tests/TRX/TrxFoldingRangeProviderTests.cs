using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.TRX.Folding;

namespace TombLib.Scripting.Tests.TRX;

[TestClass]
public class TrxFoldingRangeProviderTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\gameflow.json5");

	private static async Task<(int Start, int End)[]> GetRangesAsync(string text)
	{
		IReadOnlyList<FoldingRange>? ranges = await new TrxFoldingRangeProvider().GetFoldingRangesAsync(new FoldingRangeRequest(s_uri, text));

		return [.. ranges!.Select(range => (range.StartLine, range.EndLine)).OrderBy(range => range.StartLine)];
	}

	[TestMethod]
	public async Task NestedObjectsAndArrays_FoldUpToTheLineBeforeTheirCloser()
	{
		const string text =
			"{\n"
			+ "\t\"levels\": [\n"
			+ "\t\t{\n"
			+ "\t\t\t\"title\": \"Caves\",\n"
			+ "\t\t\t\"music\": 3\n"
			+ "\t\t}\n"
			+ "\t]\n"
			+ "}\n";

		CollectionAssert.AreEqual(new[] { (0, 6), (1, 5), (2, 4) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task SingleLineObject_IsNotFolded()
		=> Assert.AreEqual(0, (await GetRangesAsync("{ \"a\": { \"b\": [1, 2] } }")).Length);

	[TestMethod]
	public async Task CloserAfterContent_FoldsThroughItsOwnLine()
	{
		const string text = "{\n\t\"a\": [1,\n\t\t2]\n}";

		CollectionAssert.AreEqual(new[] { (0, 2), (1, 2) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task BracketsInStringsAndComments_AreIgnored()
	{
		const string text =
			"{\n"
			+ "\t\"text\": \"a { b [ c\",\n"
			+ "\t'single': 'x } y',\n"
			+ "\t// a { in a line comment\n"
			+ "\t/* a [\n"
			+ "\t   in a block comment */\n"
			+ "\t\"n\": 1\n"
			+ "}\n";

		CollectionAssert.AreEqual(new[] { (0, 6) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task UnmatchedOpener_FoldsNothingWhileTheFinishedPartsStillFold()
	{
		const string text = "{\n\t\"a\": {\n\t\t\"b\": 1\n\t},\n\t\"c\": [\n\t\t1,\n";

		CollectionAssert.AreEqual(new[] { (1, 2) }, await GetRangesAsync(text));
	}

	[TestMethod]
	public async Task EmptyDocument_HasNoFolds()
		=> Assert.AreEqual(0, (await GetRangesAsync(string.Empty)).Length);

	[TestMethod]
	public async Task IndentationAlone_DoesNotFold()
		=> Assert.AreEqual(0, (await GetRangesAsync("a\n\tb\n\tc\nd\n")).Length);
}
