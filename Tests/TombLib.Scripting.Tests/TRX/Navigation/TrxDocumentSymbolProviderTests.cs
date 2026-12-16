using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.TRX.Navigation;

namespace TombLib.Scripting.Tests.TRX.Navigation;

[TestClass]
public sealed class TrxDocumentSymbolProviderTests
{
	private const string Script =
		"{\n"
		+ "    \"engine\": 1,\n"
		+ "    \"levels\": [\n"
		+ "        // Level 1: Caves\n"
		+ "        {\n"
		+ "            \"path\": \"caves.phd\",\n"
		+ "        },\n"
		+ "        {\n"
		+ "            \"title\": \"Temple\",\n"
		+ "            \"path\": \"data/temple.phd\",\n"
		+ "        },\n"
		+ "        {\n"
		+ "            \"path\": \"data/last.phd\",\n"
		+ "        },\n"
		+ "        { \"type\": \"dummy\" },\n"
		+ "    ],\n"
		+ "}\n";

	// The provider answers every level; a caller that narrows the outline by name applies the filter of the library.
	private static async Task<IReadOnlyList<DocumentSymbol>> GetAsync(string text, string filter = "")
		=> DocumentSymbolFilter.FilterByName(
			await new TrxDocumentSymbolProvider().GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.FromLocalPath(@"C:\Project\gameflow.json5"), text)) ?? [],
			filter);

	[TestMethod]
	public async Task EveryLevelObject_IsASymbol_NamedByItsTitle_ItsComment_OrItsPath()
	{
		IReadOnlyList<DocumentSymbol> symbols = await GetAsync(Script);

		CollectionAssert.AreEqual(new[] { "Caves", "Temple", "last", "Level 4" }, symbols.Select(static symbol => symbol.Name).ToArray());
		Assert.IsTrue(symbols.All(static symbol => symbol.Kind == DocumentSymbolKind.Module));
	}

	[TestMethod]
	public async Task TheRange_CoversTheObject_AndStartsAtTheCommentThatNamesIt()
	{
		IReadOnlyList<DocumentSymbol> symbols = await GetAsync(Script);

		string caves = Script.Substring(symbols[0].Range!.Value.Offset, symbols[0].Range!.Value.Length);

		Assert.IsTrue(caves.TrimStart().StartsWith("// Level 1: Caves", StringComparison.Ordinal));
		Assert.IsTrue(caves.EndsWith("}", StringComparison.Ordinal));
		Assert.AreEqual("Caves", Script.Substring(symbols[0].SelectionRange!.Value.Offset, symbols[0].SelectionRange!.Value.Length).Trim().Replace("// Level 1: ", string.Empty, StringComparison.Ordinal));

		string temple = Script.Substring(symbols[1].Range!.Value.Offset, symbols[1].Range!.Value.Length);

		Assert.IsTrue(temple.StartsWith("{", StringComparison.Ordinal), "A level without a comment starts at its brace.");
		Assert.IsFalse(temple.Contains("last.phd", StringComparison.Ordinal), "A range ends with its own object.");
	}

	[TestMethod]
	public async Task TheFilter_KeepsTheLevelsWhoseNameContainsIt()
		=> Assert.AreEqual("Temple", (await GetAsync(Script, "temp")).Single().Name);

	[TestMethod]
	[DataRow("")]
	[DataRow("not json")]
	[DataRow("{ \"levels\": [ { \"path\": \"a\" ")]
	[DataRow("{ \"engine\": 1 }")]
	public async Task AFileWithoutAnUnambiguousLevelsArray_HasNoSymbols(string text)
		=> Assert.AreEqual(0, (await GetAsync(text)).Count);
}
