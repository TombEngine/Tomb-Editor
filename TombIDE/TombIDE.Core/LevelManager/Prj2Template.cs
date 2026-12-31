using System.IO;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The <c>.prj2</c> file of a new level: a simple level with the settings of the engine of the project. What an engine needs comes from its record (the data file extension,
/// the texture packing, the Lua script of a level, the default wad); the level format is the one of <see cref="LevelFormats"/>.
/// </summary>
public static class Prj2Template
{
	private const string DefaultTexture = "Assets/Textures/" + PlaceholderTexture.FileName;

	/// <summary>
	/// Writes the <c>.prj2</c> file of a new level.
	/// </summary>
	/// <param name="prj2Path">The file to write; its folder is the folder of the level.</param>
	/// <param name="project">The project.</param>
	/// <param name="dataFileName">The name of the data file of the level, without its extension.</param>
	/// <exception cref="FileNotFoundException">The project has no engine executable.</exception>
	public static void Write(string prj2Path, Project project, string dataFileName)
	{
		EngineDefinition engine = project.Engine;
		string executable = project.FindEngineExecutable() ?? throw new FileNotFoundException("The project has no engine executable.");
		string engineRoot = project.EngineRoot;
		string dataFile = Path.Combine(engineRoot, "data", dataFileName + engine.DataFileExtension);

		Level level = Level.CreateSimpleLevel();
		LevelSettings settings = level.Settings;

		settings.LevelFilePath = prj2Path;
		settings.GameDirectory = settings.MakeRelative(engineRoot, VariableType.LevelDirectory);
		settings.GameExecutableFilePath = settings.MakeRelative(executable, VariableType.LevelDirectory);
		settings.ScriptDirectory = settings.MakeRelative(project.ScriptDirectory, VariableType.LevelDirectory);
		settings.GameLevelFilePath = settings.MakeRelative(dataFile, VariableType.LevelDirectory);

		LevelFormats.Apply(settings, engine);

		// The sounds of the project are in its Sounds folder, whichever folder the levels are in.
		settings.WadSoundPaths.Clear();
		settings.WadSoundPaths.Add(new WadSoundPath(settings.MakeRelative(Path.Combine(project.Root, "Sounds"), VariableType.LevelDirectory)));

		if (engine.Levels.TexturePacking is { } packing)
		{
			settings.AgressiveTexturePacking = packing.Aggressive;
			settings.TexturePadding = packing.Padding;
		}

		if (engine.Levels.LuaScriptFile is { } luaScript)
			settings.TenLuaScriptFile = luaScript;

		_ = settings.LoadDefaultSoundCatalog();

		if (engine.Levels.DefaultWad is { } wad && File.Exists(Path.Combine(project.Root, wad)))
			_ = settings.LoadWad(Path.Combine(project.Root, wad));

		AddDefaultTexture(settings, Path.Combine(project.Root, DefaultTexture));

		Prj2Writer.SaveToPrj2(prj2Path, level);
	}

	private static void AddDefaultTexture(LevelSettings settings, string texturePath)
	{
		if (!File.Exists(texturePath))
			return;

		settings.Textures.Add(new LevelTexture(settings, settings.MakeRelative(texturePath, VariableType.LevelDirectory)));

		var texture = new TextureArea { Texture = settings.Textures[0], TexCoord0 = new VectorInt2(0, 0) };

		texture.TexCoord1 = new VectorInt2(texture.Texture.Image.Width, 0);
		texture.TexCoord2 = new VectorInt2(texture.Texture.Image.Width, texture.Texture.Image.Height);
		texture.TexCoord3 = new VectorInt2(0, texture.Texture.Image.Height);
		settings.DefaultTexture = texture;
	}
}
