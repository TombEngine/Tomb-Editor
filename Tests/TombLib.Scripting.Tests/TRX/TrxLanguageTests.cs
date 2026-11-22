using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.Toolkit.LocalPaths;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Folding;

namespace TombLib.Scripting.Tests.TRX;

[TestClass]
public class TrxLanguageTests
{
	private static JsonElement Parse(string json)
		=> JsonSerializer.Deserialize<JsonElement>(json);

	private static LanguageBindingContext CreateContext(object? options, IScriptResourceLocator? locator = null)
	{
		var language = new TrxLanguage();
		var binding = new LanguageBinding(language.Id, ".", ["*.json5"], []);
		var profile = new ScriptEngineProfile(new("trx"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(@"C:\Project", @"C:\Project\data", @"C:\Project", profile, locator ?? new ScriptResourceLocator(AppContext.BaseDirectory));

		return LanguageBindingContext.Create(workspace, binding, options, Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
	}

	[TestMethod]
	public void Identity_IsTrxWithItsAssetsInTheConfigsArea()
	{
		var language = new TrxLanguage();

		Assert.AreEqual(new ScriptLanguageId("trx"), language.Id);
		Assert.AreEqual("TRX", language.DisplayName);
		Assert.AreEqual(ScriptResourceArea.Configs, language.Assets.Grammar.Area);
		Assert.AreEqual("source.trx", language.Assets.GrammarScopeName);
		Assert.AreEqual(0, language.CustomEditors.Count);
	}

	[TestMethod]
	public void ParseOptions_Null_ReturnsTheDefaults()
	{
		ScriptLanguageOptionsResult result = new TrxLanguage().ParseOptions(null);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(new TrxOptions(), result.Options);
	}

	[TestMethod]
	public void ParseOptions_EngineVersion_IsTyped()
	{
		ScriptLanguageOptionsResult result = new TrxLanguage().ParseOptions(Parse("""{ "engineVersion": "4.8" }"""));

		Assert.AreEqual(new TrxOptions(new Version(4, 8)), result.Options);
	}

	[TestMethod]
	[DataRow("""{ "engineVersion": "four" }""", "engineVersion")]
	[DataRow("""{ "engineVersion": 4 }""", "engineVersion")]
	[DataRow("""{ "dialect": "tr4" }""", "dialect")]
	public void ParseOptions_InvalidOption_ReportsAnIssueForThatOption(string json, string optionName)
	{
		ScriptLanguageOptionsResult result = new TrxLanguage().ParseOptions(Parse(json));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(optionName, result.Issues.Single().OptionName);
	}

	[TestMethod]
	public void ParseOptions_NotAnObject_ReportsTheRoot()
		=> Assert.AreEqual("(root)", new TrxLanguage().ParseOptions(Parse("true")).Issues.Single().OptionName);

	[TestMethod]
	public async Task CreateFeatures_WithoutAnEngineVersion_HasTheSchemaFeaturesAndFoldingButNoDiagnostics()
	{
		await using ILanguageFeatureSet set = new TrxLanguage().CreateFeatures(CreateContext(new TrxOptions()));

		Assert.IsNotNull(set.Features.Completion);
		Assert.IsNotNull(set.Features.Hover);
		Assert.IsNotNull(set.Features.Definitions);
		Assert.IsInstanceOfType(set.Features.Folding, typeof(TrxFoldingRangeProvider));
		Assert.IsNull(set.Features.Diagnostics);
	}

	[TestMethod]
	public async Task CreateFeatures_WithAnEngineVersion_AddsTheRemovedKeywordDiagnostics()
	{
		await using ILanguageFeatureSet set = new TrxLanguage().CreateFeatures(CreateContext(new TrxOptions(new Version(4, 8))));

		Assert.IsNotNull(set.Features.Diagnostics);
	}

	[TestMethod]
	public async Task CreateFeatures_SchemaIsReadThroughTheLocatorOfTheBinding()
	{
		// A locator over a folder without the schema leaves only the plain values (true, false, null); the bundled one adds the schema.
		string empty = Path.Combine(Path.GetTempPath(), "TrxLanguageTests_" + Guid.NewGuid().ToString("N"));
		var uri = DocumentUri.FromLocalPath(@"C:\Project\gameflow.json5");
		var request = new CompletionRequest(uri, "{\n\t\n}", 3);

		await using ILanguageFeatureSet bundled = new TrxLanguage().CreateFeatures(CreateContext(new TrxOptions()));
		await using ILanguageFeatureSet missing = new TrxLanguage().CreateFeatures(CreateContext(new TrxOptions(), new ScriptResourceLocator(empty)));

		IReadOnlyList<CompletionItem> withSchema = await bundled.Features.Completion!.GetCompletionItemsAsync(request);
		IReadOnlyList<CompletionItem> withoutSchema = await missing.Features.Completion!.GetCompletionItemsAsync(request);

		Assert.IsTrue(withSchema.Count > withoutSchema.Count);
	}

	[TestMethod]
	public async Task CreateFeatures_HoverSlot_AnswersForASchemaProperty()
	{
		await using ILanguageFeatureSet set = new TrxLanguage().CreateFeatures(CreateContext(new TrxOptions()));
		var uri = DocumentUri.FromLocalPath(@"C:\Project\gameflow.json5");
		const string text = "{ \"title\": \"Caves\" }";

		HoverInformation? hover = await set.Features.Hover!.GetHoverAsync(new HoverRequest(uri, text, 4));

		Assert.IsNotNull(hover);
	}
}
