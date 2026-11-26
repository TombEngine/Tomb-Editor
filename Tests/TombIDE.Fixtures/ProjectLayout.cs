namespace TombIDE.Fixtures;

/// <summary>
/// What an engine's project resolves to on disk: the files and folders that the engine code looks for. Every path is relative to the project folder;
/// <see cref="EngineRoot"/> is the empty string when the engine files are in the project folder itself.
/// </summary>
public sealed record ProjectLayout(
	string DataFileExtension,
	string EngineExecutable,
	string EngineExecutableFileName,
	string EngineRoot,
	string MainScript,
	string DefaultLanguageFile,
	string ScriptRoot,
	bool SupportsCustomScriptPaths,
	bool SupportsPlugins,
	string TrprojFileName,
	string Launcher,
	bool IsValid,
	string InstalledVersion);
