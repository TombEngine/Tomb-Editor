using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.IO.Compression;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Automation;

/// <summary>
/// The "plugins changed" request of ProjectMaster (plan phase 9, replaces <c>ScriptEditor_ReloadSyntaxHighlighting</c>): installing, updating or removing a TRNG plugin makes the
/// Script Catalog list the mnemonics of the plugin, and the compiler diagnostics of the project follow the constants that the plugin defines. The plugins folder is not watched, so
/// without the request the studio would keep what it read at the start.
/// </summary>
[TestClass]
public class PluginsChangedTests
{
	private const string PluginScript = "<START_CONSTANTS>\r\nPLUGIN_DEMO_FLAG:$40 ; Demo remark\r\n<END>\r\n";

	private static string PresetPath => Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TRNG.zip");

	private static bool CatalogLists(ScriptCatalogViewModel catalog, string name)
		=> catalog.Categories.SelectMany(static category => category.Catalog.Rows).Any(row => row.Values.Contains(name));

	[TestMethod]
	public void AnInstalledPlugin_AppearsInTheScriptCatalog_AfterThePluginsChangedRequest() => WpfTestHost.RunAsync(async () =>
	{
		string plugins = Path.Combine(Path.GetTempPath(), "plugins-changed-tests", Guid.NewGuid().ToString("N"), "Plugins");

		try
		{
			Directory.CreateDirectory(Path.Combine(plugins, "Demo"));

			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: static studio => ZipFile.ExtractToDirectory(PresetPath, studio.Root),
				configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua)),
				pluginsFolder: plugins);

			var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();
			IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();

			await catalog.LoadAsync();

			Assert.IsTrue(catalog.IsLoaded);
			Assert.IsTrue(catalog.Categories.Count > 0, "The catalog lists the categories of the engine.");
			Assert.IsFalse(CatalogLists(catalog, "PLUGIN_DEMO_FLAG"));

			// The plugin manager installs a plugin: its script lands in the plugins folder, which no watcher reports.
			File.WriteAllText(Path.Combine(plugins, "Demo", "Plugin_Demo.script"), PluginScript);

			await requests.PluginsChangedAsync();

			Assert.IsTrue(CatalogLists(catalog, "PLUGIN_DEMO_FLAG"), "The mnemonics of the plugin are in the Script Catalog.");

			// The plugin is removed again: its constants go.
			File.Delete(Path.Combine(plugins, "Demo", "Plugin_Demo.script"));

			await requests.PluginsChangedAsync();

			Assert.IsFalse(CatalogLists(catalog, "PLUGIN_DEMO_FLAG"), "A removed plugin is no longer listed.");
		}
		finally
		{
			Directory.Delete(Path.GetDirectoryName(plugins)!, recursive: true);
		}
	});

	[TestMethod]
	public void TheCompilerDiagnostics_FollowTheConstantsOfAPlugin_AfterThePluginsChangedRequest() => WpfTestHost.RunAsync(async () =>
	{
		string plugins = Path.Combine(Path.GetTempPath(), "plugins-changed-tests", Guid.NewGuid().ToString("N"), "Plugins");

		try
		{
			Directory.CreateDirectory(Path.Combine(plugins, "Demo"));

			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: static studio =>
				{
					ZipFile.ExtractToDirectory(PresetPath, studio.Root);
					File.AppendAllText(Path.Combine(studio.Root, "Script", "Script.txt"), "\r\n[Level]\r\nName= Demo\r\nLevel= data\\demo,1\r\nSnow= PLUGIN_DEMO_FLAG\r\n");
				},
				configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua)),
				pluginsFolder: plugins);

			var rows = studio.Services.GetRequiredService<ProblemsViewModel>();
			IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();

			// The warm-up analysis runs when the project opens: the constant is unknown.
			await WpfTestHost.WaitUntilAsync(() => rows.Rows.Any(static row => row.Message.Contains("PLUGIN_DEMO_FLAG", StringComparison.Ordinal)), "the unknown constant is a problem");

			File.WriteAllText(Path.Combine(plugins, "Demo", "Plugin_Demo.script"), PluginScript);

			await requests.PluginsChangedAsync();

			// The analysis runs again with the plugin: the constant is known, so the problem about an unknown name goes (the compiler may still ask for the Plugin= line).
			await WpfTestHost.WaitUntilAsync(
				() => !rows.Rows.Any(static row => row.Message.Contains("neither a number nor a known name", StringComparison.Ordinal)),
				"the constant of the plugin is known");
		}
		finally
		{
			Directory.Delete(Path.GetDirectoryName(plugins)!, recursive: true);
		}
	});
}
