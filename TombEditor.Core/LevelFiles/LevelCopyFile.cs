using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor.LevelFiles;

/// <summary>
/// Writes a level to a file that does not become its file.
/// </summary>
public static class LevelCopyFile
{
    /// <summary>
    /// Writes the level as it is, on the UI thread. The copy finds the wads, the textures and the other files of the level from its own folder, as after a save under another name
    /// (<see cref="LevelFileMove"/>), and the level keeps its file and its paths.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="path">The full path of the copy. A file that is there is replaced.</param>
    public static void Write(Level level, string path)
    {
        // A backup reads the paths in the background, and must not see those of the copy.
        lock (level)
        {
            LevelFileMove move = LevelFileMove.Apply(level.Settings, path);

            try
            {
                Prj2Writer.SaveToPrj2(path, level);
            }
            finally
            {
                move.Revert();
            }
        }
    }
}
