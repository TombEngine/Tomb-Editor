#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System.IO;
using System.Threading;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace WadTool.Services;

/// <summary>The reference level of the program, kept with the project that the configuration remembers.</summary>
public sealed class ReferenceLevelService : IReferenceLevelService
{
    private readonly Configuration _configuration;
    private readonly IMessenger _messenger;

    /// <summary>Initializes a new instance of the <see cref="ReferenceLevelService"/> class.</summary>
    /// <param name="configuration">The live configuration, which remembers the project.</param>
    /// <param name="messenger">The messenger of WadTool, on which a change of the level is announced.</param>
    public ReferenceLevelService(Configuration configuration, IMessenger messenger)
    {
        _configuration = configuration;
        _messenger = messenger;
    }

    /// <inheritdoc/>
    public Level? Level { get; private set; }

    /// <inheritdoc/>
    public Level Load(string path)
    {
        // The reporter writes what the loader reports to the log.
        var level = Prj2Loader.LoadFromPrj2(path, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });

        Replace(level);
        _configuration.Tool_ReferenceProject = path;

        return level;
    }

    /// <inheritdoc/>
    public bool LoadRememberedProject()
    {
        string path = _configuration.Tool_ReferenceProject;

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return false;

        Load(path);

        return true;
    }

    /// <inheritdoc/>
    public void Unload()
    {
        Replace(null);
        _configuration.Tool_ReferenceProject = string.Empty;
    }

    /// <summary>
    /// Makes a level the reference level, or unloads it, without changing the remembered project; a change is announced. <see cref="Load"/> and <see cref="Unload"/> go through it, and
    /// the tests use it to set a level that has no project file.
    /// </summary>
    /// <param name="level">The level, or <see langword="null"/> for none.</param>
    internal void Replace(Level? level)
    {
        Level? previous = Level;

        if (previous == level)
            return;

        Level = level;
        _messenger.Send(new ReferenceLevelChangedMessage(previous, level));
    }
}
