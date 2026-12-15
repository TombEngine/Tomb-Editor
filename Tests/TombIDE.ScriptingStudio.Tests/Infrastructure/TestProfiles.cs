using TombIDE.ScriptingStudio.Composition;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The engine profiles that only the tests know (plan phase 6): the IrisScript and Lua stand-in for the upcoming engine, and a profile with two
/// Lua bindings. They are never shipped; a test hands them to a catalog that maps every engine to them.
/// </summary>
internal static class TestProfiles
{
	public static readonly ScriptEngineProfileId IrisScriptAndLuaId = new("testIrisScriptLua");

	public static readonly ScriptEngineProfileId TwoLuaBindingsId = new("testTwoLua");

	private const string IrisScriptAndLuaJson = """
		{
		  "id": "testIrisScriptLua",
		  "languages": [
		    { "language": "irisScript", "rootFolder": ".", "include": [ "**/*.txt" ], "options": { "dialect": "trng" } },
		    { "language": "lua", "rootFolder": ".", "include": [ "**/*.lua" ] }
		  ],
		  "builders": [
		    { "builder": "ngScripter", "triggers": [ "**/*.txt" ] }
		  ],
		  "integration": "testIrisScriptLua",
		  "requiredFiles": [ "Script.txt", "English.txt" ],
		  "catalogs": [ { "source": "ngReference", "language": "irisScript" } ]
		}
		""";

	// A Lua project whose catalog names no language, so the Script Catalog serves every language of the project, Lua included.
	private const string LuaWithUnscopedCatalogJson = """
		{
		  "id": "testLuaCatalog",
		  "languages": [
		    { "language": "lua", "rootFolder": ".", "include": [ "**/*.lua" ] }
		  ],
		  "catalogs": [ { "source": "ngReference" } ]
		}
		""";

	private const string Tr4Json = """
		{
		  "id": "testTr4",
		  "languages": [
		    { "language": "irisScript", "rootFolder": ".", "include": [ "**/*.txt" ], "options": { "dialect": "tr4" } }
		  ],
		  "builders": [
		    { "builder": "tr4Script", "triggers": [ "**/*.txt" ] }
		  ],
		  "requiredFiles": [ "Script.txt", "English.txt" ]
		}
		""";

	private const string TwoLuaBindingsJson = """
		{
		  "id": "testTwoLua",
		  "languages": [
		    { "language": "lua", "rootFolder": "Scripts", "include": [ "**/*.lua" ] },
		    { "language": "lua", "rootFolder": "Extras", "include": [ "**/*.lua" ] }
		  ]
		}
		""";

	// Two builders, in order: the IrisScript compiler for the .txt files and the GameFlow compiler for the .lua files (it fails in a test project that has no GameFlow
	// compiler, which is what shows that it ran after the first). The profile is only for the order and the triggers of the builds, and names a GameFlow binding for the builder's root.
	private const string TwoBuildersJson = """
		{
		  "id": "testTwoBuilders",
		  "languages": [
		    { "language": "irisScript", "rootFolder": ".", "include": [ "**/*.txt" ], "options": { "dialect": "trng" } },
		    { "language": "lua", "rootFolder": ".", "include": [ "**/*.lua" ] },
		    { "language": "gameFlow", "rootFolder": ".", "include": [ "**/*.gameflow" ] }
		  ],
		  "builders": [
		    { "builder": "ngScripter", "triggers": [ "**/*.txt" ] },
		    { "builder": "gameFlow3", "triggers": [ "**/*.lua" ] }
		  ],
		  "requiredFiles": [ "Script.txt", "English.txt" ]
		}
		""";

	public static ScriptEngineProfile TwoBuilders => Read(TwoBuildersJson);

	public static ScriptEngineProfile IrisScriptAndLua => Read(IrisScriptAndLuaJson);

	public static ScriptEngineProfile TwoLuaBindings => Read(TwoLuaBindingsJson);

	public static ScriptEngineProfile LuaWithUnscopedCatalog => Read(LuaWithUnscopedCatalogJson);

	public static ScriptEngineProfile Tr4 => Read(Tr4Json);

	/// <summary>Gets a catalog that maps every engine to a test profile, so a harness project of any game version gets it.</summary>
	/// <param name="profile">The profile.</param>
	/// <returns>The catalog.</returns>
	public static ScriptEngineProfileCatalog CatalogOf(ScriptEngineProfile profile)
		=> new(new Dictionary<ScriptEngineProfileId, ScriptEngineProfile> { [profile.Id] = profile }, _ => profile.Id);

	private static ScriptEngineProfile Read(string json)
	{
		// The reader knows the test-only integration, which no shipped reader does.
		var reader = new ScriptEngineProfileReader(
			TombLib.Scripting.Engines.Languages.BuiltInScriptLanguages.Create(),
			TombLib.Scripting.Engines.Building.ScriptBuilderRegistry.BuiltInIds,
			ScriptCatalogSourceRegistry.BuiltInIds,
			[.. TombLib.Scripting.Engines.Integration.ScriptIntegrationRegistry.BuiltInIds, IrisScriptLuaIntegration.Id]);

		ScriptEngineProfileReadResult result = reader.Read(json);

		return result.Profile ?? throw new InvalidOperationException("A test profile is invalid: " + string.Join("; ", result.Issues.Select(static issue => issue.Path + ": " + issue.Message)));
	}
}
