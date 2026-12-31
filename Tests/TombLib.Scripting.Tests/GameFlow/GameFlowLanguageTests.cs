using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Diagnostics;
using TombLib.Scripting.GameFlowScript.Folding;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.GameFlow;

[TestClass]
public class GameFlowLanguageTests
{
	private static JsonElement Parse(string json)
		=> JsonSerializer.Deserialize<JsonElement>(json);

	private static LanguageBindingContext CreateContext()
	{
		var binding = new LanguageBinding(GameFlowIds.Language, ".", ["*.txt"], []);
		var profile = new ScriptEngineProfile(new("tr2"), [binding], [], [], [], null);
		var workspace = new ScriptWorkspace(@"C:\Project", @"C:\Project\Script", @"C:\Project", profile, new ScriptResourceLocator(AppContext.BaseDirectory));

		return LanguageBindingContext.Create(workspace, binding, new GameFlowOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
	}

	[TestMethod]
	public void Identity_IsGameFlowWithItsAssetsInTheConfigsArea()
	{
		var language = new GameFlowLanguage();

		Assert.AreEqual(new ScriptLanguageId("gameFlow"), language.Id);
		Assert.AreEqual("GameFlow", language.DisplayName);
		Assert.AreEqual(ScriptResourceArea.Configs, language.Assets.Grammar.Area);
		Assert.AreEqual("source.gameflow", language.Assets.GrammarScopeName);
		Assert.AreEqual(0, language.CustomEditors.Count);
	}

	[TestMethod]
	public void ParseOptions_NullOrEmptyObject_ReturnsTheOptions()
	{
		Assert.IsTrue(new GameFlowLanguage().ParseOptions(null).Succeeded);
		Assert.IsTrue(new GameFlowLanguage().ParseOptions(Parse("{}")).Succeeded);
	}

	[TestMethod]
	public void ParseOptions_AnyOption_IsAnIssue()
	{
		ScriptLanguageOptionsResult result = new GameFlowLanguage().ParseOptions(Parse("""{ "dialect": "x" }"""));

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("dialect", result.Issues.Single().OptionName);
	}

	[TestMethod]
	public void ParseOptions_NotAnObject_ReportsTheRoot()
		=> Assert.AreEqual("(root)", new GameFlowLanguage().ParseOptions(Parse("[]")).Issues.Single().OptionName);

	[TestMethod]
	public async Task CreateFeatures_HasCompletionHoverDefinitionDiagnosticsAndFolding()
	{
		await using ILanguageFeatureSet set = new GameFlowLanguage().CreateFeatures(CreateContext());

		Assert.IsNotNull(set.Features.Completion);
		Assert.IsNotNull(set.Features.Hover);
		Assert.IsNotNull(set.Features.Definitions);
		Assert.IsInstanceOfType(set.Features.Diagnostics, typeof(GameFlowDiagnosticsProvider));
		Assert.IsInstanceOfType(set.Features.Folding, typeof(GameFlowFoldingRangeProvider));
		Assert.IsNull(set.Features.DiagnosticsSource);
	}
}
