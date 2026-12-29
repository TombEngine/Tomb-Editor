#nullable enable

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NLog;
using TombEditor.Documents;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The level settings together with what applying other settings destroys in the level. <see cref="Level.ApplyNewLevelSettings(LevelSettings)"/>
/// replaces the settings, strips the faces and animated texture frames that use a removed texture and clears the model of every imported
/// geometry instance whose geometry was removed. The snapshot keeps the replaced values and the removed resource objects themselves, and
/// it records what was stripped or cleared, so <see cref="Restore"/> can bring all of that back.
/// </summary>
/// <remarks>
/// Settings that other parts of the editor change after the step (the animated texture window, the texture context menu, the material
/// context menu, the sound auto assignment) are restored per property, and only if the live value still equals the value that the step
/// applied. Otherwise the later change wins.
/// </remarks>
public sealed class LevelSettingsSnapshot
{
    private sealed record StrippedFace(Room Room, int X, int Z, SectorFace Face, TextureArea Area);

    private sealed record StrippedGroup(Room Room, int X, int Z, AddedFaceGroup Group, AddedFaceGroup Stripped);

    private sealed record ClearedModel(ImportedGeometryInstance Instance, ImportedGeometry Model);

    private sealed record StrippedFrame(AnimatedTextureSet Set, int Index, AnimatedTextureFrame Frame);

    private sealed record DroppedSet(AnimatedTextureSet Set, int Index);

    // Resources are matched by their unique ID. The lists of the original objects are parallel to the lists of the copies in Settings.
    private sealed record Originals(
        List<ReferencedWad> Wads,
        List<ReferencedSoundCatalog> SoundCatalogs,
        List<LevelTexture> Textures,
        List<ImportedGeometry> ImportedGeometries);

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly string[] s_resourceLists =
    [
        nameof(LevelSettings.Wads),
        nameof(LevelSettings.SoundCatalogs),
        nameof(LevelSettings.Textures),
        nameof(LevelSettings.ImportedGeometries)
    ];

    // These settings belong to other parts of the editor (the palette, the event set editor, the level problems, saving the level), not to the level
    // settings window, so a restore keeps their live values.
    private static readonly string[] s_ownedElsewhere =
    [
        nameof(LevelSettings.GlobalEventSets),
        nameof(LevelSettings.VolumeEventSets),
        nameof(LevelSettings.CollapsedGlobalEventSetFolders),
        nameof(LevelSettings.CollapsedVolumeEventSetFolders),
        nameof(LevelSettings.Palette),
        nameof(LevelSettings.Favorites),
        nameof(LevelSettings.IgnoredFindings),
        nameof(LevelSettings.LastSelectedRoom),
        nameof(LevelSettings.LevelFilePath),
        nameof(LevelSettings.HasUnknownData)
    ];

    private static readonly PropertyInfo[] s_ownedElsewhereProperties =
    [
        .. s_ownedElsewhere.Select(name => typeof(LevelSettings).GetProperty(name)
                                           ?? throw new InvalidOperationException("LevelSettings has no property " + name + "."))
    ];

    private static readonly PropertyInfo[] s_comparedProperties =
    [
        .. typeof(LevelSettings).GetProperties()
            .Where(property => property.GetMethod is not null && property.SetMethod?.IsPublic == true && property.GetIndexParameters().Length == 0)
            .Where(property => !s_ownedElsewhere.Contains(property.Name))
    ];

    // Everything that is compared and is not a resource list is restored per property.
    private static readonly PropertyInfo[] s_valueProperties = [.. s_comparedProperties.Where(property => !s_resourceLists.Contains(property.Name))];

    private static readonly ConcurrentDictionary<Type, IEqualityComparer> s_defaultComparers = new();

    private readonly Originals _originals;
    private readonly List<StrippedFace> _strippedFaces;
    private readonly List<StrippedGroup> _strippedGroups;
    private readonly List<ClearedModel> _clearedModels;
    private readonly List<StrippedFrame> _strippedFrames;
    private readonly List<DroppedSet> _droppedSets;

