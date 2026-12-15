using System.IO;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What the "generate script" section of the New Level and Import Level pages offers for an engine. The section is the same on both pages; what it offers comes from the
/// engine record, so no page asks which engine it is.
/// </summary>
/// <param name="Target">How a level is registered in the scripts of the engine; the page words the checkbox after it (a Lua file, an entry in <c>gameflow.json5</c>, a script section).</param>
/// <param name="DefaultAmbientSoundId">The ambient sound or track that the number field starts with.</param>
/// <param name="HasHorizon">Whether the engine has the horizon option.</param>
/// <param name="AudioFolder">The audio folder of the engine, relative to the engine folder, for the "Open Audio Folder" button.</param>
public sealed record LevelScriptSection(LevelScriptTarget Target, int DefaultAmbientSoundId, bool HasHorizon, string AudioFolder)
{
	/// <summary>
	/// Describes the section for an engine.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <returns>The section.</returns>
	public static LevelScriptSection For(EngineDefinition engine)
		=> new(engine.Levels.ScriptTarget, engine.Levels.AmbientSoundId, engine.Features.HorizonSetting, engine.Levels.AudioFolder);

	/// <summary>
	/// Gets the audio folder of a project: the folder that the page opens in the file explorer. It is the same on every page (the legacy import page always opened <c>audio</c>).
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The path of the folder.</returns>
	public static string AudioFolderOf(Project project)
		=> Path.Combine(project.EngineRoot, project.Engine.Levels.AudioFolder);

	/// <summary>
	/// Makes the request for the Scripting Studio to register a level in the scripts, from what the user chose on the page.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="dataFileName">The name of the data file without its extension.</param>
	/// <param name="ambientSoundId">The ambient sound or track.</param>
	/// <param name="horizon">Whether the horizon option is on; it is off when the engine has no such option.</param>
	/// <returns>The request.</returns>
	public ScriptRegistration Register(string levelName, string dataFileName, int ambientSoundId, bool horizon)
		=> new(levelName, dataFileName, ambientSoundId, HasHorizon && horizon);
}

/// <summary>
/// The request to the Scripting Studio to register a level in the scripts of its engine: the studio generates the script entry and the language string from it. It has the
/// values of the studio's level registration, which the host maps to it.
/// </summary>
/// <param name="LevelName">The name of the level.</param>
/// <param name="DataFileName">The name of the level data file, without its extension.</param>
/// <param name="AmbientSoundId">The ambient sound or track of the level.</param>
/// <param name="Horizon">Whether the level has a horizon.</param>
public sealed record ScriptRegistration(string LevelName, string DataFileName, int AmbientSoundId, bool Horizon);
