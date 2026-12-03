using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.Text;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class ScriptLanguageContractTests
{
	private const string ProjectRoot = @"C:\Projects\Level";
	private const string ScriptFolder = @"C:\Projects\Level\Scripts";
	private const string EngineFolder = @"C:\Games\Engine";

	[TestMethod]
	public void ParseOptions_NoOptions_ReturnsTheDefaults()
	{
		ScriptLanguageOptionsResult result = new FakeScriptLanguage().ParseOptions(null);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(0, result.Issues.Count);
		Assert.AreEqual(new FakeScriptLanguage.FakeOptions("tr4", 4), result.Options);
	}

	[TestMethod]
	public void ParseOptions_ValidOptions_ReturnsTheTypedObject()
	{
		ScriptLanguageOptionsResult result = new FakeScriptLanguage().ParseOptions(Parse(@"{ ""dialect"": ""trng"", ""tabSize"": 8 }"));

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(new FakeScriptLanguage.FakeOptions("trng", 8), result.Options);
	}

	[TestMethod]
	public void ParseOptions_InvalidOptions_ReportsEveryIssueAndNoObject()
	{
		JsonElement options = Parse(@"{ ""dialect"": ""tr5"", ""tabSize"": 99, ""extra"": true }");
		ScriptLanguageOptionsResult result = new FakeScriptLanguage().ParseOptions(options);

		Assert.IsFalse(result.Succeeded);
		Assert.IsNull(result.Options);
		CollectionAssert.AreEqual(new[] { "dialect", "tabSize", "extra" }, result.Issues.Select(issue => issue.OptionName).ToArray());
	}

	[TestMethod]
	public void ParseOptions_WrongValueTypes_AreReportedNotThrown()
	{
		ScriptLanguageOptionsResult result = new FakeScriptLanguage().ParseOptions(Parse(@"{ ""dialect"": 3, ""tabSize"": ""four"" }"));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(2, result.Issues.Count);
	}

	[TestMethod]
	public void ParseOptions_NotAnObject_IsReported()
	{
		ScriptLanguageOptionsResult result = new FakeScriptLanguage().ParseOptions(Parse("[1, 2]"));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(1, result.Issues.Count);
	}

	[TestMethod]
	public void CreateFeatures_ReceivesTheBindingContextWithoutTheEngineProfile()
	{
		var binding = new LanguageBinding(new ScriptLanguageId("fake"), "Game", ["**/*.txt"], []);
		var language = new FakeScriptLanguage();
		object? options = language.ParseOptions(null).Options;
		LanguageBindingContext context = CreateContext(binding, options);

		var features = (FakeScriptLanguage.FakeFeatureSet)language.CreateFeatures(context);

		Assert.AreSame(context, features.Context);
		Assert.AreEqual(ProjectRoot, context.ProjectRoot);
		Assert.AreEqual(ScriptFolder, context.ScriptFolder);
		Assert.AreEqual(EngineFolder, context.EngineFolder);
		Assert.AreEqual(Path.Combine(ScriptFolder, "Game"), context.BindingRoot);
		Assert.AreSame(binding, context.Binding);
		Assert.IsFalse(typeof(LanguageBindingContext).GetProperties().Any(property => property.PropertyType == typeof(ScriptEngineProfile)));
	}

	[TestMethod]
	public void LanguageBindingContext_GetOptions_ReturnsTheTypedOptionsOrNull()
	{
		var binding = new LanguageBinding(new ScriptLanguageId("fake"), ".", [], []);
		LanguageBindingContext context = CreateContext(binding, new FakeScriptLanguage.FakeOptions("trng", 2));

		Assert.AreEqual(new FakeScriptLanguage.FakeOptions("trng", 2), context.GetOptions<FakeScriptLanguage.FakeOptions>());
		Assert.IsNull(context.GetOptions<string>());
		Assert.IsNull(CreateContext(binding, null).GetOptions<FakeScriptLanguage.FakeOptions>());
	}

	[TestMethod]
	public async Task FeatureSet_IsDisposedByItsOwner()
	{
		var binding = new LanguageBinding(new ScriptLanguageId("fake"), ".", [], []);
		var features = (FakeScriptLanguage.FakeFeatureSet)new FakeScriptLanguage().CreateFeatures(CreateContext(binding, null));

		await features.DisposeAsync();

		Assert.IsTrue(features.IsDisposed);
	}

	[TestMethod]
	public void LanguageAssets_ResolveThroughTheResourceLocator()
	{
		var locator = new ScriptResourceLocator(@"C:\App");
		ScriptLanguageAssets assets = new FakeScriptLanguage().Assets;

		Assert.AreEqual(@"C:\App\Configs\Fake\language-configuration.json", assets.LanguageConfiguration.Resolve(locator));
		Assert.AreEqual(@"C:\App\Configs\Fake\fake.tmLanguage.json", assets.Grammar.Resolve(locator));
		Assert.AreEqual("source.fake", assets.GrammarScopeName);
	}

	[TestMethod]
	public void CustomEditorContribution_PatternAndContentCheckDecide()
	{
		var stringTable = new CustomEditorContribution(
			"stringTable",
			"Editor.StringTable",
			["*.txt"],
			snapshot => snapshot.GetText(0, snapshot.TextLength).Contains("[Strings]", StringComparison.Ordinal),
			IsDefault: true);

		var withStrings = new StringTextSnapshot("[Language]\r\nFile=english.dat\r\n[Strings]\r\nA\r\n");
		var withoutStrings = new StringTextSnapshot("[Level]\r\nName=Caves\r\n");

		Assert.IsTrue(stringTable.RequiresContent);
		Assert.IsTrue(stringTable.Matches("english.txt", withStrings));
		Assert.IsFalse(stringTable.Matches("english.txt", withoutStrings));
		Assert.IsFalse(stringTable.Matches("english.txt"));
		Assert.IsFalse(stringTable.Matches("english.lua", withStrings));
	}

	[TestMethod]
	public void CustomEditorContribution_WithoutContentCheck_PatternsDecideAlone()
	{
		var editor = new CustomEditorContribution("json", "Editor.Json", ["*.json", "*.json5"], null, IsDefault: false);

		Assert.IsFalse(editor.RequiresContent);
		Assert.IsTrue(editor.Matches("gameflow.json5"));
		Assert.IsTrue(editor.Matches("GAMEFLOW.JSON", pathComparison: Nickelony.Toolkit.LocalPaths.LocalPathComparisonPolicy.CaseInsensitive));
		Assert.IsFalse(editor.Matches("gameflow.txt"));
	}

	[TestMethod]
	public void CustomEditorContribution_RepeatedMatchesWithBothPolicies_KeepTheirOwnAnswers()
	{
		var editor = new CustomEditorContribution("json", "Editor.Json", ["*.json"], null, IsDefault: false);

		for (int i = 0; i < 3; i++)
		{
			Assert.IsTrue(editor.Matches("a.json", pathComparison: Nickelony.Toolkit.LocalPaths.LocalPathComparisonPolicy.CaseSensitive));
			Assert.IsFalse(editor.Matches("A.JSON", pathComparison: Nickelony.Toolkit.LocalPaths.LocalPathComparisonPolicy.CaseSensitive));
			Assert.IsTrue(editor.Matches("A.JSON", pathComparison: Nickelony.Toolkit.LocalPaths.LocalPathComparisonPolicy.CaseInsensitive));
		}
	}

	[TestMethod]
	public void CustomEditorContribution_WithCopy_MatchesItsOwnPatterns()
	{
		var json = new CustomEditorContribution("json", "Editor.Json", ["*.json"], null, IsDefault: false);
		_ = json.Matches("a.json");

		CustomEditorContribution text = json with { FilePatterns = ["*.txt"] };

		Assert.IsFalse(text.Matches("a.json"));
		Assert.IsTrue(text.Matches("a.txt"));
		Assert.IsTrue(json.Matches("a.json"));
	}

	private static LanguageBindingContext CreateContext(LanguageBinding binding, object? options)
	{
		var profile = new ScriptEngineProfile(new("test"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(ProjectRoot, ScriptFolder, EngineFolder, profile, new ScriptResourceLocator(@"C:\App"));

		return LanguageBindingContext.Create(workspace, binding, options, Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
	}

	private static JsonElement Parse(string json)
		=> JsonSerializer.Deserialize<JsonElement>(json);
}
