#nullable enable

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The recent level files of the user, kept in the user settings of the program (<c>RecentProjects</c>), at most <see cref="MaxCount"/> of them, the newest first.
/// </summary>
public sealed class RecentLevelFiles : IRecentLevelFiles
{
    /// <summary>The number of files that the list keeps.</summary>
    public const int MaxCount = 10;

    /// <summary>Gets the list of the user settings, for the callers that run without the container.</summary>
    public static RecentLevelFiles User { get; } = new();

    /// <inheritdoc />
    public void Add(string path)
    {
        var settings = Properties.Settings.Default;

        settings.RecentProjects ??= [];
        settings.RecentProjects.RemoveAll(file => file == path);
        settings.RecentProjects.Insert(0, path);

        if (settings.RecentProjects.Count > MaxCount)
            settings.RecentProjects.RemoveRange(MaxCount, settings.RecentProjects.Count - MaxCount);

        settings.Save();
    }

    /// <inheritdoc />
    public void Remove(string path)
    {
        var settings = Properties.Settings.Default;

        settings.RecentProjects?.RemoveAll(file => file == path);
        settings.Save();
    }
}
