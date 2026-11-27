using Microsoft.Extensions.Logging;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Tests.Composition;

/// <summary>
/// The engine profile catalog (plan T17, T34): the project-level override of the bindings in <c>.tide\settings.json</c> (T46), and a test-only profile
/// that never ships.
/// </summary>
[TestClass]
public class ProfileCatalogTests
{
	private static string NewProject()
	{
		string root = Path.Combine(Path.GetTempPath(), "profile-catalog-tests", Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(Path.Combine(root, ".tide"));

		return root;
	}

	private static void WriteSettings(string root, string json)
		=> File.WriteAllText(Path.Combine(root, ".tide", "settings.json"), json);

	[TestMethod]
	public void TheBundledCatalog_DoesNotShipTheTestProfiles()
	{
		ScriptEngineProfileCatalog catalog = ScriptEngineProfileCatalog.CreateBundled();

		foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
		{
			string id = catalog.GetProfile(TestEngines.ProfileOf(game)).Id.Value;

			Assert.IsFalse(id.StartsWith("test", StringComparison.Ordinal), game + " maps to " + id);
		}
	}

	[TestMethod]
	public void ACatalogOfATestProfile_MapsEveryEngineToIt()
	{
		ScriptEngineProfileCatalog catalog = TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua);

		Assert.AreEqual(2, catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TR4)).Languages.Count);
		Assert.AreEqual(TestProfiles.IrisScriptAndLuaId, catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine)).Id);
	}

	[TestMethod]
	public void NoOverrideFile_LeavesTheProfileAsItIs()
	{
		string root = NewProject();

		try
		{
			ScriptEngineProfileCatalog catalog = ScriptEngineProfileCatalog.CreateBundled();

			Assert.AreEqual(catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine)), catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine), root));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void TheOverride_RemovesBindingsAndAddsOthersAfterTheProfileOnes()
	{
		string root = NewProject();

		try
		{
			// Comments and a trailing comma are fine: the file is edited by hand. Other keys of the settings file are none of the override's business.
			WriteSettings(root, """
				{
				  // experiment: classic script instead of Lua
				  "documents.autoSave": true,
				  "engine.bindings": {
				    "remove": [ "lua" ],
				    "add": [ { "language": "irisScript", "rootFolder": "Notes", "include": [ "**/*.txt" ], "options": { "dialect": "tr4" } }, ],
				  }
				}
				""");

			ScriptEngineProfile profile = ScriptEngineProfileCatalog.CreateBundled().GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine), root);

			LanguageBinding binding = profile.Languages.Single();

			Assert.AreEqual("irisScript", binding.Language.Value);
			Assert.AreEqual("Notes", binding.RootFolder);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void AnAddedBinding_AfterTheProfileOnes_NeverTakesAFileFromThem()
	{
		string root = NewProject();

		try
		{
			WriteSettings(root, """{ "engine.bindings": { "add": [ { "language": "irisScript", "rootFolder": ".", "include": [ "**/*.lua" ] } ] } }""");

			ScriptEngineProfile profile = ScriptEngineProfileCatalog.CreateBundled().GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine), root);
			var matcher = new ScriptEngineProfileMatcher(profile, Path.Combine(root, "Script"));

			Assert.AreEqual(2, profile.Languages.Count);
			Assert.AreEqual("lua", matcher.FindBinding(Path.Combine(root, "Script", "a.lua"))!.Language.Value);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	[TestMethod]
	public void ABrokenOverride_IsLoggedAndTheProfileAppliesAsItIs()
	{
		string root = NewProject();
		var logger = new RecordingLogger();

		try
		{
			ScriptEngineProfileCatalog catalog = ScriptEngineProfileCatalog.CreateBundled(logger);
			ScriptEngineProfile bundled = catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine));

			// Not JSON at all.
			WriteSettings(root, "{ this is not json");
			Assert.AreEqual(bundled, catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine), root));

			// A binding with a bad root, an unknown language and a name that the profile does not have.
			WriteSettings(root, """
				{ "engine.bindings": {
				    "remove": [ "nothing" ],
				    "add": [ { "language": "lua", "rootFolder": "..", "include": [ "**/*.lua" ] }, { "language": "cobol", "rootFolder": ".", "include": [ "*" ] } ] } }
				""");
			Assert.AreEqual(bundled, catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TombEngine), root));

			Assert.IsTrue(logger.Warnings.Count >= 4, string.Join(" | ", logger.Warnings));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	private sealed class RecordingLogger : ILogger
	{
		public List<string> Warnings { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> NullLogger.Instance.BeginScope(state);

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel >= LogLevel.Warning)
				Warnings.Add(formatter(state, exception));
		}
	}
}
