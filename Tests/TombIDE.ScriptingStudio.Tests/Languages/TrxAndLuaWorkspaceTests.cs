using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows.Controls;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Languages.Trx;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The mixed-workspace suite on the TRX + Lua profile of the TR1X, TR2X and TR3X engines, and on a test-only profile with two Lua bindings (plan phase 6): each binding
/// has its own server and its own files, and nothing assumes the stub layout of Tomb Engine for TRX.
/// </summary>
[TestClass]
public class TrxAndLuaWorkspaceTests
{
	private const string GameFlow = "{\n    \"engine\": 2,\n    \"levels\": [],\n}\n";

	private static Task<StudioHarness> StartTrxAsync(List<LuaModuleTests.ProbeProvider> servers)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "gameflow.json5"), GameFlow);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "level1.lua"), "function OnStart() end\r\n");
			},
			configure: services => services.AddSingleton(new LuaServerOverride(binding =>
			{
				var provider = new LuaModuleTests.ProbeProvider(binding.BindingRoot);

				servers.Add(provider);

				return provider;
			})),
			gameVersion: TRVersion.Game.TR2X,
			mainScriptName: "gameflow.json5",
			hasLanguageFile: false);

	[TestMethod]
	public void ATrxProject_OpensTheJson5AndTheLuaFilesWithTheirOwnFeatures_WithoutALuarcFile() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartTrxAsync(servers);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView trx = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		Assert.AreEqual("trx", trx.ScriptLanguage.Id.Value);
		Assert.IsNotNull(trx.Features!.DocumentSymbols);
		Assert.AreEqual(0, servers.Count, "No Lua file is open, so no Lua server exists.");
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, ".luarc.json")), "The project has no .luarc.json: the server must start without one.");

		ScriptEditorView lua = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "level1.lua")))!;

		Assert.AreEqual("lua", lua.ScriptLanguage.Id.Value);
		Assert.AreEqual(1, servers.Count);
		Assert.AreSame(servers[0], lua.Features!.DocumentSynchronization);
		Assert.IsFalse(trx.Features.DocumentSynchronization is ILanguageServerFeatureProvider, "A TRX file is not served by the Lua server.");
	});

	[TestMethod]
	public void BothSettingsPagesOfTheTrxProfile_AreDescribed() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StartTrxAsync(servers);

		var registry = studio.Services.GetRequiredService<ISettingsRegistry>();

		Assert.IsNotNull(registry.Find(TrxSettings.AutoAddCommas.Id));
		Assert.IsNotNull(registry.Find(LuaSettings.UseServer.Id));
		Assert.IsNull(registry.Find("irisScript.build.onSave"), "A TRX project has no IrisScript binding, so no IrisScript page.");
	});

	[TestMethod]
	public void TwoLuaBindings_EachGetTheirOwnServer_StatusAndFiles() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Scripts"));
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Extras"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua"), "a = 1\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Extras", "b.lua"), "b = 2\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.TwoLuaBindings));
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var provider = new LuaModuleTests.ProbeProvider(binding.BindingRoot);

					servers.Add(provider);

					return provider;
				}));
			},
			mainScriptName: "missing.lua");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var registry = studio.Services.GetRequiredService<LanguageBindingRegistry>();

		ScriptEditorView a = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua")))!;

		Assert.AreEqual(1, servers.Count, "The first binding has its server; the second binding has none yet.");

		ScriptEditorView b = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Extras", "b.lua")))!;

		Assert.AreEqual(2, servers.Count);
		Assert.AreNotSame(a.Features!.DocumentSynchronization, b.Features!.DocumentSynchronization);
		Assert.AreEqual(Path.Combine(studio.ScriptFolder, "Scripts"), servers[0].Root.TrimEnd(Path.DirectorySeparatorChar));
		Assert.AreEqual(Path.Combine(studio.ScriptFolder, "Extras"), servers[1].Root.TrimEnd(Path.DirectorySeparatorChar));
		Assert.AreEqual(2, registry.Bindings.Count);
		Assert.AreNotSame(registry.FindBinding(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua")), registry.FindBinding(Path.Combine(studio.ScriptFolder, "Extras", "b.lua")), "Each file resolves to its own binding.");

		string[] segments = [.. studio.Services.GetRequiredService<StatusBarService>().Segments.Where(static segment => segment.Id.StartsWith("lua.server.", StringComparison.Ordinal)).Select(static segment => ((TextBlock)segment.Content).Text)];

		Assert.AreEqual(2, segments.Length, "One status segment for each server.");
		Assert.IsTrue(segments.Any(static text => text.Contains("Scripts", StringComparison.Ordinal)) && segments.Any(static text => text.Contains("Extras", StringComparison.Ordinal)), "The folder of a binding tells its segment apart.");
	});

	[TestMethod]
	public void TwoLuaBindings_KeepTheirProblemsApart_AndARestartOfOneKeepsTheOther() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Scripts"));
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Extras"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua"), "a = 1\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Scripts", "closedA.lua"), "a = 1\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Extras", "b.lua"), "b = 2\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Extras", "closedB.lua"), "b = 2\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.TwoLuaBindings));
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var provider = new LuaModuleTests.ProbeProvider(binding.BindingRoot);

					servers.Add(provider);

					return provider;
				}));
			},
			mainScriptName: "missing.lua");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua"));
		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Extras", "b.lua"));

		WorkspaceDiagnostic Report(string message)
			=> new(DiagnosticSeverity.Error, message, new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 1)));

		string[] Messages()
			=> [.. problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Select(static entry => entry.Message).Order(StringComparer.Ordinal)];

		await Task.Run(() => servers[0].RaiseWorkspaceDiagnosticsUpdated(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Scripts", "closedA.lua")), [Report("problem of A")]));
		await Task.Run(() => servers[1].RaiseWorkspaceDiagnosticsUpdated(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Extras", "closedB.lua")), [Report("problem of B")]));

		await WpfTestHost.WaitUntilAsync(() => Messages().Length == 2, "both bindings report");
		CollectionAssert.AreEqual(new[] { "problem of A", "problem of B" }, Messages(), "Each binding has its own list: the second report did not replace the first.");

		// A restart of the first binding removes its problems only.
		var binding = studio.Services.GetRequiredService<LanguageBindingRegistry>().FindBinding(Path.Combine(studio.ScriptFolder, "Scripts", "a.lua"))!;

		await binding.RecreateFeaturesAsync();

		CollectionAssert.AreEqual(new[] { "problem of B" }, Messages());
	});

	[TestMethod]
	public void TheLuaModule_NamesNoEngineAndNoEngineConstant_AndNoModuleReadsTheGameVersion() => ArchitectureSource.Check();
}

/// <summary>
/// The architecture rules of the language modules (plan T33, phase 6): the sources of <c>Languages</c> name no engine, and the Lua module names none of the constants of an engine
/// that it serves.
/// </summary>
internal static class ArchitectureSource
{
	// What an engine owns: the Lua module must not repeat any of it (T32, T33).
	private static readonly string[] s_engineConstants = ["TombEngine", "TEN.", ".API", "Gameflow.lua", "Strings.lua", "gameflow.json5", "Trx", "TRX", "TRVersion", "GameVersion", "Tomb1Main"];

	public static void Check()
	{
		string languages = Path.Combine(FindRepositoryRoot(), "TombIDE", "TombIDE.ScriptingStudio", "Languages");

		Assert.IsTrue(Directory.Exists(languages), languages);

		foreach (string file in Directory.EnumerateFiles(Path.Combine(languages, "Lua"), "*.cs", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(file);

			foreach (string constant in s_engineConstants)
				Assert.IsFalse(text.Contains(constant, StringComparison.Ordinal), $"{Path.GetFileName(file)} names '{constant}': the Lua module knows no engine.");
		}

		foreach (string file in Directory.EnumerateFiles(languages, "*.cs", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(file);

			Assert.IsFalse(text.Contains("TRVersion", StringComparison.Ordinal), $"{Path.GetFileName(file)} reads a game version: a module is not an engine (T33).");
		}
	}

	private static string FindRepositoryRoot()
	{
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
				return directory.FullName;
		}

		throw new InvalidOperationException("The repository root was not found.");
	}
}
