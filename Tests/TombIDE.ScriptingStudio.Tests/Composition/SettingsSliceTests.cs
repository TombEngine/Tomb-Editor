using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Composition;

[TestClass]
public class SettingsSliceTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void SetUp()
		=> _folder = Path.Combine(Path.GetTempPath(), "TombIdeStudioSettings", Path.GetRandomFileName());

	[TestCleanup]
	public void TearDown()
	{
		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	[TestMethod]
	public void TheRegistry_HoldsTheSettingsOfTheStudioCore_AndAutoSaveIsOffByDefault()
	{
		using ServiceProvider provider = BuildProvider();
		ISettingsRegistry registry = provider.GetRequiredService<ISettingsRegistry>();

		CollectionAssert.AreEqual(StudioSettings.All.Concat(EditorSettings.All).Concat(TombIDE.ScriptingStudio.Settings.FindWidgetSettings.All).Concat(TombIDE.ScriptingStudio.Agent.AgentSettings.All).Select(static descriptor => descriptor.Id).ToArray(), registry.Descriptors.Select(static descriptor => descriptor.Id).ToArray());
		Assert.IsTrue(registry.Descriptors.Any(static descriptor => descriptor.Id == "documents.autoSave") && registry.Descriptors.Any(static descriptor => descriptor.Id == "editor.fontSize"));
		Assert.IsFalse(StudioSettings.DocumentsAutoSave.Default, "Saving without being asked is off by default (plan T36).");
		Assert.IsTrue(StudioSettings.WorkbenchToolbarVisible.Default);
		Assert.AreSame(registry, provider.GetRequiredService<ISettingsRegistry>(), "One registry per application.");
	}

	[TestMethod]
	public void TheDeclarations_AreCompleteForTheGeneratedWindow()
	{
		foreach (SettingDescriptor descriptor in StudioSettings.All)
		{
			Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Category), descriptor.Id);
			Assert.IsTrue(descriptor.Title.Key.StartsWith("~TombIDE.Settings.", StringComparison.Ordinal), descriptor.Id);
			Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Title.English), descriptor.Id);
			Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Description.English), descriptor.Id);
		}

		Assert.AreEqual(StudioSettings.All.Count, StudioSettings.All.Select(static descriptor => descriptor.Id).Distinct(StringComparer.Ordinal).Count());
	}

	[TestMethod]
	public async Task ProjectScope_GetsItsOwnSettings_ThatReadTheUserFileAndTheProjectFile()
	{
		string root = Path.Combine(_folder, "Project");
		Directory.CreateDirectory(Path.Combine(root, ".tide"));
		File.WriteAllText(Path.Combine(root, ".tide", "settings.json"), """{ "futureModule.x": 1 }""");
		string user = Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName);
		Directory.CreateDirectory(Path.GetDirectoryName(user)!);
		File.WriteAllText(user, """{ "workbench.toolbar.visible": false }""");

		await using ServiceProvider provider = BuildProvider(user);
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource { ProjectRoot = root });
		AsyncServiceScope scope = ScopeOf(host);
		ISettings settings = scope.ServiceProvider.GetRequiredService<ISettings>();

		Assert.IsTrue(settings.Get(StudioSettings.WorkbenchToolbarVisible), "Nothing is read before the studio is mounted: the creation of the service touches no file.");
		Assert.AreSame(settings, scope.ServiceProvider.GetRequiredService<ISettings>());

		await scope.ServiceProvider.GetRequiredService<IEnumerable<IStudioStartupStep>>().Single().StartAsync(CancellationToken.None);

		Assert.IsFalse(settings.Get(StudioSettings.WorkbenchToolbarVisible), "The startup step read the user file.");
		Assert.AreEqual(Path.Combine(root, ".tide", "settings.json"), scope.ServiceProvider.GetRequiredService<ProjectSettingsStore>().FilePath, ignoreCase: true);
	}

	[TestMethod]
	public void Mounting_RunsTheStartupStepsWithoutWaiting_AndTheSettingsAnnounceTheirChange()
	{
		StaTest.Run(() =>
		{
			string user = Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName);
			Directory.CreateDirectory(Path.GetDirectoryName(user)!);
			File.WriteAllText(user, """{ "documents.autoSave": true }""");

			using ServiceProvider provider = BuildProvider(user);
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource { ProjectRoot = Path.Combine(_folder, "Project") });
			ISettings settings = ScopeOf(host).ServiceProvider.GetRequiredService<ISettings>();
			var changed = new List<string>();
			settings.SettingChanged += (_, e) => changed.Add(e.Id);
			_ = settings.Get(StudioSettings.DocumentsAutoSave);
			var container = new System.Windows.Controls.Border();
			var owner = new System.Windows.Window();

			host.Mount(container, owner);
			StaTest.Pump(((ScriptingStudioHost)host).Startup);

			Assert.IsTrue(settings.Get(StudioSettings.DocumentsAutoSave));
			CollectionAssert.AreEqual(new[] { "documents.autoSave" }, changed);

			StaTest.Pump(host.StopAsync());
		});
	}

	private ServiceProvider BuildProvider(string? userFile = null)
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddSingleton(new StudioSettingsOptions(userFile ?? Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName)));
		services.AddStudioHosting().AddStudioProjectState().AddStudioSettings();

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
	}

	private static AsyncServiceScope ScopeOf(IScriptingStudioHost host)
		=> (AsyncServiceScope)typeof(ScriptingStudioHost).GetField("_scope", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
}
