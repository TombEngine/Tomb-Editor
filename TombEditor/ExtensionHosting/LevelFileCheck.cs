#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.LevelResources;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of the files that the level uses, and makes them in the settings that the level gets.
/// </summary>
/// <param name="wads">Knows the engine that the wads are for.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class LevelFileCheck(LevelWadFiles wads, LevelEditRefusals refusals)
{
    /// <summary>Checks a change and makes it.</summary>
    /// <param name="change">The change.</param>
    /// <param name="file">The file that it brings along, or <see langword="null"/>.</param>
    /// <param name="next">The settings that the level gets.</param>
    /// <param name="targets">Knows what the changes of the edit are for.</param>
    /// <param name="notices">Gets what the user is told when the edit is made.</param>
    /// <exception cref="LevelEditRefusedException">The change is not possible.</exception>
    public void Apply(LevelChange change, LoadedFile? file, LevelSettings next, EditTargets targets, List<EditNotice> notices)
    {
        if (change is AddLevelFile { Kind: not LevelFileKind.ImportedGeometry, Preset: not null })
            throw refusals.Create("FilePresetKind");

        if (change is AddLevelFile { Kind: not LevelFileKind.ImportedGeometry } other && (other.Scale is not null || other.Name is not null))
            throw refusals.Create("FileModelValues");

        switch (change)
        {
            case AddLevelFile { Kind: LevelFileKind.Texture } added:
                Add(added, (LevelTexture)CheckFile(added.Path, file, next), next.Textures, next);
                break;

            case AddLevelFile { Kind: LevelFileKind.SoundCatalog } added:
                Add(added, (ReferencedSoundCatalog)CheckFile(added.Path, file, next), next.SoundCatalogs, next);
                break;

            case AddLevelFile { Kind: LevelFileKind.Wad } added:
                AddWad(added, (ReferencedWad)CheckFile(added.Path, file, next), file?.CatalogBeside, next, notices);
                break;

            case AddLevelFile { Kind: LevelFileKind.ImportedGeometry } added:
                AddModel(added, file, next);
                break;

            case ReplaceLevelFile { Kind: LevelFileKind.Texture } replaced:
                LevelTexture texture = Find(replaced.FileName, next.Textures, next);

                if (!targets.Take(texture.UniqueID))
                    throw refusals.Create("FileTwice", replaced.FileName);

                var replacement = (LevelTexture)CheckReplacement(replaced, file, next.Textures, next);

                // The same edit can give the level another game folder, so that the name leads to another texture than the one that the file was read for.
                if ((replacement.Convert512PixelsToDoubleRows, replacement.ReplaceMagentaWithTransparency) != (texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency))
                    throw refusals.Create("FileMoved", replaced.FileName);

                texture.AssignFile(replacement);
                break;

            case ReplaceLevelFile { Kind: LevelFileKind.Wad } replaced:
                Find(replaced.FileName, next.Wads, next).AssignFile((ReferencedWad)CheckReplacement(replaced, file, next.Wads, next));
                break;

            case ReplaceLevelFile { Kind: LevelFileKind.SoundCatalog } replaced:
                Find(replaced.FileName, next.SoundCatalogs, next).AssignFile((ReferencedSoundCatalog)CheckReplacement(replaced, file, next.SoundCatalogs, next));
                break;

            case MoveLevelFile { Kind: LevelFileKind.Texture } moved:
                Move(moved, next.Textures, next);
                break;

            case MoveLevelFile { Kind: LevelFileKind.Wad } moved:
                Move(moved, next.Wads, next);
                break;

            case MoveLevelFile { Kind: LevelFileKind.SoundCatalog } moved:
                Move(moved, next.SoundCatalogs, next);
                break;

            case RemoveLevelFile { Kind: LevelFileKind.Texture } removed:
                RemoveTexture(Find(removed.FileName, next.Textures, next), next);
                break;

            case RemoveLevelFile { Kind: LevelFileKind.Wad } removed:
                Remove(Find(removed.FileName, next.Wads, next), next.Wads);
                break;

            case RemoveLevelFile { Kind: LevelFileKind.SoundCatalog } removed:
                Remove(Find(removed.FileName, next.SoundCatalogs, next), next.SoundCatalogs);
                break;

            case RemoveLevelFile { Kind: LevelFileKind.ImportedGeometry } removed:
                ImportedGeometry model = next.ImportedGeometries.Find(geometry => LevelTextures.IsFile(next, geometry.Info.Path, removed.FileName)) ?? throw refusals.Create("FileMissing", removed.FileName);

                next.ImportedGeometries.Remove(model);
                break;

            default:
                throw refusals.Create("FileKind");
        }
    }

    // The frames of animated textures go here already, so that the changes after this one see the sets that are left.
    private static void RemoveTexture(LevelTexture texture, LevelSettings next)
    {
        next.Textures.RemoveAll(other => other.UniqueID == texture.UniqueID);

        foreach (AnimatedTextureSet set in next.AnimatedTextureSets)
            set.Frames.RemoveAll(frame => frame.Texture is LevelTexture shown && shown.UniqueID == texture.UniqueID);

        next.AnimatedTextureSets.RemoveAll(static set => set.Frames.Count == 0);
    }

    // Two textures with the same values are equal, so the lists are searched for the object itself.
    private static void Remove<T>(T file, List<T> files) where T : class
        => files.RemoveAt(IndexOf(file, files));

    private static int IndexOf<T>(T file, List<T> files) where T : class
        => files.FindIndex(other => ReferenceEquals(other, file));

    private static List<T> GetNamed<T>(List<T> files) where T : IReloadableResource
        => files.FindAll(static file => !string.IsNullOrEmpty(file.GetPath()));

    private T Find<T>(string fileName, List<T> files, LevelSettings settings) where T : class, IReloadableResource
        => files.Find(file => LevelTextures.IsFile(settings, file.GetPath(), fileName)) ?? throw refusals.Create("FileMissing", fileName);

    private IReloadableResource CheckFile(string path, LoadedFile? file, LevelSettings settings)
    {
        if (LevelFileLoads.GetStoredPath(settings, path) is not { } stored)
            throw refusals.Create("FilePath", path);

        // The same edit can give the level another game folder.
        if (file?.Resource is not { } resource || !LevelTextures.IsFile(settings, stored, file.FullPath))
            throw refusals.Create("FileMoved", path);

        return resource.LoadException is { } problem ? throw refusals.Create("FileUnreadable", file.FullPath, problem.Message) : resource;
    }

    private IReloadableResource CheckReplacement<T>(ReplaceLevelFile change, LoadedFile? file, List<T> files, LevelSettings settings) where T : class, IReloadableResource
    {
        IReloadableResource resource = CheckFile(change.Path, file, settings);
        string path = settings.MakeAbsolute(resource.GetPath());

        // The same file again is no change. Reading it again is work of a command, which has no undo step.
        if (!string.Equals(path, change.FileName, StringComparison.OrdinalIgnoreCase))
            CheckNew(path, files, settings);

        return resource;
    }

    private void CheckNew<T>(string path, List<T> files, LevelSettings settings) where T : class, IReloadableResource
    {
        if (files.Exists(other => LevelTextures.IsFile(settings, other.GetPath(), path)))
            throw refusals.Create("FileThere", path);
    }

    private void Add<T>(AddLevelFile change, T resource, List<T> files, LevelSettings settings) where T : class, IReloadableResource
    {
        CheckNew(settings.MakeAbsolute(resource.GetPath()), files, settings);
        Insert(resource, files, change.Index ?? GetNamed(files).Count);
    }

    private void AddModel(AddLevelFile change, LoadedFile? file, LevelSettings next)
    {
        if (!change.Path.IsANSI())
            throw refusals.Create("FileCharacters", change.Path);

        if (LevelFileLoads.FindImportSettings(change.Preset) is null)
            throw refusals.Create("FilePreset", change.Preset ?? string.Empty, string.Join(", ", IOSettingsPresets.GeometryImportSettingsPresets.Select(static preset => preset.Name)));

        if (change.Scale is { } scale && !LevelFileLoads.IsScale(scale))
            throw refusals.Create("FileScale");

        if (change.Name is { } name && string.IsNullOrWhiteSpace(name))
            throw refusals.Create("FileModelName");

        Add(change, (ImportedGeometry)CheckFile(change.Path, file, next), next.ImportedGeometries, next);
    }

    private void AddWad(AddLevelFile change, ReferencedWad wad, ReferencedSoundCatalog? catalog, LevelSettings next, List<EditNotice> notices)
    {
        Add(change, wad, next.Wads, next);

        if (catalog is not null && !next.SoundCatalogs.Exists(other => LevelTextures.IsFile(next, other.Path, next.MakeAbsolute(catalog.Path))))
        {
            next.SoundCatalogs.Add(catalog);
            UsedSounds.AddOfCatalog(next, catalog);
        }

        if (LevelWadFiles.FindDamage([wad]) is { } damage)
            notices.Add(new EditNotice(damage, PopupType.Warning));

        TRVersion.Game before = next.GameVersion;

        if (wads.MatchGameVersionQuietly(next) is { } problem)
            notices.Add(new EditNotice(problem, PopupType.Warning));
        else if (next.GameVersion != before)
            notices.Add(new EditNotice(LevelWadFiles.DescribeNewVersion(next), PopupType.Info));
    }

    private void Move<T>(MoveLevelFile change, List<T> files, LevelSettings settings) where T : class, IReloadableResource
    {
        T file = Find(change.FileName, files, settings);

        // One that goes to its own place stays there, also among files without a path.
        if (IndexOf(file, GetNamed(files)) == change.Index)
            return;

        Remove(file, files);
        Insert(file, files, change.Index);
    }

    // The extensions do not see files without a path, so the place counts the others.
    private void Insert<T>(T file, List<T> files, int index) where T : class, IReloadableResource
    {
        List<T> named = GetNamed(files);

        if (index < 0 || index > named.Count)
            throw refusals.Create("FileIndex", named.Count);

        files.Insert(index == named.Count ? files.Count : IndexOf(named[index], files), file);
    }
}

/// <summary>What the user is told when an edit is made.</summary>
/// <param name="Text">The text.</param>
/// <param name="Type">The kind of the message.</param>
internal sealed record EditNotice(string Text, PopupType Type);
