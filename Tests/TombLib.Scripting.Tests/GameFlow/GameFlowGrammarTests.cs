using System.Text.Json;
using System.Text.RegularExpressions;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.GameFlow;

/// <summary>
/// The keyword lists of the shipped GameFlow grammar are the lists of the definition catalog. The grammar is a file the editor
/// tokenizes with, so a keyword that the catalog gained or lost must be changed there as well; this test says which.
/// </summary>
[TestClass]
public class GameFlowGrammarTests
{
	[TestMethod]
	public void Grammar_NamesEverySectionPropertyAndConstantOfTheCatalog()
	{
		string path = new GameFlowLanguage().Assets.Grammar.Resolve(new ScriptResourceLocator(AppContext.BaseDirectory));

		Assert.IsTrue(File.Exists(path), "The GameFlow grammar is next to the language: " + path);

		using JsonDocument grammar = JsonDocument.Parse(File.ReadAllText(path));
		JsonElement repository = grammar.RootElement.GetProperty("repository");

		AssertSame("sections", GameFlowDefinitionCatalog.Sections, ReadKeywords(repository, "section"));
		AssertSame("special properties", GameFlowDefinitionCatalog.SpecialProperties, ReadKeywords(repository, "specialProperty"));
		AssertSame("properties", GameFlowDefinitionCatalog.Properties, ReadKeywords(repository, "property"));
		AssertSame("constants", GameFlowDefinitionCatalog.Constants, ReadKeywords(repository, "constant"));
	}

	// The words of the first (?:a|b|c) group of the pattern of a rule.
	private static HashSet<string> ReadKeywords(JsonElement repository, string rule)
	{
		string pattern = repository.GetProperty(rule).GetProperty("match").GetString()!;
		Match group = Regex.Match(pattern, @"\(\?:([^()]*)\)");

		Assert.IsTrue(group.Success, $"The rule '{rule}' has no keyword group.");

		return [.. group.Groups[1].Value.Split('|')];
	}

	private static void AssertSame(string what, IReadOnlyList<string> catalog, HashSet<string> grammar)
	{
		HashSet<string> expected = [.. catalog];
		string[] missing = [.. expected.Except(grammar).Order()];
		string[] extra = [.. grammar.Except(expected).Order()];

		Assert.AreEqual(
			0,
			missing.Length + extra.Length,
			$"The GameFlow grammar and the definition catalog differ in the {what}. Missing from the grammar: {string.Join(", ", missing)}. Not in the catalog: {string.Join(", ", extra)}.");
	}
}
