using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.IO.Compression;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The mixed-workspace suite (plan phase 6): a project whose profile binds two languages, IrisScript and Lua, the way the upcoming engine will. Both kinds of file open
/// with their own features, the Lua server starts with the first Lua document, the builders run in the order of the profile and by their triggers, one request edits both
/// languages as one undo step, both settings pages exist and the catalogs of the profile are in the Script Catalog. No test reads a single kind of workspace.
/// </summary>
[TestClass]
public class MixedWorkspaceTests
{
	private const string ScriptText = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Options]\r\nFPS=1\r\n";
	private const string LuaText = "Levels = {}\r\n";

	private static string PresetPath => Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TRNG.zip");

	internal static Task<StudioHarness> StartAsync(ScriptEngineProfile profile, List<LuaModuleTests.ProbeProvider> servers, bool preset = false, Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				if (preset)
				{
					ZipFile.ExtractToDirectory(PresetPath, studio.Root);
				}
				else
				{
					_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
				}

				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Levels.lua"), LuaText);
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(profile));
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var provider = new LuaModuleTests.ProbeProvider(binding.BindingRoot);

					servers.Add(provider);

					return provider;
				}));
				services.AddScoped<IScriptIntegrationFactory>(static provider => new IrisScriptLuaIntegration.Factory(provider.GetRequiredService<IDocumentSnapshotSource>()));

				configure?.Invoke(services);
			});

	internal static async Task<(ScriptEditorView Script, ScriptEditorView Lua)> OpenBothAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = DocumentSession.GetView(documents.Layout.ActiveTab)!;
		EditorTab lua = (await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Levels.lua")))!;

		return (script, DocumentSession.GetView(lua)!);
	}

	[TestMethod]
	public void BothKindsOfFile_OpenWithTheirOwnFeatures() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		(ScriptEditorView script, ScriptEditorView lua) = await OpenBothAsync(studio);

		Assert.AreEqual("irisScript", script.ScriptLanguage.Id.Value);
		Assert.IsNotNull(script.Features!.DocumentSymbols);
		Assert.IsNotNull(script.Features.DiagnosticsSource, "The TRNG dialect has the project analysis.");

		Assert.AreEqual("lua", lua.ScriptLanguage.Id.Value);
		Assert.AreSame(servers.Single(), lua.Features!.DocumentSynchronization, "A Lua file is served by the Lua provider, not by IrisScript.");
		Assert.AreNotSame(script.Features.Completion, lua.Features.Completion);
	});

	[TestMethod]
	public void TheLuaServer_IsGivenTheOpenLuaFile_AndNoIrisScriptFile() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		(ScriptEditorView script, ScriptEditorView lua) = await OpenBothAsync(studio);

		lua.Editor.Document.Insert(0, "-- typed\r\n");
		script.Editor.Document.Insert(0, "; typed\r\n");

		await WpfTestHost.WaitUntilAsync(() => servers.Single().DocumentLog.Any(static entry => entry.StartsWith("update Levels.lua -- typed", StringComparison.Ordinal)), "the Lua server to be given the typed Lua text");

		Assert.IsTrue(servers.Single().DocumentLog.Contains("open Levels.lua " + LuaText), "The Lua file was opened on the server with its text.");
		Assert.IsFalse(servers.Single().DocumentLog.Any(static entry => entry.Contains(".txt", StringComparison.Ordinal)), "No IrisScript file was reported to the Lua server.");
	});

	[TestMethod]
	public void TheLuaServer_StartsOnTheFirstLuaDocument_NotWithTheIrisScriptOnes() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"));

		Assert.AreEqual(0, servers.Count, "Script.txt and English.txt are IrisScript files: no Lua server.");

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Levels.lua"));

		Assert.AreEqual(1, servers.Count);
	});

	[TestMethod]
	public void Build_RunsTheBuildersOfTheProfileInOrder_AndByTheirTriggers() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.TwoBuilders, servers, preset: true);

		var build = studio.Services.GetRequiredService<BuildService>();
		var onSave = studio.Services.GetRequiredService<BuildOnSaveService>();
		var settings = studio.Services.GetRequiredService<ISettings>();

		BuildOutcome? outcome = await build.BuildAsync();

		Assert.IsNotNull(outcome);
		Assert.IsTrue(File.Exists(Path.Combine(studio.Root, "Engine", "Script.dat")), "The first builder ran and wrote its output.");
		Assert.IsFalse(outcome.Succeeded);
		Assert.IsTrue(outcome.Problems.Any(static problem => problem.Source == "GameFlow compiler"), "The second builder ran after the first succeeded: its failure is the problem of the build.");

		// By triggers: a save of a .txt file triggers the IrisScript builder, which can build on save; a .lua file triggers the GameFlow compiler, an external program that a save never starts.
		_ = await settings.SetAsync(IrisScriptSettings.BuildOnSave, true);
		await WpfTestHost.WaitUntilAsync(() => onSave.BuildsOnSave(Path.Combine(studio.ScriptFolder, "Script.txt"), DocumentSaveOrigin.User), "build on save is on for the script");

		Assert.IsFalse(onSave.BuildsOnSave(Path.Combine(studio.ScriptFolder, "Levels.lua"), DocumentSaveOrigin.User), "The builder of the .lua files cannot build on save, so that save builds nothing.");
	});

	[TestMethod]
	public void OneLevelRequest_EditsBothLanguages_AsOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		(ScriptEditorView script, ScriptEditorView lua) = await OpenBothAsync(studio);

		await requests.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 7, false));

		StringAssert.Contains(script.Editor.Text, "Name= Temple");
		StringAssert.Contains(lua.Editor.Text, "Levels[\"Temple\"] = true");
		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("Temple"));

		// One undo of either document undoes the request in both.
		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(script.DocumentUri!));

		Assert.AreEqual(ScriptText, script.Editor.Text);
		Assert.AreEqual(LuaText, lua.Editor.Text, "The Lua half of the request is in the same undo step.");
	});

	[TestMethod]
	public void BothSettingsPages_AreDescribedByTheModuleRegistry() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		var registry = studio.Services.GetRequiredService<ISettingsRegistry>();

		Assert.IsNotNull(registry.Find("irisScript.build.onSave"));
		Assert.IsNotNull(registry.Find("irisScript.sectionSeparators"));
		Assert.IsNotNull(registry.Find(LuaSettings.UseServer.Id));
	});

	[TestMethod]
	public void TheCatalogsOfTheProfile_AllAppearInTheScriptCatalog() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartAsync(TestProfiles.IrisScriptAndLua, servers);

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await WpfTestHost.WaitUntilAsync(() => catalog.Categories.Count >= 10, "the ten categories of the ngReference source of the profile", 30000);
	});
}
