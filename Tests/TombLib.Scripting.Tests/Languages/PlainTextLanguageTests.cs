using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Languages;

/// <summary>
/// The language of a file that no other language claims: it has no grammar and no language configuration, which is no fault, and no features.
/// </summary>
[TestClass]
public class PlainTextLanguageTests
{
	[TestMethod]
	public void PlainText_HasItsOwnIdentityAndNoAssets()
	{
		PlainTextLanguage language = PlainTextLanguage.Instance;

		Assert.AreEqual("plainText", language.Id.Value);
		Assert.AreEqual("Plain text", language.DisplayName);
		Assert.AreSame(ScriptLanguageAssets.None, language.Assets);
		Assert.IsNull(language.Assets.LanguageConfiguration);
		Assert.IsNull(language.Assets.Grammar);
		Assert.IsNull(language.Assets.GrammarScopeName);
		Assert.IsNull(((IScriptLanguage)language).SemanticTokenScopes);
		Assert.AreEqual(0, language.CustomEditors.Count);
	}

	[TestMethod]
	public void TheAssetsOfPlainText_ResolveToNoPath()
	{
		ScriptResourceLocator locator = new(AppContext.BaseDirectory);

		Assert.IsNull(ScriptLanguageAssets.None.ResolveGrammar(locator));
		Assert.IsNull(ScriptLanguageAssets.None.ResolveLanguageConfiguration(locator));
	}

	[TestMethod]
	public void TheConfigurationOfPlainText_IsTheDefaultOne_AndNotAFault()
	{
		ScriptLanguageConfigurationResult result = ScriptLanguageConfigurationReader.Read(PlainTextLanguage.Instance.Assets, new ScriptResourceLocator(AppContext.BaseDirectory));

		Assert.IsTrue(result.IsLoaded);
		Assert.IsNull(result.Issue);
		Assert.AreEqual(default, result.Configuration.Comments);
		Assert.AreEqual(0, result.Configuration.AutoClosingPairs.Count);
	}

	[TestMethod]
	public async Task PlainText_CreatesAFeatureSetWithNoFeatures()
	{
		LanguageBinding binding = new(PlainTextLanguage.LanguageId, ".", ["*.txt"], []);
		ScriptEngineProfile profile = new(new("plain"), [binding], [], [], [], null);
		ScriptWorkspace workspace = new(@"C:\Project", @"C:\Project\Script", @"C:\Project", profile, new ScriptResourceLocator(AppContext.BaseDirectory));
		LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new PlainTextLanguage.PlainTextOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);

		await using ILanguageFeatureSet set = PlainTextLanguage.Instance.CreateFeatures(context);

		Assert.AreSame(LanguageFeatures.None, set.Features);
	}

	[TestMethod]
	public void PlainText_HasNoOptions()
	{
		Assert.IsTrue(PlainTextLanguage.Instance.ParseOptions(null).Succeeded);
		Assert.IsTrue(PlainTextLanguage.Instance.ParseOptions(JsonDocument.Parse("{}").RootElement).Succeeded);

		ScriptLanguageOptionsResult result = PlainTextLanguage.Instance.ParseOptions(JsonDocument.Parse("""{ "tabs": 4 }""").RootElement);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("tabs", result.Issues.Single().OptionName);
	}
}