    // Records that the next snapshot of the chain restores. The snapshot that carries them never applies them, because they undo
    // what the step stripped, and only the undo direction of that step may put the frames back.
    private readonly List<StrippedFrame> _carriedFrames = [];
    private readonly List<DroppedSet> _carriedSets = [];
    private List<string> _keptProperties = [];
    private bool _onlyKeptValues;
    private readonly HashSet<object> _knownResourceIds;
    private LevelSettings? _expected;
    private List<AnimatedTextureSet>? _appliedSets;
    private HashSet<string>? _restorable;
    private HashSet<string> _written = [];
    private bool _targetPrepared;
    private bool _animatedSetsKeptLive;

    private LevelSettingsSnapshot(
        LevelSettings settings,
        Originals originals,
        List<StrippedFace> strippedFaces,
        List<StrippedGroup> strippedGroups,
        List<ClearedModel> clearedModels,
        List<StrippedFrame> strippedFrames,
        List<DroppedSet> droppedSets,
        HashSet<object> knownResourceIds)
    {
        Settings = settings;
        _originals = originals;
        _strippedFaces = strippedFaces;
        _strippedGroups = strippedGroups;
        _clearedModels = clearedModels;
        _strippedFrames = strippedFrames;
        _droppedSets = droppedSets;
        _knownResourceIds = knownResourceIds;
    }

    /// <summary>
    /// Gets the settings to apply on a restore. Their resources are copies, which <see cref="PrepareTarget"/> replaces by the original
    /// objects wherever the original is not live any more.
    /// </summary>
    public LevelSettings Settings { get; }

    /// <summary>
    /// Captures the current settings and what applying <paramref name="replacement"/> destroys. Call it before the settings are replaced.
    /// </summary>
    public static LevelSettingsSnapshot Capture(Level level, LevelSettings replacement)
    {
        var current = level.Settings;
        var removedTextures = FindRemovedIds(current.Textures, replacement.Textures, texture => texture.UniqueID);
        var removedGeometries = FindRemovedIds(current.ImportedGeometries, replacement.ImportedGeometries, geometry => geometry.UniqueID);
        var originals = new Originals([.. current.Wads], [.. current.SoundCatalogs], [.. current.Textures], [.. current.ImportedGeometries]);
        var strippedFrames = FindStrippedFrames(replacement, removedTextures, out var droppedSets);

        // The animated texture sets of the replaced settings are not changed by applying the replacement, so the snapshot keeps the
        // objects themselves. Then undo and redo bring back the same set objects, and the records of stripped frames stay valid.
        var settings = current.Clone();

        settings.AnimatedTextureSets = [.. current.AnimatedTextureSets];

        return new LevelSettingsSnapshot(
            settings,
            originals,
            FindStrippedFaces(level, removedTextures),
            FindStrippedGroups(level, removedTextures),
            FindClearedModels(level, removedGeometries),
            strippedFrames,
            droppedSets,
            CollectIds(current, replacement));
    }

    /// <summary>
    /// Records the live settings as what the step applied. Call it after the new settings were applied.
    /// </summary>
    public void RecordApplied(Level level)
    {
        _expected = level.Settings.Clone();
        _appliedSets = [.. level.Settings.AnimatedTextureSets];
    }

    /// <summary>
    /// Gives the snapshot copies of the animated texture sets that the step applied, for a window that goes on writing into the sets of the level. Call it after
    /// <see cref="RecordApplied"/>.
    /// </summary>
    public void DetachAppliedSets()
        => _appliedSets = _appliedSets?.ConvertAll(static set => set.Clone());

