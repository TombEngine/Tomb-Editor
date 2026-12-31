using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Makes a level the open level of the editor: the path that a new level, an opened or imported level file and a level of a batch build take. One for the program.
/// </summary>
public interface ILevelOpener
{
    /// <summary>
    /// Makes a level the open level. A level without rooms gets an empty room first. The action under way ends while the old level is still open, a level session is opened for
    /// the new level (which ends the session of the old one), and <see cref="LevelOpenedMessage"/> is sent. Then what the level brings is announced as changes of it, in this order:
    /// the selected room, the list of rooms, the camera that frames the room, the wads, the sound catalogs, the textures, the imported geometry and the file name. At the end the
    /// level is marked as saved.
    /// </summary>
    /// <param name="level">The level, loaded and checked by the caller. The level that is open already is left as it is.</param>
    /// <returns>The level session of the level.</returns>
    LevelSession Open(Level level);
}
