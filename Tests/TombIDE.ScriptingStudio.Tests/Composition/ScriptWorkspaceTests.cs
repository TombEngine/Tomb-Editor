using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombIDE.ScriptingStudio.Tests.Composition;

[TestClass]
public class ScriptWorkspaceTests
{
	private static readonly ScriptEngineProfileCatalog s_catalog = ScriptEngineProfileCatalog.CreateBundled();

	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	// The profile that the catalog picks for each engine, and the languages that profile binds, in order.
	private static readonly (TRVersion.Game Game, string Profile, string[] Languages)[] s_expected =
	[
		(TRVersion.Game.TR1, "trx", ["trx", "lua"]),
		(TRVersion.Game.TR2, "tr2", ["gameFlow"]),
		(TRVersion.Game.TR3, "tr3", ["gameFlow"]),
		(TRVersion.Game.TR4, "tr4", ["irisScript"]),
		(TRVersion.Game.TR5, "plain", []),
		(TRVersion.Game.TR1X, "trx", ["trx", "lua"]),
		(TRVersion.Game.TR2X, "trx", ["trx", "lua"]),
		(TRVersion.Game.TR3X, "trx", ["trx", "lua"]),
		(TRVersion.Game.TRNG, "trng", ["irisScript"]),
		(TRVersion.Game.TRNGCE, "trngce", ["irisScript", "lua"]),
		(TRVersion.Game.TombEngine, "ten", ["lua"])
	];

	[TestMethod]
	public void TheExpectationTable_CoversEveryEngine()
		=> CollectionAssert.AreEquivalent(Enum.GetValues<TRVersion.Game>(), s_expected.Select(static row => row.Game).ToArray());

	[TestMethod]
	public void EveryGameVersion_GetsAWorkspaceWithItsProfile()
	{
		var factory = new ScriptWorkspaceFactory(s_catalog, s_resources);

		foreach ((TRVersion.Game game, string profile, string[] languages) in s_expected)
		{
			ScriptWorkspace workspace = factory.Create(new FakeProjectSource { GameVersion = game });

			Assert.AreEqual(profile, workspace.Profile.Id.Value, game.ToString());
			CollectionAssert.AreEqual(languages, workspace.Profile.Languages.Select(static binding => binding.Language.Value).ToArray(), game.ToString());
		}
	}

	[TestMethod]
	public void Workspace_TakesTheFoldersAndTheExecutableFromTheSource()
	{
		var source = new FakeProjectSource
		{
			ProjectRoot = @"D:\Games\Mine",
			ScriptFolder = @"D:\Games\Mine\Custom Script",
			EngineFolder = @"D:\Games\Mine\Engine",
			EngineExecutable = @"D:\Games\Mine\Engine\tomb4.exe"
		};

		ScriptWorkspace workspace = new ScriptWorkspaceFactory(s_catalog, s_resources).Create(source);

		Assert.AreEqual(@"D:\Games\Mine", workspace.ProjectRoot);
		Assert.AreEqual(@"D:\Games\Mine\Custom Script", workspace.ScriptFolder);
		Assert.AreEqual(@"D:\Games\Mine\Engine", workspace.EngineFolder);
		Assert.AreEqual(@"D:\Games\Mine\Engine\tomb4.exe", workspace.EngineExecutable);
		Assert.AreSame(s_resources, workspace.Resources);
	}

	[TestMethod]
	public void Workspace_TheScriptFolderMayBeOutsideTheRootOrTheRootItself()
	{
		var factory = new ScriptWorkspaceFactory(s_catalog, s_resources);

		ScriptWorkspace outside = factory.Create(new FakeProjectSource { ProjectRoot = @"D:\Games\Mine", ScriptFolder = @"E:\Scripts" });
		ScriptWorkspace root = factory.Create(new FakeProjectSource { ProjectRoot = @"D:\Games\Mine", ScriptFolder = @"D:\Games\Mine" });

		Assert.AreEqual(@"E:\Scripts", outside.ScriptFolder);
		Assert.AreEqual(@"D:\Games\Mine", root.ScriptFolder);
		Assert.AreEqual(root.ProjectRoot, root.ScriptFolder);
	}

	[TestMethod]
	public void TrngWorkspace_HasThePluginsFolderOfTheProject_AndTr4OrTenHasNone()
	{
		var factory = new ScriptWorkspaceFactory(s_catalog, s_resources);

		// The host gives a plugins folder only for an engine that has plugins (TombIDE's adapter reads SupportsPlugins).
		ScriptWorkspace trng = factory.Create(new FakeProjectSource { GameVersion = TRVersion.Game.TRNG, PluginsFolder = @"C:\Projects\Fake\Plugins" });
		ScriptWorkspace tr4 = factory.Create(new FakeProjectSource { GameVersion = TRVersion.Game.TR4, PluginsFolder = null });
		ScriptWorkspace ten = factory.Create(new FakeProjectSource { GameVersion = TRVersion.Game.TombEngine, PluginsFolder = null });

		Assert.AreEqual(@"C:\Projects\Fake\Plugins", trng.PluginsFolder);
		Assert.IsNull(tr4.PluginsFolder);
		Assert.IsNull(ten.PluginsFolder);
	}