    /// <summary>
    /// Returns whether the snapshot holds the same values as the given settings. Settings that belong to other parts of the editor
    /// are not compared.
    /// </summary>
    public bool IsSameAs(LevelSettings other)
    {
        if (_strippedFaces.Count != 0 || _clearedModels.Count != 0 || _strippedFrames.Count != 0 || _droppedSets.Count != 0)
            return false;

        return s_comparedProperties.All(property => ValuesAreEqual(property.GetValue(Settings), property.GetValue(other)));
    }

    /// <summary>
    /// Makes the settings of the snapshot ready to replace the live settings. The values that belong to other parts of the editor are
    /// taken over from the live settings. A value that changed after the step stays as it is now. The resources keep their order, the
    /// original objects come back where they are not live any more, and resources added after the step are appended.
    /// Repeated calls do nothing, so the redo capture and the restore see the same settings.
    /// </summary>
    public void PrepareTarget(Level level)
    {
        if (_targetPrepared)
            return;

        var live = level.Settings;

        // The level may have gone to another folder after the step, and the paths of that time are relative to the old one.
        LevelFileMove.Apply(Settings, live.LevelFilePath);

        if (_expected is not null)
            LevelFileMove.Apply(_expected, live.LevelFilePath);

        foreach (var property in s_ownedElsewhereProperties)
            property.SetValue(Settings, property.GetValue(live));

        // The old live settings are dropped by the restore, so the target can use the live value itself.
        bool restoresChange = false;

        foreach (var property in s_valueProperties)
        {
            bool write = _expected is null || ((_restorable is null || _restorable.Contains(property.Name)) &&
                                               ValuesAreEqual(property.GetValue(live), property.GetValue(_expected)));

            if (write)
            {
                _written.Add(property.Name);
                restoresChange |= _expected is not null && !ValuesAreEqual(property.GetValue(Settings), property.GetValue(_expected));
                continue;
            }

            // A value that the step did not change is no loss, so only a kept change is reported.
            if (_expected is not null && !ValuesAreEqual(property.GetValue(Settings), property.GetValue(_expected)))
                _keptProperties.Add(property.Name);

            property.SetValue(Settings, property.GetValue(live));
        }

        _onlyKeptValues = _keptProperties.Count > 0 && !restoresChange && !RestoresResourcesOrDestroyedParts();

        _animatedSetsKeptLive = !_written.Contains(nameof(LevelSettings.AnimatedTextureSets));

        PrepareResources(live.Wads, Settings.Wads, _originals.Wads, wad => wad.UniqueID, (original, copy) => original.Assign(copy));
        PrepareResources(live.SoundCatalogs, Settings.SoundCatalogs, _originals.SoundCatalogs, catalog => catalog.UniqueID, (original, copy) => original.Assign(copy));
        PrepareResources(live.Textures, Settings.Textures, _originals.Textures, texture => texture.UniqueID, (original, copy) => original.Assign(copy));
        PrepareResources(live.ImportedGeometries, Settings.ImportedGeometries, _originals.ImportedGeometries, geometry => geometry.UniqueID, (original, copy) => original.Assign(copy));

        _targetPrepared = true;
    }

    /// <summary>
    /// Captures the state that the redo of a restore needs. Call it before the restore: it holds the live state, what the restore
    /// destroys, and the values that the restore writes back.
    /// </summary>
    public LevelSettingsSnapshot CaptureRedo(Level level)
    {
        PrepareTarget(level);

        var redo = Capture(level, Settings);
        var undoneValues = Settings.Clone();

        redo._restorable = [.. _written];

        // The redo writes the values that the step applied, where the restore writes its own values.
        if (_expected is not null)
        {
            var appliedValues = _expected.Clone();

            foreach (var property in s_valueProperties.Where(property => _written.Contains(property.Name)))
                property.SetValue(redo.Settings, property.GetValue(appliedValues));
        }

        // The sets that this restore replaces go back as the same objects, together with what the step stripped from them.
        if (_written.Contains(nameof(LevelSettings.AnimatedTextureSets)))
        {
            if (_appliedSets is not null)
                redo.Settings.AnimatedTextureSets = [.. _appliedSets];

            redo._appliedSets = [.. Settings.AnimatedTextureSets];

            // The records alternate: the undo that restores the frames gets the records of the step, the redo gets the records of the undo.
            redo._strippedFrames.AddRange(_carriedFrames);
            redo._droppedSets.AddRange(_carriedSets);
            redo._carriedFrames.AddRange(_strippedFrames);
            redo._carriedSets.AddRange(_droppedSets);
        }

        redo._expected = undoneValues;
        return redo;
    }

