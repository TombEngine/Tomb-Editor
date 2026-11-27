using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// A project source with fixed answers, so no test needs TombIDE.Shared or a project on disk.
/// </summary>
internal sealed class FakeProjectSource : IScriptingStudioProjectSource
{
	public string ProjectRoot { get; init; } = @"C:\Projects\Fake";

	public string DisplayName { get; init; } = "Fake";

	public string ScriptFolder { get; init; } = @"C:\Projects\Fake\Script";

	public string EngineFolder { get; init; } = @"C:\Projects\Fake\Engine";

	public string? EngineExecutable { get; init; } = @"C:\Projects\Fake\Engine\tomb4.exe";

	/// <summary>Gets the game of the project, from which the engine id and the profile id follow (the tests think in games).</summary>
	public TRVersion.Game GameVersion { get; init; } = TRVersion.Game.TR4;

	public string EngineId => TestEngines.IdOf(GameVersion);

	public string ScriptProfileId => TestEngines.ProfileOf(GameVersion);

	public Version? EngineVersion { get; init; }

	public string? MainScriptFile { get; init; } = @"C:\Projects\Fake\Script\Script.txt";

	public IReadOnlyList<string> GameLanguageNames { get; init; } = ["English"];

	public string? DefaultLanguageFile { get; init; } = @"C:\Projects\Fake\Script\English.txt";

	public string? PluginsFolder { get; init; }

	public IReadOnlyList<ScriptingLevelInfo> Levels { get; init; } = [];
}
