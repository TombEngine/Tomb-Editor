using TombLib.Scripting.Building;
using TombLib.Scripting.Engines.Building;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Engines.Languages;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Engines;

[TestClass]
public class ScriptEngineProfileReaderTests
{
	private const string ValidProfile = """
		{
			"id": "demo",
			"languages": [
				{ "language": "classicScript", "rootFolder": "Script", "include": [ "*.txt" ], "exclude": [ "Old/**" ], "options": { "dialect": "tr4" } },
				{ "language": "lua", "include": [ "**/*.lua" ] }
			],
			"builders": [ { "builder": "tr4Script", "triggers": [ "Script.txt" ] } ],
			"requiredFiles": [ "Script.txt" ],
			"catalogs": [ { "source": "ngReference", "language": "classicScript" } ],
			"integration": "demo"
		}
		""";

	// The reader of the built-in parts, which also knows the "demo" integration that the test profiles name.
	private static readonly ScriptEngineProfileReader s_reader = new(
		BuiltInScriptLanguages.Create(),
		ScriptBuilderRegistry.BuiltInIds,
		ScriptCatalogSourceRegistry.BuiltInIds,
		[.. ScriptIntegrationRegistry.BuiltInIds, new ScriptIntegrationId("demo")]);

	private static ScriptEngineProfileReadResult Read(string json)
		=> s_reader.Read(json);

	private static string[] Paths(ScriptEngineProfileReadResult result)
		=> [.. result.Issues.Select(issue => issue.Path)];

	[TestMethod]
	public void ValidProfile_IsReadWithEveryPart()
	{
		ScriptEngineProfileReadResult result = Read(ValidProfile);

		Assert.IsTrue(result.Succeeded, string.Join("; ", result.Issues));

		ScriptEngineProfile profile = result.Profile;

		Assert.AreEqual(new ScriptEngineProfileId("demo"), profile.Id);
		Assert.AreEqual(2, profile.Languages.Count);
		Assert.AreEqual(new ScriptLanguageId("classicScript"), profile.Languages[0].Language);
		Assert.AreEqual("Script", profile.Languages[0].RootFolder);
		CollectionAssert.AreEqual(new[] { "*.txt" }, profile.Languages[0].Include.ToArray());
		CollectionAssert.AreEqual(new[] { "Old/**" }, profile.Languages[0].Exclude.ToArray());
		Assert.IsNotNull(profile.Languages[0].Options);
		Assert.AreEqual(".", profile.Languages[1].RootFolder);
		Assert.AreEqual(new ScriptBuilderId("tr4Script"), profile.Builders.Single().BuilderId);
		CollectionAssert.AreEqual(new[] { "Script.txt" }, profile.Builders.Single().Triggers.ToArray());
		CollectionAssert.AreEqual(new[] { "Script.txt" }, profile.RequiredFiles.ToArray());
		Assert.AreEqual(new CatalogSourceId("ngReference"), profile.Catalogs.Single().SourceId);
		Assert.AreEqual(new ScriptLanguageId("classicScript"), profile.Catalogs.Single().Language);
		Assert.AreEqual("demo", profile.IntegrationId?.Value);
	}