    /// <summary>
    /// Applies the settings of the snapshot to the level, with the same messages as a change of the level settings, and then puts
    /// back the faces, models and animated texture frames that were destroyed.
    /// </summary>
    /// <param name="undo">The undo history of the level, whose level document applies the settings and announces what came back.</param>
    public void Restore(EditorUndoManager undo)
    {
        PrepareTarget(undo.Level);
        undo.Document.UpdateLevelSettings(Settings);

        // An instance that left its room in the meantime gets its model back too, because an undo step that places it again
        // (the placement of the instance together with a new geometry) runs after this restore.
        foreach (var cleared in _clearedModels.Where(cleared => cleared.Instance.Model is null))
        {
            cleared.Instance.Model = cleared.Model;

            if (cleared.Instance.Room is not null)
                undo.Document.AnnounceObjectChange(cleared.Instance, ObjectChangeType.Change);
        }

        RestoreFaces(undo);
        RestoreAnimatedFrames(undo);
        ReportKeptValues(undo);
    }

    // True if the step changed a resource list or destroyed faces, models or animated texture frames, which a restore brings back
    // whatever happened to the values.
    private bool RestoresResourcesOrDestroyedParts()
    {
        if (_strippedFaces.Count != 0 || _clearedModels.Count != 0 || _strippedFrames.Count != 0 || _droppedSets.Count != 0)
            return true;

        return _expected is not null && s_resourceLists.Any(name =>
        {
            var property = typeof(LevelSettings).GetProperty(name);

            return !ValuesAreEqual(property?.GetValue(Settings), property?.GetValue(_expected));
        });
    }

    private void ReportKeptValues(EditorUndoManager undo)
    {
        if (_keptProperties.Count == 0)
            return;

        s_logger.Info("The restore of level settings kept values that changed after the step: {0}.", string.Join(", ", _keptProperties));

        // A step that did nothing else would look like it was ignored.
        if (_onlyKeptValues)
            undo.Notifications.Notify("The level settings of this step were changed elsewhere in the meantime, so they were left as they are.", PopupType.Info);
    }

    private void RestoreFaces(EditorUndoManager undo)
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

        RestoreAddedTextures(restoredRooms);

        if (restoredRooms.Count == 0)
            return;

        undo.SuspendRendering();

