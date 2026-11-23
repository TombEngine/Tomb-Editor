using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The settings of the agent bridge belong to the Windows account (plan phase 10; phase 9 review finding 9): they are kept in the application data folder of the account, never in the
/// configuration folder of the installation, so a portable or zipped TombIDE does not carry them in and another account does not share them.
/// </summary>
[TestClass]
public class AgentAccountSettingsTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void Initialize()
		=> _folder = Path.Combine(Path.GetTempPath(), "agent-account-" + Guid.NewGuid().ToString("N"));

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	[TestMethod]
	public void TheDefaultAccountFile_IsInTheApplicationDataOfTheWindowsAccount_NotInTheInstallation()
	{
		string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

		StringAssert.StartsWith(StudioSettingsOptions.Default.AccountFile, appData);
		Assert.AreNotEqual(Path.GetDirectoryName(StudioSettingsOptions.Default.UserSettingsFile), Path.GetDirectoryName(StudioSettingsOptions.Default.AccountFile), "The two files are in different folders.");
	}

	[TestMethod]
	public async Task AnAgentSetting_IsWrittenToTheAccountFile_AndOtherSettingsToTheUserFile()
	{
		(SettingsService settings, string user, string account) = await CreateAsync();

		using (settings)
		{
			_ = await settings.SetAsync(AgentSettings.Enabled, true);
			_ = await settings.SetAsync(AgentSettings.AllowBuild, true);
			_ = await settings.SetAsync(StudioSettings.DocumentsAutoSave, true);

			Assert.IsTrue(settings.Get(AgentSettings.Enabled));
			Assert.IsTrue(settings.Get(AgentSettings.AllowBuild));

			string accountText = File.ReadAllText(account);
			string userText = File.ReadAllText(user);

			StringAssert.Contains(accountText, "agent.enabled");
			StringAssert.Contains(accountText, "agent.allow.build");
			Assert.IsFalse(accountText.Contains("documents.autoSave", StringComparison.Ordinal));
			Assert.IsFalse(userText.Contains("agent.", StringComparison.Ordinal), "The installation never holds an agent setting.");
			StringAssert.Contains(userText, "documents.autoSave");
		}
	}

	[TestMethod]
	public async Task AnAgentSettingInTheUserFileOfTheInstallation_IsIgnored_SoAZippedFolderCannotTurnTheBridgeOn()
	{
		(SettingsService settings, string user, string _) = await CreateAsync(userContent: "{ \"version\": 1, \"agent.enabled\": true, \"agent.allow.build\": true, \"agent.allow.proposeChange\": true }");

		using (settings)
		{
			await settings.ReloadAsync();

			Assert.IsFalse(settings.Get(AgentSettings.Enabled), "A value that came with the installation does not start the bridge.");
			Assert.IsFalse(settings.Get(AgentSettings.AllowBuild));
			Assert.AreEqual(0, AgentSettings.CreateRule(settings).CommandIds.Count, "No command is allowed.");
		}

		Assert.IsTrue(File.Exists(user));
	}

	[TestMethod]
	public async Task TheAccountFile_IsReadAgain_WhenItChangesOnDisk()
	{
		(SettingsService settings, string _, string account) = await CreateAsync();

		using (settings)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(account)!);
			File.WriteAllText(account, "{ \"version\": 1, \"agent.enabled\": true }");

			await settings.ReloadAsync();

			Assert.IsTrue(settings.Get(AgentSettings.Enabled));
		}
	}

	private async Task<(SettingsService Settings, string User, string Account)> CreateAsync(string? userContent = null)
	{
		string user = Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName);
		string account = Path.Combine(_folder, "Account", StudioSettingsOptions.AccountFileName);

		if (userContent is not null)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(user)!);
			File.WriteAllText(user, userContent);
		}

		var services = new ServiceCollection();

		services.AddLogging();
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddSingleton(new StudioSettingsOptions(user, AccountSettingsFile: account));
		services.AddStudioHosting().AddStudioProjectState().AddStudioSettings();

		ServiceProvider provider = services.BuildServiceProvider();
		var settings = new SettingsService(provider.GetRequiredService<ISettingsRegistry>(), provider.GetRequiredService<AccountRoutedSettingsStore>());

		await settings.ReloadAsync();

		return (settings, user, account);
	}
}
