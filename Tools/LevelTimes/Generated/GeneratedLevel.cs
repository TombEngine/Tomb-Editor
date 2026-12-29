using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace LevelTimes.Generated;

/// <summary>
/// Writes a level of the size of a big custom level into a folder, with its textures, wads, sounds and models: every value comes from fixed formulas and seeds, so each run writes the same level.
/// </summary>
/// <remarks>The level is made for measuring the compilers. It is no level to play, and its mix of work is a guess of what real levels hold.</remarks>
internal static class GeneratedLevel
{
    /// <summary>Writes a level and all of its files.</summary>
    /// <param name="folder">The folder that gets a folder with the level and its files.</param>
    /// <param name="version">The game version of the level.</param>
    /// <param name="isLarge">Whether the level is the large one or the middle one.</param>
    /// <returns>The path of the .prj2 file.</returns>
    public static string Write(string folder, TRVersion.Game version, bool isLarge)
    {
        LevelRun.LoadCatalogs();

        LevelSize size = isLarge ? LevelSize.Large : LevelSize.Middle;
        string name = (isLarge ? "large-" : "middle-") + version;
        string path = Path.Combine(folder, name, name + ".prj2");
        var builder = new LevelBuilder(version);
        LevelSettings settings = builder.Level.Settings;

        folder = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.Combine(folder, "Game", "data"));
        settings.LevelFilePath = path;
        settings.GameDirectory = settings.MakeRelative(Path.Combine(folder, "Game"), VariableType.LevelDirectory);

        GeneratedPictures.AddTextures(builder.Level, folder, size);
        GeneratedWads.Add(settings, folder, size);
        GeneratedSounds.Add(settings, folder, size);

        List<RoomBuilder> rooms = GeneratedRooms.Add(builder, size);

        if (builder.Level.IsTombEngine)
            GeneratedModels.Add(settings, folder, rooms);

        Level level = builder.Build();
        GeneratedPictures.Paint(level);

        Prj2Writer.SaveToPrj2(path, level);
        return path;
    }
}
