#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The level settings together with what applying other settings destroys in the level. <see cref="Level.ApplyNewLevelSettings(LevelSettings)"/>
/// replaces the settings, strips the faces that use a removed texture and clears the model of every imported geometry instance whose
/// geometry was removed. The snapshot keeps the replaced values and the removed resource objects themselves, and it records the stripped
/// faces and cleared models, so <see cref="Restore"/> can bring all of that back.
/// </summary>
public sealed class LevelSettingsSnapshot
{
    private sealed record StrippedFace(Room Room, int X, int Z, SectorFace Face, TextureArea Area);

    private sealed record ClearedModel(ImportedGeometryInstance Instance, ImportedGeometry Model);

    // These settings belong to other parts of the editor (the palette, the event set editor, saving the level), not to the level
    // settings window, so a restore keeps their live values.
    private static readonly string[] s_ownedElsewhere =
    [
        nameof(LevelSettings.GlobalEventSets),
        nameof(LevelSettings.VolumeEventSets),
        nameof(LevelSettings.CollapsedGlobalEventSetFolders),
        nameof(LevelSettings.CollapsedVolumeEventSetFolders),
        nameof(LevelSettings.Palette),
        nameof(LevelSettings.Favorites),
        nameof(LevelSettings.LastSelectedRoom),
        nameof(LevelSettings.LevelFilePath),
        nameof(LevelSettings.HasUnknownData)
    ];

    private static readonly PropertyInfo[] s_ownedElsewhereProperties =
    [
        .. s_ownedElsewhere.Select(name => typeof(LevelSettings).GetProperty(name) ?? throw new InvalidOperationException("LevelSettings has no property " + name + "."))
    ];

    private static readonly PropertyInfo[] s_comparedProperties =
    [
        .. typeof(LevelSettings).GetProperties()
            .Where(property => property.GetMethod is not null && property.SetMethod?.IsPublic == true && property.GetIndexParameters().Length == 0)
            .Where(property => !s_ownedElsewhere.Contains(property.Name))
    ];

    private readonly List<StrippedFace> _strippedFaces;
    private readonly List<ClearedModel> _clearedModels;
    private readonly HashSet<object> _knownResourceIds;
    private bool _targetPrepared;

    private LevelSettingsSnapshot(LevelSettings settings, List<StrippedFace> strippedFaces, List<ClearedModel> clearedModels, HashSet<object> knownResourceIds)
    {
        Settings = settings;
        _strippedFaces = strippedFaces;
        _clearedModels = clearedModels;
        _knownResourceIds = knownResourceIds;
    }

    /// <summary>
    /// Gets the settings to apply on a restore. Their resources are copies for the resources that stay when the other settings
    /// are applied, and the original objects for the resources that the other settings remove.
    /// </summary>
    public LevelSettings Settings { get; }

    /// <summary>
    /// Captures the current settings and what applying <paramref name="replacement"/> destroys. Call it before the settings are replaced.
    /// </summary>
    public static LevelSettingsSnapshot Capture(Level level, LevelSettings replacement)
    {
        var current = level.Settings;
        var snapshot = current.Clone();

        // Resources are matched by their unique ID, exactly as ApplyNewLevelSettings does it.
        SubstituteRemoved(current.Wads, replacement.Wads, snapshot.Wads, wad => wad.UniqueID, out _);
        SubstituteRemoved(current.SoundCatalogs, replacement.SoundCatalogs, snapshot.SoundCatalogs, catalog => catalog.UniqueID, out _);
        SubstituteRemoved(current.Textures, replacement.Textures, snapshot.Textures, texture => texture.UniqueID, out var removedTextures);
        SubstituteRemoved(current.ImportedGeometries, replacement.ImportedGeometries, snapshot.ImportedGeometries, geometry => geometry.UniqueID, out var removedGeometries);

        return new LevelSettingsSnapshot(snapshot, FindStrippedFaces(level, removedTextures), FindClearedModels(level, removedGeometries), CollectIds(current, replacement));
    }

    /// <summary>
    /// Returns whether the snapshot holds the same values as the given settings. Resources and settings that belong to other
    /// parts of the editor are compared as far as they are part of the level settings window.
    /// </summary>
    public bool IsSameAs(LevelSettings other)
        => _strippedFaces.Count == 0 && _clearedModels.Count == 0 && s_comparedProperties.All(property => ValuesAreEqual(property.GetValue(Settings), property.GetValue(other)));

    /// <summary>
    /// Makes the settings of the snapshot ready to replace the live settings: the values that belong to other parts of the editor
    /// and the resources that were added after the snapshot was captured are taken over from the live settings.
    /// Repeated calls do nothing, so the redo capture and the restore see the same settings.
    /// </summary>
    public void PrepareTarget(Level level)
    {
        if (_targetPrepared)
            return;

        var live = level.Settings;

        foreach (var property in s_ownedElsewhereProperties)
            property.SetValue(Settings, property.GetValue(live));

        AddLaterResources(live.Wads, Settings.Wads, wad => wad.UniqueID);
        AddLaterResources(live.SoundCatalogs, Settings.SoundCatalogs, catalog => catalog.UniqueID);
        AddLaterResources(live.Textures, Settings.Textures, texture => texture.UniqueID);
        AddLaterResources(live.ImportedGeometries, Settings.ImportedGeometries, geometry => geometry.UniqueID);

        _targetPrepared = true;
    }

