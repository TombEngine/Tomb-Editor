using TombIDE.ScriptingStudio.Composition;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The engine profiles that only the tests know (plan phase 6): the ClassicScript and Lua stand-in for the upcoming engine, and a profile with two
/// Lua bindings. They are never shipped; a test hands them to a catalog that maps every engine to them.
/// </summary>
internal static class TestProfiles
{
	public static readonly ScriptEngineProfileId ClassicScriptAndLuaId = new("testClassicScriptLua");

	public static readonly ScriptEngineProfileId TwoLuaBindingsId = new("testTwoLua");

	private const string ClassicScriptAndLuaJson = """
		{
		  "id": "testClassicScriptLua",
		  "languages": [
		    { "language": "classicScript", "rootFolder": ".", "include": [ "**/*.txt" ], "options": { "dialect": "trng" } },
		    { "language": "lua", "rootFolder": ".", "include": [ "**/*.lua" ] }
		  ],
		  "builders": [
		    { "builder": "ngScripter", "triggers": [ "**/*.txt" ] }
		  ],
		  "requiredFiles": [ "Script.txt", "English.txt" ],
		  "catalogs": [ { "source": "ngReference", "language": "classicScript" } ]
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

	public static ScriptEngineProfile ClassicScriptAndLua => Read(ClassicScriptAndLuaJson);

	public static ScriptEngineProfile TwoLuaBindings => Read(TwoLuaBindingsJson);

	/// <summary>Gets a catalog that maps every engine to a test profile, so a harness project of any game version gets it.</summary>
	/// <param name="profile">The profile.</param>
	/// <returns>The catalog.</returns>
	public static ScriptEngineProfileCatalog CatalogOf(ScriptEngineProfile profile)
		=> new(new Dictionary<ScriptEngineProfileId, ScriptEngineProfile> { [profile.Id] = profile }, _ => profile.Id);

	private static ScriptEngineProfile Read(string json)
	{
		ScriptEngineProfileReadResult result = ScriptEngineProfileReader.CreateDefault().Read(json);

		return result.Profile ?? throw new InvalidOperationException("A test profile is invalid: " + string.Join("; ", result.Issues.Select(static issue => issue.Path + ": " + issue.Message)));
	}
}
