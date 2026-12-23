using TombEditor.Commands.LevelFiles;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The recent level files of a test: the containers of the tests register one, so a command that opens or saves a level never writes the list of the user.
/// </summary>
internal sealed class RecordedRecentLevelFiles : IRecentLevelFiles
{
    /// <summary>Gets the files that the commands added, in the order of the calls.</summary>
    public List<string> Files { get; } = [];

    /// <inheritdoc />
    public void Add(string path)
        => Files.Add(path);

    /// <inheritdoc />
    public void Remove(string path)
        => Files.Remove(path);
}
