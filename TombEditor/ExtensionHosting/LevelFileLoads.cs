#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.LevelResources;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The files that an edit brings into the level. They are read before the edit is checked, off the UI thread, because a wad can take seconds.
/// </summary>
internal sealed class LevelFileLoads
{
    private readonly Level _level;
    private readonly LevelSettings _settings;
    private readonly List<Request> _requests = [];
    private readonly Dictionary<int, LoadedFile> _files = [];

    private LevelFileLoads(Level level)
    {
        _level = level;
        _settings = level.Settings.Clone();
    }

    /// <summary>Finds the files that an edit brings along. Call it on the UI thread.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="level">The level.</param>
    /// <returns>What to load, or <see langword="null"/> when there is nothing.</returns>
    public static LevelFileLoads? Find(LevelEdit edit, Level level)
    {
        if (!edit.Changes.Any(static change => change is AddLevelFile or ReplaceLevelFile))
            return null;

        var loads = new LevelFileLoads(level);

        foreach ((int index, LevelChange change) in edit.Changes.Index())
        {
            if (change is AddLevelFile added)
                loads.Add(index, added.Kind, added.Path, null);
            else if (change is ReplaceLevelFile replaced)
                loads.Add(index, replaced.Kind, replaced.Path, loads._settings.Textures.Find(texture => LevelTextures.IsFile(loads._settings, texture.Path, replaced.FileName)));
        }

        return loads;
    }

    /// <summary>Gets the path as the level stores it, relative to its folder when it can be.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="path">The full path, or one with variables.</param>
    /// <returns>The path, or <see langword="null"/> when it is neither.</returns>
    public static string? GetStoredPath(LevelSettings settings, string path)
    {
        if (path.StartsWith(LevelSettings.VariableBegin))
            return path;

        return Path.IsPathFullyQualified(path) ? settings.MakeRelative(path, VariableType.LevelDirectory) : null;
    }

    /// <summary>Tells whether the files were read for a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns><see langword="false"/> when another level was open then.</returns>
    public bool IsFor(Level level)
        => _level == level;

    /// <summary>Reads the files. It can run on any thread.</summary>
    public void Load()
    {
        foreach (Request request in _requests)
            _files[request.Change] = Load(request);
    }

    /// <summary>Gets the file that a change brings along.</summary>
    /// <param name="change">The index of the change.</param>
    /// <returns>The file, or <see langword="null"/> when the change names no path or a kind that is not read here.</returns>
    public LoadedFile? Get(int change)
        => _files.GetValueOrDefault(change);

    private void Add(int change, LevelFileKind kind, string path, LevelTexture? replaced)
    {
        if (kind is LevelFileKind.Texture or LevelFileKind.Wad or LevelFileKind.SoundCatalog && GetStoredPath(_settings, path) is { } stored)
            _requests.Add(new Request(change, kind, stored, replaced?.Convert512PixelsToDoubleRows ?? false, replaced?.ReplaceMagentaWithTransparency ?? true));
    }

    private LoadedFile Load(Request request)
    {
        string fullPath = _settings.MakeAbsolute(request.Path);

        switch (request.Kind)
        {
            case LevelFileKind.Wad:
                ReferencedWadLoader.LoadResult wad = ReferencedWadLoader.Load(_settings, [request.Path], new ProgressReporterSimple());

                return new LoadedFile(wad.Wads[0], fullPath, wad.SoundCatalogs.FirstOrDefault());

            case LevelFileKind.SoundCatalog:
                return new LoadedFile(new ReferencedSoundCatalog(_settings, request.Path), fullPath, null);

            default:
                return new LoadedFile(new LevelTexture(_settings, request.Path, request.SplitsWidePages, request.IsMagentaTransparent), fullPath, null);
        }
    }

    private sealed record Request(int Change, LevelFileKind Kind, string Path, bool SplitsWidePages, bool IsMagentaTransparent);
}

/// <summary>A file that was read for an edit.</summary>
/// <param name="Resource">The texture, the wad or the sound catalog, which has the error when the file could not be read.</param>
/// <param name="FullPath">The full path that was read.</param>
/// <param name="CatalogBeside">The sound catalog beside a wad, or <see langword="null"/>.</param>
internal sealed record LoadedFile(IReloadableResource Resource, string FullPath, ReferencedSoundCatalog? CatalogBeside);
