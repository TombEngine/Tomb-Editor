using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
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
		_provider?.Dispose();

		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	[TestMethod]
	public void TheDefaultAccountFile_IsInTheApplicationDataOfTheWindowsAccount_NotInTheInstallation()
	{
		string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

		StringAssert.StartsWith(StudioSettingsOptions.Default.AccountSettingsFile, appData);
		Assert.AreNotEqual(Path.GetDirectoryName(StudioSettingsOptions.Default.UserSettingsFile), Path.GetDirectoryName(StudioSettingsOptions.Default.AccountSettingsFile), "The two files are in different folders.");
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
	public async Task ABatchOfSettings_ThatNamesBothFiles_IsRefusedBeforeAnythingIsWritten_SoTheBatchStaysAllOrNone()
	{
		(SettingsService settings, string user, string account) = await CreateAsync();

		using (settings)
		{
			ArgumentException exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
				async () => await settings.SetValuesAsync([new SettingValue(StudioSettings.DocumentsAutoSave, true), new SettingValue(AgentSettings.AllowBuild, true)]));

			StringAssert.Contains(exception.Message, "agent.allow.build", "The message names the account setting.");
			StringAssert.Contains(exception.Message, "documents.autoSave", "The message names the installation setting.");
			Assert.IsFalse(settings.Get(StudioSettings.DocumentsAutoSave), "Nothing of the batch took effect.");
			Assert.IsFalse(settings.Get(AgentSettings.AllowBuild));
			Assert.IsFalse(File.Exists(user), "Nothing was written to the installation file.");
			Assert.IsFalse(File.Exists(account), "Nothing was written to the account file.");
		}
	}

	[TestMethod]
	public async Task ABatchOfSettings_OfOneOwner_IsWrittenInOneWriteToTheFileOfThatOwner()
	{
		(SettingsService settings, string user, string account) = await CreateAsync();

		using (settings)
		{
			SettingsWriteResult forAccount = await settings.SetValuesAsync([new SettingValue(AgentSettings.Enabled, true), new SettingValue(AgentSettings.AllowBuild, true)]);
			SettingsWriteResult forInstallation = await settings.SetValuesAsync([new SettingValue(StudioSettings.DocumentsAutoSave, true)]);

			Assert.IsTrue(forAccount.Succeeded, forAccount.Reason);
			Assert.IsTrue(forInstallation.Succeeded, forInstallation.Reason);
			Assert.IsTrue(settings.Get(AgentSettings.Enabled));
			Assert.IsTrue(settings.Get(AgentSettings.AllowBuild));
			Assert.IsTrue(settings.Get(StudioSettings.DocumentsAutoSave));
			StringAssert.Contains(File.ReadAllText(account), "agent.allow.build");
			StringAssert.Contains(File.ReadAllText(user), "documents.autoSave");
			Assert.IsFalse(File.ReadAllText(user).Contains("agent.", StringComparison.Ordinal), "The installation never holds an agent setting.");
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
	public async Task WithNoAccountFile_TheAgentBridgeCannotBeTurnedOn_AndNothingIsWrittenBesideTheInstallation()
	{
		(SettingsService settings, string user, string _) = await CreateAsync(accountFile: null);

		using (settings)
		{
			SettingsWriteResult result = await settings.SetAsync(AgentSettings.Enabled, true);
			SettingsWriteResult permission = await settings.SetAsync(AgentSettings.AllowBuild, true);

			Assert.IsFalse(result.Succeeded, "The write is refused.");
			Assert.IsFalse(permission.Succeeded);
			Assert.IsFalse(settings.Get(AgentSettings.Enabled), "The bridge stays off.");
			Assert.AreEqual(0, AgentSettings.CreateRule(settings).CommandIds.Count);
			Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(user)!, StudioSettingsOptions.AccountFileName)), "The installation folder never gets the account file.");

			_ = await settings.SetAsync(StudioSettings.DocumentsAutoSave, true);

			Assert.IsTrue(settings.Get(StudioSettings.DocumentsAutoSave), "Every other setting is kept as before.");
		}
	}

	[TestMethod]
	public void TheDefaultOptions_NeverFallBackToTheInstallation_WhenThereIsNoApplicationDataFolder()
	{
		var options = new StudioSettingsOptions(Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName));

		Assert.IsNull(options.AccountSettingsFile, "No account path is made up from the path of the user file.");
	}

	[TestMethod]
	public async Task ACorruptAccountFile_ReadsAsAllOff_AndKeepsTheReasonForTheUser()
	{
		(SettingsService settings, string _, string account) = await CreateAsync();

		using (settings)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(account)!);
			File.WriteAllText(account, "{ \"version\": 1, \"agent.enabled\": tru");

			await settings.ReloadAsync();

			Assert.IsFalse(settings.Get(AgentSettings.Enabled), "A file that cannot be read turns nothing on.");
			Assert.AreEqual(0, AgentSettings.CreateRule(settings).CommandIds.Count);
			Assert.IsNotNull(_provider!.GetRequiredService<AccountRoutedSettingsStore>().RejectionReason, "The reason is kept, so the user is told why the settings are off.");
		}
	}

	[TestMethod]
	public async Task AnAgentSettingThatAPersonAddedToTheFileOfTheInstallation_IsIgnoredWithAWarningThatNamesIt()
	{
		var capture = new CapturingLoggerProvider();

		(SettingsService settings, string user, string _) = await CreateAsync(userContent: "{ \"version\": 1, \"agent.enabled\": true }", capture: capture);

		using (settings)
		{
			Assert.IsFalse(settings.Get(AgentSettings.Enabled));
			Assert.IsTrue(
				capture.Entries.Any(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("agent.enabled", StringComparison.Ordinal) && entry.Message.Contains(user, StringComparison.OrdinalIgnoreCase)),
				"The log names the setting and the file: " + string.Join(" | ", capture.Entries.Select(static entry => entry.Message)));
		}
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

	private ServiceProvider? _provider;

	private async Task<(SettingsService Settings, string User, string Account)> CreateAsync(string? userContent = null, string? accountFile = "", CapturingLoggerProvider? capture = null)
	{
		string user = Path.Combine(_folder, "Configs", StudioSettingsOptions.UserFileName);
		string account = accountFile ?? string.Empty;

		// An empty name stands for the usual account file; null for an account that has none.
		if (accountFile == string.Empty)
			account = Path.Combine(_folder, "Account", StudioSettingsOptions.AccountFileName);

		if (userContent is not null)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(user)!);
			File.WriteAllText(user, userContent);
		}

		var services = new ServiceCollection();

		services.AddLogging(builder =>
		{
			if (capture is not null)
				_ = builder.AddProvider(capture);
		});
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddSingleton(new StudioSettingsOptions(user, AccountSettingsFile: accountFile is null ? null : account));
		services.AddStudioHosting().AddStudioProjectState().AddStudioSettings();

		ServiceProvider provider = _provider = services.BuildServiceProvider();
		var settings = new SettingsService(provider.GetRequiredService<ISettingsRegistry>(), provider.GetRequiredService<AccountRoutedSettingsStore>());

		await settings.ReloadAsync();

		return (settings, user, account);
	}
}
