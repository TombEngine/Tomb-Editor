using TombIDE.Fixtures;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Real <c>.prj2</c> files for the tests, made without the level editor: a simple level written by the code that the level editor uses. Nothing here needs a GPU.
/// </summary>
internal static class Prj2Fixtures
{
	/// <summary>
	/// Writes a simple level as a <c>.prj2</c> file, with the default game settings of the level editor.
	/// </summary>
	public static string Write(string path)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);

		Level level = Level.CreateSimpleLevel();

		level.Settings.LevelFilePath = path;
		Prj2Writer.SaveToPrj2(path, level);

		return path;
	}

	/// <summary>
	/// Adds data to a <c>.prj2</c> file that only a newer version of the level editor would know.
	/// </summary>
	public static void AddDataOfANewerVersion(string path)
	{
		byte[] level = File.ReadAllBytes(path);

		// A chunk is the length of its name, its name, the length of its data and its data. The list of the chunks ends with a zero.
		File.WriteAllBytes(path, [.. level[..^1], 5, .. "TeNew"u8, 1, 42, 0]);
	}

	/// <summary>
	/// Replaces the stand-in <c>.prj2</c> files of a fixture project with real ones.
	/// </summary>
	public static void WriteRealFilesFor(FixtureProject fixture)
	{
		foreach (FixtureLevel level in fixture.Levels)
			_ = Write(Path.Combine(fixture.Absolute(level.Folder), level.StartupFile ?? level.Name + ".prj2"));
	}

	/// <summary>
	/// Reads the settings of a <c>.prj2</c> file the way the resource list of the Level Manager does: the settings alone, with the lists of the wads and textures that they name.
	/// </summary>
	public static LevelSettings ReadSettingsOnly(string path)
	{
		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

		return Prj2Loader.LoadFromPrj2OnlySettings(path, stream);
	}

	/// <summary>
	/// Reads the settings of a <c>.prj2</c> file, without its wads and textures.
	/// </summary>
	public static LevelSettings ReadSettings(string path)
		=> Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None, new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true }).Settings;

	/// <summary>
	/// What the game settings of a <c>.prj2</c> file say, in the shape of the expected results: the level format and the paths relative to the project folder.
	/// </summary>
	public static (string LevelFormat, string GameDirectory, string GameExecutable, string ScriptDirectory, string GameLevelFileFolder) Describe(string path, FixtureProject fixture)
	{
		LevelSettings settings = ReadSettings(path);

		return (
			settings.GameVersion.ToString(),
			fixture.Relative(settings.MakeAbsolute(settings.GameDirectory)),
			fixture.Relative(settings.MakeAbsolute(settings.GameExecutableFilePath)),
			fixture.Relative(settings.MakeAbsolute(settings.ScriptDirectory)),
			fixture.Relative(Path.GetDirectoryName(settings.MakeAbsolute(settings.GameLevelFilePath)) ?? string.Empty));
	}
}
