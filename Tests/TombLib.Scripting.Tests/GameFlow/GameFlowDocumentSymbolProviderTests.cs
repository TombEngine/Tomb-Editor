using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.Tests;

[TestClass]
public sealed class GameFlowDocumentSymbolProviderTests
{
	private const string Script = "// start\r\nOPTIONS:\r\n  GAME: TR3\r\nEND:\r\n\r\nLEVEL: Jungle // the first\r\n  FILE: DATA\\JUNGLE\r\nEND:\r\nLEVEL: Caves\r\n  FILE: DATA\\CAVES\r\nEND:\r\n";

	// The provider answers the whole outline; a caller that narrows it by name applies the filter of the library.
	private static async Task<IReadOnlyList<DocumentSymbol>> GetAsync(string text, string filter = "")
		=> DocumentSymbolFilter.FilterByName(
			await new GameFlowDocumentSymbolProvider(new GameFlowScriptLineService()).GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.FromLocalPath(@"C:\Script\Script.txt"), text)) ?? [],
			filter);

	[TestMethod]
	public async Task TheBlocks_AreListedWithTheirRange_AndALevelIsNamedByItsText()
	{
		IReadOnlyList<DocumentSymbol> symbols = await GetAsync(Script);

		CollectionAssert.AreEqual(new[] { "OPTIONS", "Jungle", "Caves" }, symbols.Select(static symbol => symbol.Name).ToArray());
		Assert.AreEqual(DocumentSymbolKind.Section, symbols[0].Kind);
		Assert.AreEqual(DocumentSymbolKind.Module, symbols[1].Kind);

		string jungle = Script.Substring(symbols[1].Range!.Value.Offset, symbols[1].Range!.Value.Length);

		Assert.IsTrue(jungle.StartsWith("LEVEL: Jungle", StringComparison.Ordinal));
		Assert.IsTrue(jungle.EndsWith("END:", StringComparison.Ordinal), "The range runs to the END: line, which a sticky header stays above.");
		Assert.IsFalse(jungle.Contains("Caves", StringComparison.Ordinal));
		Assert.AreEqual("LEVEL: Jungle // the first", Script.Substring(symbols[1].SelectionRange!.Value.Offset, symbols[1].SelectionRange!.Value.Length));
	}

	[TestMethod]
	public async Task ABlockWithoutEnd_RunsToTheNextBlockOrTheEndOfTheText()
	{
		const string Typing = "LEVEL: One\r\n  FILE: A\r\nLEVEL: Two\r\n  FILE: B\r\n";

		IReadOnlyList<DocumentSymbol> symbols = await GetAsync(Typing);

		Assert.AreEqual(2, symbols.Count);
		Assert.AreEqual(Typing.IndexOf("LEVEL: Two", StringComparison.Ordinal), symbols[0].Range!.Value.EndOffset);
		Assert.AreEqual(Typing.Length, symbols[1].Range!.Value.EndOffset);
	}

	[TestMethod]
	public async Task TheFilter_KeepsTheSymbolsWhoseNameContainsIt()
	{
		IReadOnlyList<DocumentSymbol> symbols = await GetAsync(Script, "cav");

		Assert.AreEqual("Caves", symbols.Single().Name);
	}

	[TestMethod]
	public async Task ATextWithoutBlocks_HasNoSymbols()
		=> Assert.AreEqual(0, (await GetAsync("// nothing here\r\n")).Count);
}