	[TestMethod]
	public void EveryMemberOfTheContract_IsClassified()
	{
		// Every member of the project source contract against what the factory fills: a member the factory reads is mapped to its workspace property; the others
		// are read by other consumers (state, window title, main script, strings, level requests). A new member fails here until it is classified.
		var mapped = new Dictionary<string, string>
		{
			[nameof(IScriptingStudioProjectSource.ProjectRoot)] = nameof(ScriptWorkspace.ProjectRoot),
			[nameof(IScriptingStudioProjectSource.ScriptFolder)] = nameof(ScriptWorkspace.ScriptFolder),
			[nameof(IScriptingStudioProjectSource.EngineFolder)] = nameof(ScriptWorkspace.EngineFolder),
			[nameof(IScriptingStudioProjectSource.EngineExecutable)] = nameof(ScriptWorkspace.EngineExecutable),
			[nameof(IScriptingStudioProjectSource.PluginsFolder)] = nameof(ScriptWorkspace.PluginsFolder),
			[nameof(IScriptingStudioProjectSource.EngineVersion)] = nameof(ScriptWorkspace.EngineVersion),
			[nameof(IScriptingStudioProjectSource.ScriptProfileId)] = nameof(ScriptWorkspace.Profile)
		};

		string[] otherConsumers =
		[
			nameof(IScriptingStudioProjectSource.DisplayName),
			nameof(IScriptingStudioProjectSource.EngineId),
			nameof(IScriptingStudioProjectSource.MainScriptFile),
			nameof(IScriptingStudioProjectSource.GameLanguageNames),
			nameof(IScriptingStudioProjectSource.DefaultLanguageFile),
			nameof(IScriptingStudioProjectSource.Levels)
		];

		string[] members = [.. typeof(IScriptingStudioProjectSource).GetProperties().Select(static property => property.Name)];
		string[] workspaceProperties = [.. typeof(ScriptWorkspace).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(static property => property.Name)];

		CollectionAssert.AreEquivalent(members, mapped.Keys.Concat(otherConsumers).ToArray());

		foreach (string target in mapped.Values)
			CollectionAssert.Contains(workspaceProperties, target);
	}

	[TestMethod]
	public void ProjectScope_ResolvesTheWorkspaceOfItsProject()
	{
		var services = new ServiceCollection();
		services.AddStudioHosting().AddStudioWorkspace();
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource { GameVersion = TRVersion.Game.TRNG, DisplayName = "Mine" });

		var scopeField = typeof(ScriptingStudioHost).GetField("_scope", BindingFlags.NonPublic | BindingFlags.Instance)!;
		var scope = (AsyncServiceScope)scopeField.GetValue(host)!;
		ScriptWorkspace workspace = scope.ServiceProvider.GetRequiredService<ScriptWorkspace>();

		Assert.AreEqual("trng", workspace.Profile.Id.Value);
		Assert.AreSame(workspace, scope.ServiceProvider.GetRequiredService<ScriptWorkspace>());
		Assert.ThrowsException<InvalidOperationException>(() => provider.GetRequiredService<ScriptWorkspace>());
	}

	[TestMethod]
	public void TheCatalog_ServesEveryProfileThatAHostNames_AndTheNameOfNoneIsPlain()
	{
		foreach (string id in new[] { "ten", "tr2", "tr3", "tr4", "trng", "trngce", "trx" })
			Assert.AreEqual(id, s_catalog.GetProfile(id).Id.Value, id);

		Assert.AreEqual("plain", s_catalog.GetProfile("plain").Id.Value);
		Assert.AreEqual("plain", s_catalog.GetProfile(string.Empty).Id.Value, "A host that names no profile gets the plain one.");
		Assert.ThrowsException<InvalidOperationException>(() => s_catalog.GetProfile("no-such-profile"));
	}

	[TestMethod]
	public void TheTrngAndTr4Profiles_BindIrisScriptWithTheirDialect()
	{
		LanguageBinding trng = s_catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TRNG)).Languages.Single();
		LanguageBinding tr4 = s_catalog.GetProfile(TestEngines.ProfileOf(TRVersion.Game.TR4)).Languages.Single();

		Assert.AreEqual(IrisScriptIds.Language, trng.Language);
		Assert.AreEqual(IrisScriptIds.Language, tr4.Language);
		Assert.AreEqual("tr4", tr4.Options?.GetProperty("dialect").GetString());
		Assert.AreEqual("trng", trng.Options?.GetProperty("dialect").GetString());
	}
}
