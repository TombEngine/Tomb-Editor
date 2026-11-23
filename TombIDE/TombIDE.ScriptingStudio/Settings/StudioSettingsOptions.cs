namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Where the studio keeps the values of its settings.
/// </summary>
/// <param name="UserSettingsFile">The full path of the user file; the default is next to the other configuration files of the application.</param>
/// <param name="UserThemesFolder">The folder where the user drops VS Code colour theme files, or <see langword="null"/> for a <c>Themes</c> folder beside the user file.</param>
/// <param name="AccountSettingsFile">
/// The full path of the file of the settings that belong to the Windows account and never to the installation (the agent bridge, phase 10); <see langword="null"/> for a file beside the user file.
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
	public string ThemesFolder => UserThemesFolder ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(UserSettingsFile) ?? string.Empty, "Themes");

	/// <summary>
	/// Gets the full path of the account file.
	/// </summary>
	public string AccountFile => AccountSettingsFile ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(UserSettingsFile) ?? string.Empty, AccountFileName);

	/// <summary>
	/// Gets the options for the configuration folder of the application. The user file is next to the other configuration files of the installation, as before; the account file is in
	/// the application data folder of the Windows account (<c>%APPDATA%\TombIDE</c>), so a portable or zipped TombIDE never carries it and another account never shares it.
	/// </summary>
	public static StudioSettingsOptions Default { get; } = new(
		System.IO.Path.Combine(DefaultPaths.ConfigsDirectory, UserFileName),
		AccountSettingsFile: System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "TombIDE", AccountFileName));
}
