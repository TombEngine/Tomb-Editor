namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Where the studio keeps the values of its settings.
/// </summary>
/// <param name="UserSettingsFile">The full path of the user file; the default is next to the other configuration files of the application.</param>
public sealed record StudioSettingsOptions(string UserSettingsFile)
{
	/// <summary>
	/// The name of the user file in the configuration folder.
	/// </summary>
	public const string UserFileName = "ScriptingStudioSettings.json";

	/// <summary>
	/// The name of the project file inside the state folder (<c>.tide</c>, plan T46).
	/// </summary>
	public const string ProjectFileName = "settings.json";

	/// <summary>
	/// Gets the options for the configuration folder of the application.
	/// </summary>
	public static StudioSettingsOptions Default { get; } = new(System.IO.Path.Combine(DefaultPaths.ConfigsDirectory, UserFileName));
}