        try
        {
            Parallel.ForEach(restoredRooms, room => room.Rebuild(undo.ShouldRelight, undo.Settings.Get(ViewportSettings.HighQualityLightPreview)));

            foreach (var room in restoredRooms)
                undo.Document.AnnounceRoomTextureChange(room);
        }
        finally
        {
            undo.ResumeRendering();
        }
    }

    // Added faces that were changed in the meantime stay as they are.
    private void RestoreAddedTextures(HashSet<Room> restoredRooms)
    {
        foreach (var (room, x, z, group, withoutTextures) in _strippedGroups)
        {
            if (!room.ExistsInLevel || x >= room.NumXSectors || z >= room.NumZSectors)
                continue;

            var looks = room.Sectors[x, z].Looks;

            if (!looks.AddedFaces.Contains(withoutTextures))
                continue;

            looks.AddFaces(group);
            restoredRooms.Add(room);
        }
    }

    // The animated texture sets that were restored as a whole have their frames back. Sets that were edited after the step stay, and
    // only the frames that the removal of a texture stripped are put back, like the faces.
    private void RestoreAnimatedFrames(EditorUndoManager undo)
    {
        if (!_animatedSetsKeptLive || (_strippedFrames.Count == 0 && _droppedSets.Count == 0))
            return;

        var sets = undo.Level.Settings.AnimatedTextureSets;
        bool changed = false;

        foreach (var dropped in _droppedSets.OrderBy(dropped => dropped.Index))
        {
            if (sets.Any(set => ReferenceEquals(set, dropped.Set)))
                continue;

            sets.Insert(Math.Min(dropped.Index, sets.Count), dropped.Set);
            changed = true;
        }

        foreach (var stripped in _strippedFrames.OrderBy(stripped => stripped.Index))
        {
            if (!sets.Any(set => ReferenceEquals(set, stripped.Set)) || stripped.Set.Frames.Any(frame => ReferenceEquals(frame, stripped.Frame)))
                continue;

            stripped.Set.Frames.Insert(Math.Min(stripped.Index, stripped.Set.Frames.Count), stripped.Frame);
            changed = true;
        }

        if (changed)
            undo.Document.AnnounceAnimatedTexturesChange();
    }

    // Puts the original object back wherever it is not live any more, with the values of its copy. The copy of a live resource stays,
    // because applying the settings assigns its values to the live object.
    private void PrepareResources<T>(List<T> live, List<T> target, List<T> originals, Func<T, object> idOf, Action<T, T> assign)
        where T : class
    {
        var liveIds = live.Select(idOf).ToHashSet();

        for (int i = 0; i < target.Count; i++)
        {
            var original = originals[i];

            if (liveIds.Contains(idOf(original)))
                continue;

            assign(original, target[i]);
            target[i] = original;
        }

        target.AddRange(live.Where(item => !_knownResourceIds.Contains(idOf(item))));
    }

    // Finds the resources that the replacement drops, matching them exactly as ApplyNewLevelSettings does.
    private static HashSet<object> FindRemovedIds<T>(List<T> current, List<T> replacement, Func<T, object> idOf)
        where T : class
    {
        var unmatched = new HashSet<object>();

        foreach (var item in current)
            unmatched.Add(idOf(item));

        foreach (var item in replacement)
            unmatched.Remove(idOf(item));

        return unmatched;
    }

    private static HashSet<object> CollectIds(LevelSettings first, LevelSettings second)
    {
        return
        [
            .. first.Wads.Concat(second.Wads).Select(wad => (object)wad.UniqueID),
            .. first.SoundCatalogs.Concat(second.SoundCatalogs).Select(catalog => catalog.UniqueID),
            .. first.Textures.Concat(second.Textures).Select(texture => texture.UniqueID),
            .. first.ImportedGeometries.Concat(second.ImportedGeometries).Select(geometry => geometry.UniqueID)
        ];
    }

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

    private static List<StrippedGroup> FindStrippedGroups(Level level, HashSet<object> removedTextures)
    {
        if (removedTextures.Count == 0)
            return [];

        return
        [
            .. from room in level.ExistingRooms
               from x in Enumerable.Range(0, room.NumXSectors)
               from z in Enumerable.Range(0, room.NumZSectors)
               from @group in room.Sectors[x, z].Looks.AddedFaces
               let stripped = @group.WithTextures(area => area.Texture is LevelTexture texture && removedTextures.Contains(texture.UniqueID) ? TextureArea.None : area)
               where !ReferenceEquals(stripped, @group)
               select new StrippedGroup(room, x, z, @group, stripped)
        ];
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

    // RemoveTextures strips the frames of the removed textures from the animated sets of the replacement, and then drops every empty set.
    private static List<StrippedFrame> FindStrippedFrames(LevelSettings replacement, HashSet<object> removedTextures, out List<DroppedSet> droppedSets)
    {
        var frames = new List<StrippedFrame>();

        droppedSets = [];

        if (removedTextures.Count == 0)
            return frames;

        for (int setIndex = 0; setIndex < replacement.AnimatedTextureSets.Count; setIndex++)
        {
            var set = replacement.AnimatedTextureSets[setIndex];
            int remaining = set.Frames.Count;

            for (int frameIndex = 0; frameIndex < set.Frames.Count; frameIndex++)
            {
                var frame = set.Frames[frameIndex];

                if (frame.Texture is LevelTexture texture && removedTextures.Contains(texture.UniqueID))
                {
                    frames.Add(new StrippedFrame(set, frameIndex, frame));
                    remaining--;
                }
            }

            if (remaining == 0)
                droppedSets.Add(new DroppedSet(set, setIndex));
        }

        return frames;
    }

    private static bool ValuesAreEqual(object? first, object? second)
    {
        if (first is null || second is null)
            return first is null && second is null;

        if (first is string || first is not IEnumerable)
            return ItemsAreEqual(first, second);

        return first is IEnumerable firstItems && second is IEnumerable secondItems &&
               firstItems.Cast<object?>().SequenceEqual(secondItems.Cast<object?>(), ItemComparer.Instance);
    }

    // The equality of the settings types is not uniform: some implement only IEquatable, some compare only a part of their values and
    // some have no equality at all. The default comparer of the runtime type uses IEquatable where it exists.
    private static bool ItemsAreEqual(object? first, object? second)
    {
        if (ReferenceEquals(first, second))
            return true;

        if (first is null || second is null || first.GetType() != second.GetType())
            return false;

        switch (first)
        {
            case WadSoundPath path:
                return path.Path == ((WadSoundPath)second).Path;

            case LevelTexture texture:
                return texture.UniqueID == ((LevelTexture)second).UniqueID && texture.Equals((LevelTexture)second);

            case AnimatedTextureSet set:
                return AnimatedSetsAreEqual(set, (AnimatedTextureSet)second);

            default:
                return s_defaultComparers.GetOrAdd(first.GetType(), CreateDefaultComparer).Equals(first, second);
        }
    }

    private static IEqualityComparer CreateDefaultComparer(Type type)
    {
        var defaultProperty = typeof(EqualityComparer<>).MakeGenericType(type).GetProperty(nameof(EqualityComparer<object>.Default));

        return defaultProperty?.GetValue(null) as IEqualityComparer ?? throw new InvalidOperationException("No default comparer for " + type + ".");
    }

    // AnimatedTextureSet.Equals compares only the frames, and the frames compare only their texture and coordinates.
    private static bool AnimatedSetsAreEqual(AnimatedTextureSet first, AnimatedTextureSet second)
    {
        return first.AnimationType == second.AnimationType &&
               first.Name == second.Name &&
               first.Fps == second.Fps &&
               first.UvRotate == second.UvRotate &&
               first.TenUvRotateDirection == second.TenUvRotateDirection &&
               first.TenUvRotateSpeed == second.TenUvRotateSpeed &&
               first.Frames.Count == second.Frames.Count &&
               first.Frames.Zip(second.Frames).All(pair => FramesAreEqual(pair.First, pair.Second));
    }

    private static bool FramesAreEqual(AnimatedTextureFrame first, AnimatedTextureFrame second)
    {
        bool sameTexture = ReferenceEquals(first.Texture, second.Texture) ||
                           (first.Texture is LevelTexture firstTexture && second.Texture is LevelTexture secondTexture && ItemsAreEqual(firstTexture, secondTexture));

        return sameTexture &&
               first.TexCoord0 == second.TexCoord0 &&
               first.TexCoord1 == second.TexCoord1 &&
               first.TexCoord2 == second.TexCoord2 &&
               first.TexCoord3 == second.TexCoord3 &&
               first.Repeat == second.Repeat;
    }

    private sealed class ItemComparer : IEqualityComparer<object?>
    {
        public static ItemComparer Instance { get; } = new();

        public new bool Equals(object? first, object? second)
            => ItemsAreEqual(first, second);

        public int GetHashCode(object? item)
            => 0;
    }
}
