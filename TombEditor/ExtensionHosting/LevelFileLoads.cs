#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.LevelResources;
using TombLib;
using TombLib.GeometryIO;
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

    // The textures as the changes before the one that is looked at leave them.
    private readonly List<Page> _pages;

    private LevelFileLoads(Level level)
    {
        _level = level;
        _settings = level.Settings.Clone();
        _pages = [.. _settings.Textures.Select(static texture => new Page(texture.Path, texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency) { Content = texture.Image })];
    }

    /// <summary>
    /// Finds the files that an edit brings along. Call it on the UI thread, and again after the files were read: the user works on meanwhile, and what an edit does not name has to be as the level has it then.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="level">The level.</param>
    /// <param name="read">What was read for the edit already, or <see langword="null"/>.</param>
    /// <returns>What to load, <paramref name="read"/> when this is still what the edit needs, or <see langword="null"/> when there is nothing.</returns>
    public static LevelFileLoads? Find(LevelEdit edit, Level level, LevelFileLoads? read = null)
    {
        if (!edit.Changes.Any(static change => change is AddLevelFile or ReplaceLevelFile or ChangeTexture))
            return null;

        var loads = new LevelFileLoads(level);

        foreach ((int index, LevelChange change) in edit.Changes.Index())
        {
            switch (change)
            {
                case AddLevelFile { Kind: LevelFileKind.Texture } added when loads.GetStoredPath(added.Path) is { } stored:
                    var page = new Page(stored, SplitsWidePages: false, IsMagentaTransparent: true) { Content = loads.FindContent(LevelFileKind.Texture, stored) };

                    loads.Add(index, LevelFileKind.Texture, page);
                    loads._pages.Add(page);
                    break;

                case ReplaceLevelFile { Kind: LevelFileKind.Texture } replaced when loads.FindPage(replaced.FileName) is int place && loads.GetStoredPath(replaced.Path) is { } stored:
                    loads._pages[place] = loads._pages[place] with { Path = stored, Content = loads.FindContent(LevelFileKind.Texture, stored) };
                    loads.Add(index, LevelFileKind.Texture, loads._pages[place]);
                    break;

                case RemoveLevelFile { Kind: LevelFileKind.Texture } removed when loads.FindPage(removed.FileName) is int place:
                    loads._pages.RemoveAt(place);
                    break;

                case AddLevelFile { Kind: LevelFileKind.Wad or LevelFileKind.SoundCatalog } added when loads.GetStoredPath(added.Path) is { } stored:
                    loads.Add(index, added.Kind, new Page(stored, false, false) { Content = loads.FindContent(added.Kind, stored) });
                    break;

                case AddLevelFile { Kind: LevelFileKind.ImportedGeometry } added when FindImportSettings(added.Preset) is not null && (added.Scale is not { } scale || IsScale(scale)) && loads.GetStoredPath(added.Path) is { } stored:
                    loads.Add(index, added.Kind, new Page(stored, false, false) { Preset = added.Preset, Scale = added.Scale, Name = added.Name });
                    break;

                case ReplaceLevelFile { Kind: LevelFileKind.Wad or LevelFileKind.SoundCatalog } replaced when loads.GetStoredPath(replaced.Path) is { } stored:
                    loads.Add(index, replaced.Kind, new Page(stored, false, false) { Content = loads.FindContent(replaced.Kind, stored) });
                    break;

                case ChangeTexture changed when loads.FindPage(changed.FileName) is int place:
                    loads._pages[place] = loads.Add(index, changed.Settings, loads._pages[place]);
                    break;
            }
        }

        if (loads._requests.Count == 0)
            return null;

        return read is not null && read._requests.SequenceEqual(loads._requests) ? read : loads;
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

    /// <summary>Finds the settings for the import of a model.</summary>
    /// <param name="preset">Their name, or <see langword="null"/> for the first ones.</param>
    /// <returns>The settings, or <see langword="null"/> when none have the name.</returns>
    public static IOGeometrySettings? FindImportSettings(string? preset)
        => IOSettingsPresets.GeometryImportSettingsPresets.Find(known => preset is null || known.Name == preset)?.Settings;

    /// <summary>Tells whether a model can have a scale.</summary>
    /// <param name="scale">The scale.</param>
    /// <returns><see langword="false"/> for 0, a number below and one that is not finite.</returns>
    public static bool IsScale(float scale)
        => float.IsFinite(scale) && scale > 0.0f;

    /// <summary>Tells whether the files were read for a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns><see langword="false"/> when another level was open then.</returns>
    public bool IsFor(Level level)
        => _level == level;

    /// <summary>Reads the files. It can run on any thread.</summary>
    public void Load()
    {
        foreach (Request request in _requests)
            _files[request.Change] = Load(request) with { BumpMap = request.FullBumpFile is { } bumpFile ? LoadPicture(bumpFile) : null };
    }

    /// <summary>Gets the file that a change brings along.</summary>
    /// <param name="change">The index of the change.</param>
    /// <returns>The file, or <see langword="null"/> when the change names no path or a kind that is not read here.</returns>
    public LoadedFile? Get(int change)
        => _files.GetValueOrDefault(change);

    private string? GetStoredPath(string path)
        => GetStoredPath(_settings, path);

    private int? FindPage(string fileName)
        => _pages.FindIndex(page => LevelTextures.IsFile(_settings, page.Path, fileName)) is >= 0 and int index ? index : null;

    // The edit can bring along a file that the level has already.
    private object? FindContent(LevelFileKind kind, string stored)
    {
        string path = _settings.MakeAbsolute(stored);

        return kind switch
        {
            LevelFileKind.Texture => _settings.Textures.Find(texture => LevelTextures.IsFile(_settings, texture.Path, path))?.Image,
            LevelFileKind.Wad => _settings.Wads.Find(wad => LevelTextures.IsFile(_settings, wad.Path, path))?.Wad,
            LevelFileKind.SoundCatalog => _settings.SoundCatalogs.Find(catalog => LevelTextures.IsFile(_settings, catalog.Path, path))?.Sounds,
            _ => null
        };
    }

    // The picture is read again only when it changes with the settings.
    private Page Add(int change, TextureSettings settings, Page page)
    {
        Page next = page with { SplitsWidePages = settings.SplitsWidePages ?? page.SplitsWidePages, IsMagentaTransparent = settings.IsMagentaTransparent ?? page.IsMagentaTransparent };
        string? bumpFile = settings.BumpFile is { Length: > 0 } file ? GetStoredPath(file) : null;

        if (next != page || bumpFile is not null)
            Add(change, next != page ? LevelFileKind.Texture : null, next, bumpFile);

        return next;
    }

    private void Add(int change, LevelFileKind? kind, Page page, string? bumpFile = null)
        => _requests.Add(new Request(change, kind, page, _settings.MakeAbsolute(page.Path), bumpFile is null ? null : _settings.MakeAbsolute(bumpFile)));

    private LoadedFile Load(Request request)
    {
        // Only textures without a file have no path, and no change can name these.
        string path = request.Page.Path!;

        switch (request.Kind)
        {
            case LevelFileKind.Wad:
                ReferencedWadLoader.LoadResult wad = ReferencedWadLoader.Load(_settings, [path], new ProgressReporterSimple());

                return new LoadedFile(wad.Wads[0], request.FullPath, wad.SoundCatalogs.FirstOrDefault());

            case LevelFileKind.SoundCatalog:
                return new LoadedFile(new ReferencedSoundCatalog(_settings, path), request.FullPath, null);

            case LevelFileKind.ImportedGeometry:
                var model = new ImportedGeometry();

                // Only a name that has settings asks for a file.
                var info = new ImportedGeometryInfo(path, FindImportSettings(request.Page.Preset)!);

                info.Scale = request.Page.Scale ?? info.Scale;
                info.Name = request.Page.Name ?? info.Name;
                _settings.ImportedGeometryUpdate(model, info);

                return new LoadedFile(model, request.FullPath, null);

            case LevelFileKind.Texture:
                return new LoadedFile(new LevelTexture(_settings, path, request.Page.SplitsWidePages, request.Page.IsMagentaTransparent), request.FullPath, null);

            default:
                return new LoadedFile(null, request.FullPath, null);
        }
    }

    private static LoadedPicture LoadPicture(string path)
    {
        try
        {
            return new LoadedPicture(path, ImageC.FromFile(path).Size, null);
        }
        catch (Exception exception)
        {
            return new LoadedPicture(path, VectorInt2.Zero, exception.Message);
        }
    }

    // A file as the level has it: the path that is stored, and how a texture shows its picture.
    private sealed record Page(string? Path, bool SplitsWidePages, bool IsMagentaTransparent)
    {
        // The picture, the wad or the sounds that the level has of the file, or none for a file that it does not have. After the file was loaded again it is another one, and what was read before is old.
        public object? Content { get; init; }

        // The name of the settings for the import of a model.
        public string? Preset { get; init; }

        // The scale of a model in place of that of its settings.
        public float? Scale { get; init; }

        // The name of a model in place of that of its file.
        public string? Name { get; init; }
    }

    // Without a kind, only the picture with the bumps is read.
    private sealed record Request(int Change, LevelFileKind? Kind, Page Page, string FullPath, string? FullBumpFile);
}

/// <summary>A file that was read for an edit.</summary>
/// <param name="Resource">The texture, the wad, the sound catalog or the model, which has the error when the file could not be read, or <see langword="null"/> when only a picture with bumps was read.</param>
/// <param name="FullPath">The full path that was read.</param>
/// <param name="CatalogBeside">The sound catalog beside a wad, or <see langword="null"/>.</param>
internal sealed record LoadedFile(IReloadableResource? Resource, string FullPath, ReferencedSoundCatalog? CatalogBeside)
{
    /// <summary>Gets the picture with the bumps of a texture, or <see langword="null"/>.</summary>
    public LoadedPicture? BumpMap { get; init; }
}

/// <summary>A picture that was read for its size.</summary>
/// <param name="FullPath">The full path that was read.</param>
/// <param name="Size">The size in pixels.</param>
/// <param name="Problem">Why it could not be read, or <see langword="null"/>.</param>
internal sealed record LoadedPicture(string FullPath, VectorInt2 Size, string? Problem);
