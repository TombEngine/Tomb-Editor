namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Where the studio keeps the values of its settings.
/// </summary>
/// <param name="UserSettingsFile">The full path of the user file; the host chooses it, usually in its configuration folder.</param>
/// <param name="AgentSettingsFile">
/// The full path of the agent settings of the suite: the switch, auto mode and the commands of every tool, in a file of the Windows account that the other tools share. It never lives in
/// the folder of the installation, which a portable or zipped TombIDE carries from one machine to another.
/// </param>
public sealed record StudioSettingsOptions(string UserSettingsFile, string AgentSettingsFile)
{
	/// <summary>
	/// The name of the account file in which earlier versions kept the settings of the agent bridge.
	/// </summary>
	public const string EarlierAgentFileName = "AgentBridgeSettings.json";

	/// <summary>
	/// The name of the user file in the configuration folder.
	/// </summary>
	public const string UserFileName = "ScriptingStudioSettings.json";

	/// <summary>
	/// Gets the full path of the file in which an earlier version kept the settings of the agent bridge, which move into <see cref="AgentSettingsFile"/> once, or
	/// <see langword="null"/> when there is none to move.
	/// </summary>
	public string? EarlierAgentSettingsFile { get; init; }
}
