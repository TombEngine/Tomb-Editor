using System.Text.Json;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Engines.Building;
using TombLib.Scripting.Engines.Languages;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Engines;

[TestClass]
public class BuiltInScriptEngineProfilesTests
{
	private static readonly string[] s_expectedIds = ["ten", "tr2", "tr3", "tr4", "trng", "trngce", "trx"];

	private static readonly ScriptEngineProfileReader s_reader = ScriptEngineProfileReader.CreateDefault();

	private static ScriptEngineProfile Profile(string id)
	{
		ScriptEngineProfileReadResult result = BuiltInScriptEngineProfiles.Read(new ScriptEngineProfileId(id), s_reader);

		Assert.IsTrue(result.Succeeded, string.Join("; ", result.Issues));

		return result.Profile;
	}

	private static ScriptEngineProfileMatcher Matcher(string id)
		=> new(Profile(id), @"C:\Project\Script");

	private static string File(string relativePath)
		=> Path.Combine(@"C:\Project\Script", relativePath);

	[TestMethod]
	public void TheBundledProfiles_AreOneForEachEngine()
		=> CollectionAssert.AreEqual(s_expectedIds, BuiltInScriptEngineProfiles.Ids.Select(id => id.Value).ToArray());

	[TestMethod]
	public void EveryBundledProfile_ReadsAndValidates()
	{
		IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfileReadResult> all = BuiltInScriptEngineProfiles.ReadAll(s_reader);

		Assert.AreEqual(s_expectedIds.Length, all.Count);

		foreach ((ScriptEngineProfileId id, ScriptEngineProfileReadResult result) in all)
		{
			Assert.IsTrue(result.Succeeded, $"{id}: {string.Join("; ", result.Issues)}");
			Assert.AreEqual(id, result.Profile.Id, "The id of a profile is the name of its file.");
		}
	}

	[TestMethod]
	public void ABundledProfileThatDoesNotExist_IsAnIssue()
	{
		ScriptEngineProfileReadResult result = BuiltInScriptEngineProfiles.Read(new ScriptEngineProfileId("tr9"), s_reader);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("(file)", result.Issues.Single().Path);
	}

