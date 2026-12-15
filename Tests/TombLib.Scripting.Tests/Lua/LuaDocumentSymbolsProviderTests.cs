using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Lua.ContentNodes;

namespace TombLib.Scripting.Tests;

[TestClass]
public sealed class LuaDocumentSymbolsProviderTests
{
	private const string FilePath = @"C:\Scripts\test.lua";

	[TestMethod]
	public void GetSymbols_RequestsSymbolsForTheBoundDocument()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse =
			[
				new DocumentSymbol("value", DocumentSymbolKind.Variable)
			]
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		IReadOnlyList<DocumentSymbol> symbols = provider.GetDocumentSymbolsAsync(
			new DocumentSymbolRequest(DocumentUri.Untitled("test"), "local value = 1")).GetAwaiter().GetResult()!;

		Assert.AreEqual(1, intelliSenseProvider.SymbolRequests.Count);
		Assert.AreEqual(DocumentUri.FromLocalPath(FilePath), intelliSenseProvider.SymbolRequests[0].DocumentUri);
		Assert.AreEqual("local value = 1", intelliSenseProvider.SymbolRequests[0].Content);

		Assert.AreEqual(1, symbols.Count);
		Assert.AreEqual("value", symbols[0].Name);
		Assert.AreEqual(DocumentSymbolKind.Variable, symbols[0].Kind);
	}

	[TestMethod]
	public void GetSymbols_EmptyFilter_ReturnsTheWholeTree()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = CreateTree()
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		IReadOnlyList<DocumentSymbol> symbols = provider.GetDocumentSymbolsAsync(
			new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult()!;

		Assert.AreEqual(2, symbols.Count);
		Assert.AreEqual("engine", symbols[0].Name);
		Assert.AreEqual(2, symbols[0].Children.Count);
		Assert.AreEqual("value", symbols[1].Name);
	}

	[TestMethod]
	public void GetSymbols_Filter_KeepsMatchesAndTheirAncestors()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = CreateTree()
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		IReadOnlyList<DocumentSymbol> symbols = DocumentSymbolFilter.FilterByName(
			provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult()!,
			"SPA");

		// The matching child keeps its ancestor chain visible; non-matching siblings and unrooted
		// symbols are omitted.
		Assert.AreEqual(1, symbols.Count);
		Assert.AreEqual("engine", symbols[0].Name);
		Assert.AreEqual(1, symbols[0].Children.Count);
		Assert.AreEqual("spawn", symbols[0].Children[0].Name);
	}

	[TestMethod]
	public void GetSymbols_FilterMatchingAncestor_OmitsNonMatchingChildren()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = CreateTree()
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		IReadOnlyList<DocumentSymbol> symbols = DocumentSymbolFilter.FilterByName(
			provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult()!,
			"engine");

		Assert.AreEqual(1, symbols.Count);
		Assert.AreEqual("engine", symbols[0].Name);
		Assert.AreEqual(0, symbols[0].Children.Count);
	}

	[TestMethod]
	public void GetSymbols_FailedRequest_IsNoAnswer_SoTheOutlineKeepsWhatItShows()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = CreateTree()
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		IReadOnlyList<DocumentSymbol>? first = provider.GetDocumentSymbolsAsync(
			new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult();

		intelliSenseProvider.ThrowOnSymbolRequest = true;

		// A failed request is no answer: null tells the outline to keep the tree on show, and the provider holds no snapshot of its own.
		Assert.IsNotNull(first);
		Assert.IsNull(provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult());
	}

	[TestMethod]
	public void GetSymbols_ServerWithoutAnAnswer_IsNoAnswer()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = null
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		// The provider of the library answers null for a timeout or a server that is not there; an empty list would blank the outline.
		Assert.IsNull(provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult());
	}

	[TestMethod]
	public void GetSymbols_SuccessfulEmptyResponse_IsAnEmptyOutline()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider
		{
			SymbolResponse = CreateTree()
		};
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult();

		intelliSenseProvider.SymbolResponse = [];

		// A successful empty response is authoritative: the server reports no symbols for the document.
		Assert.AreEqual(0, provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(DocumentUri.Untitled("test"), "content")).GetAwaiter().GetResult()!.Count);
	}

	[TestMethod]
	public void GetSymbols_NullRequest_Throws()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider();
		var provider = new LuaDocumentSymbolsProvider(intelliSenseProvider, FilePath);

		Assert.ThrowsException<ArgumentNullException>(() => provider.GetDocumentSymbolsAsync(null!).GetAwaiter().GetResult());
	}

	[TestMethod]
	public void Constructor_InvalidArguments_Throw()
	{
		using var intelliSenseProvider = new FakeIntelliSenseProvider();

		Assert.ThrowsException<ArgumentNullException>(() => new LuaDocumentSymbolsProvider(null!, FilePath));
		Assert.ThrowsException<ArgumentException>(() => new LuaDocumentSymbolsProvider(intelliSenseProvider, "   "));
	}

	private static List<DocumentSymbol> CreateTree() =>
	[
		new DocumentSymbol("engine", DocumentSymbolKind.Module)
		{
			Children =
			[
				new DocumentSymbol("spawn", DocumentSymbolKind.Function),
				new DocumentSymbol("move", DocumentSymbolKind.Function)
			]
		},
		new DocumentSymbol("value", DocumentSymbolKind.Variable)
	];

	private sealed class FakeIntelliSenseProvider : FakeLanguageServerFeatureProvider
	{
		public IReadOnlyList<DocumentSymbol>? SymbolResponse { get; set; } = [];

		public bool ThrowOnSymbolRequest { get; set; }

		public List<(DocumentUri DocumentUri, string Content)> SymbolRequests { get; } = [];

		public override Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		{
			SymbolRequests.Add((request.DocumentUri, request.DocumentText));

			if (ThrowOnSymbolRequest)
				throw new InvalidOperationException("Simulated document-symbol request failure.");

			return Task.FromResult(SymbolResponse);
		}
	}
}
