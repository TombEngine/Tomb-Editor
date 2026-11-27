namespace TombIDE.Core.Engines;

/// <summary>
/// What a project of an engine can do beyond the common features.
/// </summary>
public sealed record EngineFeatures
{
	/// <summary>The engine has no optional features.</summary>
	public static readonly EngineFeatures None = new();

	/// <summary>The plugins folder, in the project folder, when the engine supports plugins; otherwise <see langword="null"/>.</summary>
	public string? PluginsFolder { get; init; }

	/// <summary>Whether the engine supports plugins.</summary>
	public bool SupportsPlugins => PluginsFolder is not null;

	/// <summary>How the plugins of the engine are made of files: what a plugin is called, where its name is, and where the files of an old install are. <see langword="null"/> for an engine without plugins.</summary>
	public PluginLayout? Plugins { get; init; }

	/// <summary>Whether a new level offers the horizon option.</summary>
	public bool HorizonSetting { get; init; }

	/// <summary>Whether the project settings offer a startup image (<c>load.bmp</c>).</summary>
	public bool StartupImage { get; init; }

	/// <summary>Whether the project settings offer an in-game logo (<c>data/uklogo.pak</c>).</summary>
	public bool InGameLogo { get; init; }

	/// <summary>The argument that launches the game in debug mode, or <see langword="null"/> when the engine has none.</summary>
	public string? DebugLaunchArgument { get; init; }

	/// <summary>Whether an optional FLEP component can be added to a new project.</summary>
	public bool Flep { get; init; }

	/// <summary>Whether the script folder of the engine is opened in a code editor, in the place where other engines show their plugins.</summary>
	public bool OpensScriptFolderInCodeEditor { get; init; }

	/// <summary>Whether the version number of the engine is shown; an engine with a constant version is shown by its name only.</summary>
	public bool ShowsVersionNumber { get; init; } = true;

	/// <summary>
	/// The compiled script that the game needs before it can start, relative to the engine folder, or <see langword="null"/> when the game reads the scripts
	/// directly.
	/// </summary>
	public string? CompiledScriptFile { get; init; }
}
