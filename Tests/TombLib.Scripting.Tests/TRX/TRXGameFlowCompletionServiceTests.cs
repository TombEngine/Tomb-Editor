using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.Tests;

[TestClass]
public class TRXGameFlowCompletionServiceTests
{
	private sealed class StubSchemaService(TRXGameFlowSchemaModel? model) : ITRXGameFlowSchemaService
	{
		public TRXSchemaLoadState LoadState => model is null ? TRXSchemaLoadState.InvalidSchema : TRXSchemaLoadState.Loaded;

		public TRXGameFlowSchemaModel? Model => model;

		public TRXSchemaKeywords Keywords => model?.Keywords ?? TRXSchemaKeywords.Empty;
	}

	// Parity recheck P3: the keys of a JSON5 file are mostly quoted, so the opening quote opens the list, as it did in the old editor.
	[TestMethod]
	public void TheOpeningQuote_IsATriggerCharacterOfTheProvider()
	{
		var service = new TRXGameFlowCompletionService(new StubSchemaService(null));

		CollectionAssert.AreEqual(new[] { '"' }, ((ICompletionTriggerCharacters)service).TriggerCharacters.ToArray());
	}

	[TestMethod]
	public void GetCompletionItems_EmptyWord_ReturnsSchemaItems()
	{
		var model = CreateModel(new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], null));

		var service = new TRXGameFlowCompletionService(new StubSchemaService(model));

		IReadOnlyList<CompletionItem> items = service.GetCompletionItems(new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0));

		Assert.IsTrue(items.Any(item => item.InsertText == "\"title\": "));
		Assert.IsTrue(items.Any(item => item.InsertText == "true"));
	}

	[TestMethod]
	public void GetCompletionItems_ReturnsAllSchemaItemsRegardlessOfTypedWord()
	{
		var model = CreateModel(
			new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], null),
			new TRXGameFlowProperty("level", [TRXGameFlowPropertyType.String], null));

		var service = new TRXGameFlowCompletionService(new StubSchemaService(model));

		IReadOnlyList<CompletionItem> items = service.GetCompletionItems(new CompletionRequest(DocumentUri.Untitled("test"), "\"tit", 4));

		// The provider returns the full candidate set: both schema properties plus the JSON primitives.
		Assert.AreEqual(5, items.Count);
		Assert.IsTrue(items.Any(item => item.InsertText == "\"title\": "));
		Assert.IsTrue(items.Any(item => item.InsertText == "\"level\": "));
	}

	[TestMethod]
	public void GetCompletionItems_NullModel_ReturnsJsonPrimitives()
	{
		var service = new TRXGameFlowCompletionService(new StubSchemaService(null));

		IReadOnlyList<CompletionItem> items = service.GetCompletionItems(new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0));

		Assert.IsFalse(items.Any(item => item.InsertText == "\"title\": "));
		Assert.IsTrue(items.Any(item => item.InsertText == "true"));
		Assert.IsTrue(items.Any(item => item.InsertText == "false"));
		Assert.IsTrue(items.Any(item => item.InsertText == "null"));
	}

	[TestMethod]
	public void GetCompletionItems_EmptyModel_ReturnsJsonPrimitivesOnly()
	{
		var service = new TRXGameFlowCompletionService(new StubSchemaService(new TRXGameFlowSchemaModel([], TRXSchemaKeywords.Empty)));

		IReadOnlyList<CompletionItem> items = service.GetCompletionItems(new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0));

		Assert.AreEqual(3, items.Count);
		Assert.IsTrue(items.All(item => item.InsertText is "true" or "false" or "null"));
	}

	[TestMethod]
	public void GetCompletionItems_ArrayProperty_UsesArrayKind()
	{
		var model = CreateModel(new TRXGameFlowProperty("levels", [TRXGameFlowPropertyType.Array], null));

		var service = new TRXGameFlowCompletionService(new StubSchemaService(model));

		IReadOnlyList<CompletionItem> items = service.GetCompletionItems(new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0));

		var item = items.First(candidate => candidate.InsertText == "\"levels\": ");
		Assert.AreEqual(CompletionItemKind.Array, item.Kind);
	}

	private static TRXGameFlowSchemaModel CreateModel(params TRXGameFlowProperty[] properties)
	{
		var collections = properties.Where(property => property.IsArray).Select(property => property.Name).ToArray();
		var names = properties.Where(property => !property.IsArray).Select(property => property.Name).ToArray();
		var keywords = new TRXSchemaKeywords(collections, names, []);

		return new TRXGameFlowSchemaModel(properties, keywords);
	}
}
