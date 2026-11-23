namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Where the studio keeps the values of its settings.
/// </summary>
/// <param name="UserSettingsFile">The full path of the user file; the default is next to the other configuration files of the application.</param>
/// <param name="UserThemesFolder">The folder where the user drops VS Code colour theme files, or <see langword="null"/> for a <c>Themes</c> folder beside the user file.</param>
public sealed record StudioSettingsOptions(string UserSettingsFile, string? UserThemesFolder = null)
{
	/// <summary>
	/// The name of the user file in the configuration folder.
	/// </summary>
	public const string UserFileName = "ScriptingStudioSettings.json";

	/// <summary>
	/// Gets the folder of the user's own colour themes.
	/// </summary>
	public string ThemesFolder => UserThemesFolder ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(UserSettingsFile) ?? string.Empty, "Themes");

	/// <summary>
	/// Gets the options for the configuration folder of the application.
	/// </summary>
	public static StudioSettingsOptions Default { get; } = new(System.IO.Path.Combine(DefaultPaths.ConfigsDirectory, UserFileName));
}
