#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The recent level files of the user, kept in the settings (<see cref="UiStateSettings.RecentLevelFiles"/>), at most <see cref="MaxCount"/> of them, the newest first.
/// </summary>
public sealed class RecentLevelFiles : IRecentLevelFiles
{
    /// <summary>The number of files that the list keeps.</summary>
    public const int MaxCount = 10;

    private readonly ISettings _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecentLevelFiles"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public RecentLevelFiles(ISettings settings)
        => _settings = settings;

    /// <summary>Gets the files, the newest first.</summary>
    public IReadOnlyList<string> Files
        => _settings.Get(UiStateSettings.RecentLevelFiles);

    /// <inheritdoc />
    public void Add(string path)
    {
        Write(_settings, [path, .. Files.Where(file => file != path).Take(MaxCount - 1)]);
    }

    /// <inheritdoc />
    public void Remove(string path)
    {
        IReadOnlyList<string> files = Files;

        if (files.Contains(path))
            Write(_settings, [.. files.Where(file => file != path)]);
    }

    /// <summary>Empties the list.</summary>
    public void Clear()
        => Write(_settings, []);

    // The change is in force at once; the file is written behind it. An empty list leaves the file.
    private static void Write(ISettings settings, IReadOnlyList<string> files)
        => _ = files.Count == 0 ? settings.ResetAsync(UiStateSettings.RecentLevelFiles) : settings.SetAsync(UiStateSettings.RecentLevelFiles, files);
}