    /// <summary>
    /// Applies the settings of the snapshot to the editor, raising the same events as a change of the level settings, and then puts
    /// back the faces and models that were destroyed.
    /// </summary>
    public void Restore(Editor editor)
    {
        PrepareTarget(editor.Level);
        editor.UpdateLevelSettings(Settings);

        foreach (var cleared in _clearedModels.Where(cleared => cleared.Instance.Room is not null && cleared.Instance.Model is null))
        {
            cleared.Instance.Model = cleared.Model;
            editor.ObjectChange(cleared.Instance, ObjectChangeType.Change);
        }

        RestoreFaces(editor);
    }

    private void RestoreFaces(Editor editor)
    {
        var restoredRooms = new HashSet<Room>();

        foreach (var stripped in _strippedFaces)
        {
            var room = stripped.Room;

            if (!room.ExistsInLevel || stripped.X >= room.NumXSectors || stripped.Z >= room.NumZSectors)
                continue;

            var sector = room.Sectors[stripped.X, stripped.Z];

            // A face that got another texture in the meantime keeps it.
            if (sector.GetFaceTexture(stripped.Face).Texture is not null)
                continue;

            sector.SetFaceTexture(stripped.Face, stripped.Area);
            restoredRooms.Add(room);
        }

        if (restoredRooms.Count == 0)
            return;

        editor.RaiseEvent(new Editor.SuspendRenderingEvent());

        Parallel.ForEach(restoredRooms, room => room.Rebuild(editor.ShouldRelight, editor.Configuration.Rendering3D_HighQualityLightPreview));

        foreach (var room in restoredRooms)
            editor.RoomTextureChange(room);

        editor.RaiseEvent(new Editor.ResumeRenderingEvent());
    }

    // Puts the original resource into the snapshot wherever the replacement drops it. A resource that stays is assigned the
    // values of the replacement, which changes the live object, so the snapshot keeps a copy of it.
    private static void SubstituteRemoved<T>(List<T> current, List<T> replacement, List<T> snapshot, Func<T, object> idOf, out HashSet<object> removedIds)
        where T : class
    {
        var unmatched = new Dictionary<object, T>();

        foreach (var item in current)
            unmatched.TryAdd(idOf(item), item);

        foreach (var item in replacement)
            unmatched.Remove(idOf(item));

        for (int i = 0; i < current.Count; i++)
        {
            if (unmatched.ContainsKey(idOf(current[i])))
                snapshot[i] = current[i];
        }

        removedIds = [.. unmatched.Keys];
    }

    private static HashSet<object> CollectIds(LevelSettings first, LevelSettings second)
        => [.. first.Wads.Concat(second.Wads).Select(wad => (object)wad.UniqueID),
            .. first.SoundCatalogs.Concat(second.SoundCatalogs).Select(catalog => catalog.UniqueID),
            .. first.Textures.Concat(second.Textures).Select(texture => texture.UniqueID),
            .. first.ImportedGeometries.Concat(second.ImportedGeometries).Select(geometry => geometry.UniqueID)];

    private void AddLaterResources<T>(List<T> live, List<T> target, Func<T, object> idOf)
        => target.AddRange(live.Where(item => !_knownResourceIds.Contains(idOf(item))));

    private static List<StrippedFace> FindStrippedFaces(Level level, HashSet<object> removedTextures)
    {
        var faces = new List<StrippedFace>();

        if (removedTextures.Count == 0)
            return faces;

        foreach (var room in level.ExistingRooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    foreach (var (face, area) in room.Sectors[x, z].GetFaceTextures())
                    {
                        if (area.Texture is LevelTexture texture && removedTextures.Contains(texture.UniqueID))
                            faces.Add(new StrippedFace(room, x, z, face, area));
                    }
                }
            }
        }

        return faces;
    }

    private static List<ClearedModel> FindClearedModels(Level level, HashSet<object> removedGeometries)
    {
        if (removedGeometries.Count == 0)
            return [];

        return [.. level.ExistingRooms
            .SelectMany(room => room.Objects.OfType<ImportedGeometryInstance>())
            .Where(instance => instance.Model is not null && removedGeometries.Contains(instance.Model.UniqueID))
            .Select(instance => new ClearedModel(instance, instance.Model))];
    }

    private static bool ValuesAreEqual(object? first, object? second)
    {
        if (first is null || second is null)
            return first is null && second is null;

        if (first is string || first is not IEnumerable)
            return first.Equals(second);

        return first is IEnumerable firstItems && second is IEnumerable secondItems &&
               firstItems.Cast<object?>().SequenceEqual(secondItems.Cast<object?>(), ItemComparer.Instance);
    }

    private sealed class ItemComparer : IEqualityComparer<object?>
    {
        public static ItemComparer Instance { get; } = new();

        // WadSoundPath has no equality of its own.
        public new bool Equals(object? first, object? second)
            => first is WadSoundPath firstPath && second is WadSoundPath secondPath
                ? firstPath.Path == secondPath.Path
                : object.Equals(first, second);

        public int GetHashCode(object? item)
            => item?.GetHashCode() ?? 0;
    }
}
