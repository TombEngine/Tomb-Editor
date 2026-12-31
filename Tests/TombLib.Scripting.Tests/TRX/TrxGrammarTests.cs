using System.Text.Json;
using System.Text.RegularExpressions;
using TombLib.Scripting.Resources;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.Tests.TRX;

/// <summary>
/// The keyword lists of the shipped TRX grammar are the keyword categories that the GameFlow schema yields. The grammar is a file the
/// editor tokenizes with, so a keyword that a new schema gained or lost must be changed there as well; this test says which.
/// </summary>
[TestClass]
public class TrxGrammarTests
{
	[TestMethod]
	public void Grammar_NamesEveryCollectionPropertyAndConstantOfTheSchema()
	{
		string path = new TrxLanguage().Assets.Grammar.Resolve(new ScriptResourceLocator(AppContext.BaseDirectory));

		Assert.IsTrue(File.Exists(path), "The TRX grammar is next to the language: " + path);

		TRXGameFlowSchemaService schema = new(TRXResourcePaths.GetGameFlowSchemaPath());

		Assert.AreEqual(TRXSchemaLoadState.Loaded, schema.LoadState);

		using JsonDocument grammar = JsonDocument.Parse(File.ReadAllText(path));
		JsonElement repository = grammar.RootElement.GetProperty("repository");

		AssertSame("collections", schema.Keywords.Collections, ReadKeywords(repository, "collection"));
		AssertSame("properties", schema.Keywords.Properties, ReadKeywords(repository, "property"));
		AssertSame("constants", schema.Keywords.Constants, ReadKeywords(repository, "constant"));
	}

	// The words of the first (?:a|b|c) group of the pattern of a rule.
	private static HashSet<string> ReadKeywords(JsonElement repository, string rule)
	{
		string pattern = repository.GetProperty(rule).GetProperty("match").GetString()!;
		Match group = Regex.Match(pattern, @"\(\?:([^()]*)\)");

		Assert.IsTrue(group.Success, $"The rule '{rule}' has no keyword group.");

		return [.. group.Groups[1].Value.Split('|')];
	}

	private static void AssertSame(string what, IReadOnlyList<string> schema, HashSet<string> grammar)
	{
		HashSet<string> expected = [.. schema];
		string[] missing = [.. expected.Except(grammar).Order()];
		string[] extra = [.. grammar.Except(expected).Order()];

		Assert.AreEqual(
			0,
			missing.Length + extra.Length,
			$"The TRX grammar and the GameFlow schema differ in the {what}. Missing from the grammar: {string.Join(", ", missing)}. Not in the schema: {string.Join(", ", extra)}.");
	}
}