	[TestMethod]
	public void EveryBuilderIdOfEveryBundledProfile_Resolves()
	{
		var registry = new ScriptBuilderRegistry(() => new IrisScriptBuildSettings());
		string root = Path.GetTempPath();

		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			ScriptEngineProfile profile = Profile(id.Value);
			var workspace = new ScriptWorkspace(root, root, root, profile, new ScriptResourceLocator(AppContext.BaseDirectory));

			foreach (BuilderBinding binding in profile.Builders)
			{
				Assert.IsTrue(registry.IsRegistered(binding.BuilderId), $"{id}: {binding.BuilderId}");
				Assert.IsNotNull(registry.Create(binding.BuilderId, workspace), $"{id}: {binding.BuilderId}");
			}
		}
	}

	[TestMethod]
	public void EveryLanguageOfEveryBundledProfile_IsABuiltInLanguage()
	{
		HashSet<ScriptLanguageId> known = [.. BuiltInScriptLanguages.Create().Select(language => language.Id)];

		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			foreach (LanguageBinding binding in Profile(id.Value).Languages)
				Assert.IsTrue(known.Contains(binding.Language), $"{id}: {binding.Language}");
		}
	}

	[TestMethod]
	public void EveryBundledProfile_ReferencesTheSchemaThatShipsWithIt()
	{
		using Stream? schema = typeof(BuiltInScriptEngineProfiles).Assembly.GetManifestResourceStream("Schemas/engine-profile.schema.json");

		Assert.IsNotNull(schema);

		using JsonDocument document = JsonDocument.Parse(schema);
		HashSet<string> schemaProperties = [.. document.RootElement.GetProperty("properties").EnumerateObject().Select(property => property.Name)];

		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			using Stream stream = typeof(BuiltInScriptEngineProfiles).Assembly.GetManifestResourceStream($"Profiles/{id}.json")!;
			using JsonDocument profile = JsonDocument.Parse(stream, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

			Assert.AreEqual("../Schemas/engine-profile.schema.json", profile.RootElement.GetProperty("$schema").GetString(), id.Value);

			foreach (JsonProperty property in profile.RootElement.EnumerateObject())
				Assert.IsTrue(schemaProperties.Contains(property.Name), $"{id}: {property.Name} is not in the schema.");
		}
	}

	[TestMethod]
	public void EveryCatalogSourceOfEveryBundledProfile_IsABuiltInSource()
	{
		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			foreach (CatalogSource catalog in Profile(id.Value).Catalogs)
				CollectionAssert.Contains(ScriptCatalogSourceRegistry.BuiltInIds.ToArray(), catalog.SourceId, id.Value);
		}
	}

	[TestMethod]
	[DataRow("tr4", true)]
	[DataRow("trng", true)]
	[DataRow("trngce", true)]
	[DataRow("tr2", false)]
	[DataRow("tr3", false)]
	[DataRow("trx", false)]
	[DataRow("ten", false)]
	public void OnlyTheIrisScriptEnginesHaveTheNgReferenceCatalog(string id, bool expected)
	{
		CatalogSource[] catalogs = [.. Profile(id).Catalogs];

		if (!expected)
		{
			Assert.AreEqual(0, catalogs.Length);

			return;
		}

		Assert.AreEqual(IrisScriptIds.NgReferenceCatalogSourceId, catalogs.Single().SourceId);
		Assert.AreEqual(IrisScriptIds.Language, catalogs.Single().Language);
		Assert.IsNull(catalogs.Single().Options);
	}

	[TestMethod]
	public void Tr4_OwnsTextFilesWithTheTr4DialectAndBuildsWithTheInProcessTr4Builder()
	{
		ScriptEngineProfile profile = Profile("tr4");
		ScriptEngineProfileMatcher matcher = Matcher("tr4");
		var options = (IrisScriptOptions)new IrisScriptLanguage().ParseOptions(profile.Languages.Single().Options).Options!;

		Assert.AreEqual(IrisScriptDialect.Tr4, options.Dialect);
		Assert.AreEqual(IrisScriptIds.Language, matcher.FindBinding(File("Script.txt"))?.Language);
		Assert.AreEqual(IrisScriptIds.Language, matcher.FindBinding(File(@"Includes\More.txt"))?.Language);
		Assert.IsNull(matcher.FindBinding(File("notes.md")));
		Assert.AreEqual(IrisScriptIds.Tr4ScriptBuilder, profile.Builders.Single().BuilderId);
		Assert.IsTrue(matcher.IsRequiredFile(File("English.txt")));
	}

	[TestMethod]
	public void Trng_OwnsTextFilesWithTheTrngDialectAndBuildsOnSaveWithNgScripter()
	{
		ScriptEngineProfile profile = Profile("trng");
		ScriptEngineProfileMatcher matcher = Matcher("trng");
		var options = (IrisScriptOptions)new IrisScriptLanguage().ParseOptions(profile.Languages.Single().Options).Options!;

		Assert.AreEqual(IrisScriptDialect.Trng, options.Dialect);
		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, profile.Builders.Single().BuilderId);
		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, matcher.FindTriggeredBuilders(File("Script.txt")).Single().BuilderId);
		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, matcher.FindTriggeredBuilders(File(@"Includes\More.txt")).Single().BuilderId);
		Assert.IsTrue(matcher.IsRequiredFile(File("Script.txt")));
	}

	[TestMethod]
	public void Trngce_OwnsTextFilesLikeTrngAndLuaFilesBesideThem()
	{
		ScriptEngineProfile profile = Profile("trngce");
		ScriptEngineProfileMatcher matcher = Matcher("trngce");
		var options = (IrisScriptOptions)new IrisScriptLanguage().ParseOptions(profile.Languages.First(binding => binding.Language == IrisScriptIds.Language).Options).Options!;

		Assert.AreEqual(IrisScriptDialect.Trng, options.Dialect);
		Assert.AreEqual(IrisScriptIds.Language, matcher.FindBinding(File("Script.txt"))?.Language);
		Assert.AreEqual(LuaIds.Language, matcher.FindBinding(File("Script.lua"))?.Language);
		Assert.AreEqual(LuaIds.Language, matcher.FindBinding(File(@"Levels\Coastal.lua"))?.Language);
		Assert.AreEqual(IrisScriptIds.NgScripterBuilder, matcher.FindTriggeredBuilders(File("Script.txt")).Single().BuilderId);
		Assert.AreEqual(0, matcher.FindTriggeredBuilders(File("Script.lua")).Count);
		Assert.AreEqual(Profile("trng").IntegrationId, profile.IntegrationId);
	}

	[TestMethod]
	[DataRow("tr2", "gameFlow2")]
	[DataRow("tr3", "gameFlow3")]
	public void Tr2AndTr3_OwnTheTextFilesOfTheScriptFolderAndBuildWithGameFlow(string id, string builder)
	{
		ScriptEngineProfile profile = Profile(id);
		ScriptEngineProfileMatcher matcher = Matcher(id);

		Assert.AreEqual(GameFlowIds.Language, matcher.FindBinding(File("Script.txt"))?.Language);
		Assert.AreEqual(builder, profile.Builders.Single().BuilderId.Value);
		// A glob without a slash matches at any depth, so the example files of the presets belong to the language too.
		Assert.AreEqual(GameFlowIds.Language, matcher.FindBinding(File(@"CODE EXAMPLES\EXAMPLE CODE.txt"))?.Language);
		Assert.IsNull(matcher.FindBinding(File("Script.json5")));
		Assert.IsTrue(matcher.IsRequiredFile(File("English.txt")));
	}

	[TestMethod]
	public void Trx_OwnsJson5AndLuaInTheSameRootWithoutABuilder()
	{
		ScriptEngineProfile profile = Profile("trx");
		ScriptEngineProfileMatcher matcher = Matcher("trx");

		Assert.AreEqual(2, profile.Languages.Count);
		Assert.AreEqual(profile.Languages[0].Key.Root, profile.Languages[1].Key.Root);
		Assert.AreEqual(new ScriptLanguageId("trx"), matcher.FindBinding(File(@"tr2\gameflow.json5"))?.Language);
		Assert.AreEqual(LuaIds.Language, matcher.FindBinding(File(@"modules\timer.lua"))?.Language);
		Assert.AreEqual(0, profile.Builders.Count);
	}

	[TestMethod]
	public void Ten_OwnsLuaExceptTheBundledEngineScripts()
	{
		ScriptEngineProfileMatcher matcher = Matcher("ten");

		Assert.AreEqual(LuaIds.Language, matcher.FindBinding(File("Gameflow.lua"))?.Language);
		Assert.AreEqual(LuaIds.Language, matcher.FindBinding(File(@"Levels\Title.lua"))?.Language);
		Assert.IsNull(matcher.FindBinding(File(@"Engine\RingInventory\Inventory.lua")));
		Assert.IsTrue(matcher.IsRequiredFile(File("Strings.lua")));
		Assert.AreEqual(0, Profile("ten").Builders.Count);
	}

	[TestMethod]
	public void LanguagesWithNoDiagnosticsOfTheirOwnNeedNoOptionsFromTheProfile()
	{
		foreach (ScriptEngineProfileId id in BuiltInScriptEngineProfiles.Ids)
		{
			foreach (LanguageBinding binding in Profile(id.Value).Languages.Where(binding => binding.Language != IrisScriptIds.Language))
				Assert.IsNull(binding.Options, $"{id}: {binding.Language}");
		}
	}

	[TestMethod]
	public void Registry_KnowsTheFiveBuiltInBuilders()
	{
		var registry = new ScriptBuilderRegistry(() => new IrisScriptBuildSettings());

		CollectionAssert.AreEquivalent(
			new[] { "ngScripter", "ngCenter", "tr4Script", "gameFlow2", "gameFlow3" },
			ScriptBuilderRegistry.BuiltInIds.Select(id => id.Value).ToArray());
		Assert.IsFalse(registry.IsRegistered(new ScriptBuilderId("unknown")));
		Assert.IsNull(registry.Create(new ScriptBuilderId("unknown"), CreateWorkspace(Profile("trng"))));
	}

	[TestMethod]
	public void Registry_CreatesTheBuilderOfEachIdentifier()
	{
		var registry = new ScriptBuilderRegistry(() => new IrisScriptBuildSettings());
		ScriptWorkspace workspace = CreateWorkspace(Profile("trng"));

		Assert.IsInstanceOfType(registry.Create(IrisScriptIds.NgScripterBuilder, workspace), typeof(NgScripterBuilder));
		Assert.IsInstanceOfType(registry.Create(IrisScriptIds.NgCenterBuilder, workspace), typeof(NgCenterBuilder));
		Assert.IsInstanceOfType(registry.Create(IrisScriptIds.Tr4ScriptBuilder, workspace), typeof(Tr4ScriptBuilder));
		Assert.IsInstanceOfType(registry.Create(GameFlowIds.GameFlow2Builder, workspace), typeof(GameFlowBuilder));
		Assert.IsInstanceOfType(registry.Create(GameFlowIds.GameFlow3Builder, workspace), typeof(GameFlowBuilder));
	}

	[TestMethod]
	public void Registry_ReadsThePauseSettingOfTheGameFlowCompilerWhenItCreatesABuilder()
	{
		bool pause = false;
		var registry = new ScriptBuilderRegistry(() => new IrisScriptBuildSettings(), getPauseGameFlowCompiler: () => pause);
		ScriptWorkspace workspace = CreateWorkspace(Profile("tr2"));
		System.Reflection.FieldInfo field = typeof(GameFlowBuilder).GetField("_pauseCompiler", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

		Assert.AreEqual(false, field.GetValue(registry.Create(GameFlowIds.GameFlow2Builder, workspace)));

		pause = true;

		Assert.AreEqual(true, field.GetValue(registry.Create(GameFlowIds.GameFlow2Builder, workspace)));
	}

	[TestMethod]
	public void Registry_MapsNgScripterToNgCenterWhileTheNgCenterOptionIsSet()
	{
		bool useNgCenter = false;
		var registry = new ScriptBuilderRegistry(() => new IrisScriptBuildSettings(UseNgCenter: useNgCenter));
		ScriptWorkspace workspace = CreateWorkspace(Profile("trng"));

		Assert.IsTrue(registry.CanBuildOnSave(IrisScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(registry.Create(IrisScriptIds.NgScripterBuilder, workspace), typeof(NgScripterBuilder));

		useNgCenter = true;

		Assert.IsFalse(registry.CanBuildOnSave(IrisScriptIds.NgScripterBuilder));
		Assert.IsInstanceOfType(registry.Create(IrisScriptIds.NgScripterBuilder, workspace), typeof(NgCenterBuilder));
	}

	[TestMethod]
	public void BuiltInLanguages_AreTheFourLanguagesWithDistinctIds()
	{
		IReadOnlyList<IScriptLanguage> languages = BuiltInScriptLanguages.Create();

		CollectionAssert.AreEqual(
			new[] { "irisScript", "gameFlow", "trx", "lua" },
			languages.Select(language => language.Id.Value).ToArray());
	}

	private static ScriptWorkspace CreateWorkspace(ScriptEngineProfile profile)
	{
		string root = Path.GetTempPath();

		return new ScriptWorkspace(root, root, root, profile, new ScriptResourceLocator(AppContext.BaseDirectory));
	}
}