	[TestMethod]
	public void MinimalProfile_HasEmptyOptionalParts()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "min", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ] }""");

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(0, result.Profile.Builders.Count);
		Assert.AreEqual(0, result.Profile.RequiredFiles.Count);
		Assert.AreEqual(0, result.Profile.Catalogs.Count);
		Assert.IsNull(result.Profile.IntegrationId);
		Assert.AreEqual(0, result.Profile.Languages[0].Exclude.Count);
	}

	[TestMethod]
	public void CommentsAndTrailingCommasAreAccepted()
	{
		const string json = """
			{
				// the demo engine
				"id": "demo",
				"languages": [ { "language": "lua", "include": [ "*.lua", ], }, ],
			}
			""";

		Assert.IsTrue(Read(json).Succeeded);
	}

	[TestMethod]
	public void UnknownLanguage_IsAnIssueNotAnException()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "cobol", "include": [ "*.cob" ] } ] }""");

		Assert.IsFalse(result.Succeeded);
		Assert.IsNull(result.Profile);
		Assert.AreEqual("languages[0].language", result.Issues.Single().Path);
		StringAssert.Contains(result.Issues.Single().Message, "Unknown language 'cobol'");
		StringAssert.Contains(result.Issues.Single().Message, "classicScript");
	}

	[TestMethod]
	public void UnknownBuilder_IsAnIssueNotAnException()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "builders": [ { "builder": "makeItSo" } ] }""");

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("builders[0].builder", result.Issues.Single().Path);
		StringAssert.Contains(result.Issues.Single().Message, "Unknown builder 'makeItSo'");
	}

	[TestMethod]
	public void DuplicateBuilder_IsAnIssue()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "builders": [ { "builder": "ngScripter" }, { "builder": "ngScripter" } ] }""");

		Assert.AreEqual("builders[1].builder", result.Issues.Single().Path);
	}

	[TestMethod]
	[DataRow("/abs", DisplayName = "rooted with a slash")]
	[DataRow("C:\\abs", DisplayName = "rooted with a drive")]
	[DataRow("..", DisplayName = "parent")]
	[DataRow("Scripts/../..", DisplayName = "parent segment")]
	public void BindingRootThatIsRootedOrLeavesTheScriptFolder_IsReported(string root)
	{
		string json = $$"""{ "id": "x", "languages": [ { "language": "lua", "rootFolder": {{System.Text.Json.JsonSerializer.Serialize(root)}}, "include": [ "*.lua" ] } ] }""";

		ScriptEngineProfileReadResult result = Read(json);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("languages[0].rootFolder", result.Issues.Single().Path);
	}

	[TestMethod]
	public void RequiredFileThatIsRootedOrLeavesTheScriptFolder_IsReported()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "requiredFiles": [ "ok.lua", "../outside.lua", "/rooted.lua" ] }""");

		CollectionAssert.AreEqual(new[] { "requiredFiles[1]", "requiredFiles[2]" }, Paths(result));
	}

	[TestMethod]
	public void LanguageOptionsThatTheLanguageRejects_AreReportedWithTheirPath()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "classicScript", "include": [ "*.txt" ], "options": { "dialect": "tr9", "colour": "red" } } ] }""");

		CollectionAssert.AreEquivalent(new[] { "languages[0].options.dialect", "languages[0].options.colour" }, Paths(result));
	}

	[TestMethod]
	public void OptionsThatAreNotAnObject_AreReportedAtTheOptions()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ], "options": [ ] } ] }""");

		Assert.AreEqual("languages[0].options", result.Issues.Single().Path);
	}

	[TestMethod]
	public void TwoBindingsWithTheSameLanguageAndRoot_AreReported()
	{
		ScriptEngineProfileReadResult result = Read("""
			{ "id": "x", "languages": [
				{ "language": "lua", "rootFolder": "Scripts", "include": [ "*.lua" ] },
				{ "language": "lua", "rootFolder": "./scripts/", "include": [ "*.lua" ] }
			] }
			""");

		Assert.AreEqual("languages[1]", result.Issues.Single().Path);
	}

	[TestMethod]
	public void TheSameLanguageWithDifferentRoots_IsAllowed()
	{
		ScriptEngineProfileReadResult result = Read("""
			{ "id": "x", "languages": [
				{ "language": "lua", "rootFolder": "A", "include": [ "*.lua" ] },
				{ "language": "lua", "rootFolder": "B", "include": [ "*.lua" ] }
			] }
			""");

		Assert.IsTrue(result.Succeeded);
	}

	[TestMethod]
	public void EveryProblemOfAFileIsReportedTogether()
	{
		ScriptEngineProfileReadResult result = Read("""
			{ "languages": [
				{ "language": "nope", "rootFolder": "..", "include": [ ] }
			], "builders": [ { "builder": "nope" } ] }
			""");

		CollectionAssert.AreEquivalent(
			new[] { "id", "languages[0].language", "languages[0].rootFolder", "languages[0].include", "builders[0].builder" },
			Paths(result));
	}

	[TestMethod]
	public void MissingParts_AreIssues()
	{
		Assert.AreEqual("id", Paths(Read("""{ "languages": [ { "language": "lua", "include": [ "*.lua" ] } ] }""")).Single());
		Assert.AreEqual("languages", Paths(Read("""{ "id": "x" }""")).Single());
		Assert.AreEqual("languages", Paths(Read("""{ "id": "x", "languages": [ ] }""")).Single());
		CollectionAssert.AreEqual(new[] { "languages[0].language" }, Paths(Read("""{ "id": "x", "languages": [ { "include": [ "*.lua" ] } ] }""")));
		CollectionAssert.AreEqual(new[] { "builders[0].builder" }, Paths(Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "builders": [ { } ] }""")));
		CollectionAssert.AreEqual(new[] { "catalogs[0].source" }, Paths(Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "catalogs": [ { } ] }""")));
	}

	[TestMethod]
	public void EmptyGlobs_AreIssues()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua", " " ], "exclude": [ "" ] } ], "builders": [ { "builder": "ngScripter", "triggers": [ "" ] } ] }""");

		CollectionAssert.AreEquivalent(new[] { "languages[0].include[1]", "languages[0].exclude[0]", "builders[0].triggers[0]" }, Paths(result));
	}

	[TestMethod]
	public void CatalogOfAnUnknownLanguage_IsAnIssue()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "catalogs": [ { "source": "ngReference", "language": "cobol" } ] }""");

		Assert.AreEqual("catalogs[0].language", result.Issues.Single().Path);
	}

	[TestMethod]
	public void CatalogOfAnUnknownSource_IsAnIssue()
	{
		ScriptEngineProfileReadResult result = Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ], "catalogs": [ { "source": "jsonTable" } ] }""");

		Assert.AreEqual("catalogs[0].source", result.Issues.Single().Path);
		StringAssert.Contains(result.Issues.Single().Message, "jsonTable");
	}

	[TestMethod]
	public void MalformedJsonAndWrongTypesAndUnknownProperties_AreOneIssue()
	{
		Assert.AreEqual("(file)", Read("not json").Issues.Single().Path);
		Assert.AreEqual("(file)", Read("[ ]").Issues.Single().Path);
		Assert.AreEqual("(file)", Read("null").Issues.Single().Path);
		Assert.AreEqual("id", Read("""{ "id": "" }""").Issues.Single().Path);
		Assert.AreEqual("id", Read("""{ "id": 5 }""").Issues.Single().Path);
		Assert.AreEqual("languages", Read("""{ "id": "x", "languages": "lua" }""").Issues.Single().Path);
		StringAssert.Contains(Read("""{ "id": "x", "colour": "red", "languages": [ ] }""").Issues.Single().Message, "colour");
	}

	[TestMethod]
	public void AnIntegrationNoRegistryKnows_IsAnIssue()
	{
		ScriptEngineProfileReadResult result = ScriptEngineProfileReader.CreateDefault().Read(ValidProfile);

		Assert.IsFalse(result.Succeeded);
		Assert.IsTrue(result.Issues.Any(static issue => issue.Path == "integration"), string.Join("; ", result.Issues));
	}

	[TestMethod]
	public void ReadFile_ReadsAFileAndReportsAMissingOne()
	{
		string path = Path.Combine(Path.GetTempPath(), "profile-" + Guid.NewGuid().ToString("N") + ".json");

		File.WriteAllText(path, ValidProfile);

		try
		{
			Assert.IsTrue(s_reader.ReadFile(path).Succeeded);
		}
		finally
		{
			File.Delete(path);
		}

		ScriptEngineProfileReadResult missing = s_reader.ReadFile(path);

		Assert.IsFalse(missing.Succeeded);
		Assert.AreEqual("(file)", missing.Issues.Single().Path);
	}

	[TestMethod]
	public void ReaderWithoutCatalogSources_KnowsTheBuiltInOnesAndReadsTheBundledProfiles()
	{
		var reader = new ScriptEngineProfileReader(BuiltInScriptLanguages.Create(), ScriptBuilderRegistry.BuiltInIds, integrations: [.. ScriptIntegrationRegistry.BuiltInIds, new ScriptIntegrationId("demo")]);

		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			ScriptEngineProfileReadResult result = BuiltInScriptEngineProfiles.Read(id, reader);

			Assert.IsTrue(result.Succeeded, $"{id}: {string.Join("; ", result.Issues)}");
		}

		Assert.IsTrue(reader.Read(ValidProfile).Succeeded);
	}

	[TestMethod]
	public void ReaderWithAnEmptyListOfCatalogSources_RejectsACatalogSource()
	{
		var reader = new ScriptEngineProfileReader(BuiltInScriptLanguages.Create(), ScriptBuilderRegistry.BuiltInIds, []);

		Assert.AreEqual("catalogs[0].source", reader.Read(ValidProfile).Issues.Single(issue => issue.Path.StartsWith("catalogs", StringComparison.Ordinal)).Path);
	}

	[TestMethod]
	public void ReaderUsesTheLanguagesAndBuildersItWasGiven()
	{
		var reader = new ScriptEngineProfileReader([], [new ScriptBuilderId("only")]);

		Assert.AreEqual("languages[0].language", reader.Read("""{ "id": "x", "languages": [ { "language": "lua", "include": [ "*.lua" ] } ] }""").Issues.Single().Path);
	}
}
