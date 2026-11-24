using System;
using System.IO;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Where the studio keeps the values of its settings.
/// </summary>
/// <param name="UserSettingsFile">The full path of the user file; the default is next to the other configuration files of the application.</param>
/// <param name="UserThemesFolder">The folder where the user drops VS Code colour theme files, or <see langword="null"/> for a <c>Themes</c> folder beside the user file.</param>
/// <param name="AccountSettingsFile">
/// The full path of the file of the settings that belong to the Windows account and never to the installation (the agent bridge, phase 10). <see langword="null"/> means that the account
/// has no such file: the settings stay off and cannot be turned on. It never falls back to the folder of the installation, which a portable or zipped TombIDE carries from one machine to
/// another (phase 10 part A review 12).
/// </param>
public sealed record StudioSettingsOptions(string UserSettingsFile, string? UserThemesFolder = null, string? AccountSettingsFile = null)
{
	/// <summary>
	/// The name of the account file in the application data folder of the Windows account.
	/// </summary>
	public const string AccountFileName = "AgentBridgeSettings.json";

	/// <summary>
	/// The name of the user file in the configuration folder.
	/// </summary>
	public const string UserFileName = "ScriptingStudioSettings.json";

	/// <summary>
	/// Gets the folder of the user's own colour themes.
	/// </summary>
	public string ThemesFolder => UserThemesFolder ?? Path.Combine(Path.GetDirectoryName(UserSettingsFile) ?? string.Empty, "Themes");

	/// <summary>
	/// Gets the options for the configuration folder of the application. The user file is next to the other configuration files of the installation, as before; the account file is in
	/// the application data folder of the Windows account (<c>%APPDATA%\TombIDE</c>), so a portable or zipped TombIDE never carries it and another account never shares it. An account
	/// that has no application data folder has no account file.
	/// </summary>
	public static StudioSettingsOptions Default { get; } = new(Path.Combine(DefaultPaths.ConfigsDirectory, UserFileName), AccountSettingsFile: FindAccountFile());

	private static string? FindAccountFile()
	{
		string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

		return string.IsNullOrWhiteSpace(appData) ? null : Path.Combine(appData, "TombIDE", AccountFileName);
	}
}
