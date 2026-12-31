#nullable enable

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The list of the level files that the user opened or saved last, which the Open recent menu shows.
/// </summary>
public interface IRecentLevelFiles
{
    /// <summary>Puts a level file at the top of the list.</summary>
    /// <param name="path">The full path of the file.</param>
    void Add(string path);

    /// <summary>Takes a level file off the list.</summary>
    /// <param name="path">The full path of the file.</param>
    void Remove(string path);
}
