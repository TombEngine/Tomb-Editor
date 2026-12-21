#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Commands.LevelInfo;

/// <summary>
/// The Queries of the Level info group (<see cref="ILevelInfoServices"/>). The service holds no state: it reads the editor of the accessor when a query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class LevelInfoServices(EditorAccessor editor) : ILevelInfoServices
{
    private Level Level
        => editor.Current.Level;

    /// <inheritdoc />
    public LevelSummaryResult Summary()
    {
        Level level = Level;
        LevelSettings settings = level.Settings;
        List<Room> rooms = level.ExistingRooms;
        List<ObjectInstance> objects = [.. rooms.SelectMany(ObjectList.Of)];
        Room? laraRoom = objects.OfType<MoveableInstance>().FirstOrDefault(static moveable => moveable.WadObjectId == WadMoveableId.Lara)?.Room;

        ReferencedFile[] allWads = [.. settings.Wads.Select(static (wad, index) => new ReferencedFile(index, wad.Path ?? string.Empty, wad.Wad is not null, wad.LoadException?.Message))];
        ReferencedFile[] allCatalogs = [.. settings.SoundCatalogs.Select(static (catalog, index) => new ReferencedFile(index, catalog.Path ?? string.Empty, catalog.Sounds is not null, catalog.LoadException?.Message))];
        (IReadOnlyList<ReferencedFile> wads, int moreWads) = AnswerPage.Take(allWads, 0, AnswerPage.MaxLimit);
        (IReadOnlyList<ReferencedFile> catalogs, int moreCatalogs) = AnswerPage.Take(allCatalogs, 0, AnswerPage.MaxLimit);

        LevelSummaryResult summary = new(
            settings.GameVersion,
            editor.Current.HasUnsavedChanges,
            rooms.Count,
            level.Rooms.Length,
            [.. rooms.Where(static room => room.Alternated && room.AlternateGroup >= 0).Select(static room => (int)room.AlternateGroup).Distinct().Order()],
            laraRoom is null ? null : RoomLookup.GetSlot(level, laraRoom),
            [.. objects.GroupBy(ObjectList.KindOf).OrderBy(static group => group.Key, StringComparer.Ordinal).Select(static group => new ObjectKindCount(group.Key, group.Count()))],
            Paths(settings),
            wads,
            moreWads,
            catalogs,
            moreCatalogs,
            settings.Textures.Count,
            settings.AnimatedTextureSets.Count,
            settings.ImportedGeometries.Count,
            settings.VolumeEventSets.Count,
            settings.GlobalEventSets.Count,
            new ColorValue(settings.DefaultAmbientLight.X, settings.DefaultAmbientLight.Y, settings.DefaultAmbientLight.Z),
            settings.DefaultLightQuality,
            string.Empty);

        return summary with { Fingerprint = QueryFingerprint.Of(summary) };
    }

    /// <inheritdoc />
    public PortalListResult ListPortals(RoomScopeArguments arguments)
    {
        Level level = Level;
        PortalEntry[] portals = ObjectDetailsReader.Portals(new ObjectAddressBook(level), arguments.Room, level);
        (IReadOnlyList<PortalEntry> page, int remaining) = AnswerPage.Take(portals, arguments.Offset, arguments.Limit);

        var result = new PortalListResult(page, portals.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public TriggerListResult ListTriggers(RoomScopeArguments arguments)
    {
        Level level = Level;
        var book = new ObjectAddressBook(level);
        TriggerEntry[] triggers = [.. book.ListOf<TriggerInstance>(arguments.Room).Select(entry => ObjectDetailsReader.TriggerEntryOf(entry, level, book))];
        (IReadOnlyList<TriggerEntry> page, int remaining) = AnswerPage.Take(triggers, arguments.Offset, arguments.Limit);

        var result = new TriggerListResult(page, triggers.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public LightListResult ListLights(RoomScopeArguments arguments)
    {
        LightEntry[] lights = [.. new ObjectAddressBook(Level).ListOf<LightInstance>(arguments.Room).Select(ObjectDetailsReader.LightEntryOf)];
        (IReadOnlyList<LightEntry> page, int remaining) = AnswerPage.Take(lights, arguments.Offset, arguments.Limit);

        var result = new LightListResult(page, lights.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public VolumeListResult ListVolumes(RoomScopeArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        VolumeEntry[] volumes = [.. new ObjectAddressBook(Level).ListOf<VolumeInstance>(arguments.Room)
            .Select(entry => new VolumeEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.Rotation(entry.Instance), ObjectDetailsReader.Volume((VolumeInstance)entry.Instance, settings)))];
        (IReadOnlyList<VolumeEntry> page, int remaining) = AnswerPage.Take(volumes, arguments.Offset, arguments.Limit);

        var result = new VolumeListResult(page, volumes.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public EventSetListResult ListEventSets()
    {
        LevelSettings settings = Level.Settings;
        List<VolumeInstance> volumes = [.. Level.ExistingRooms.SelectMany(static room => room.Volumes)];

        EventSetInfo[] volumeSets = [.. settings.VolumeEventSets.Select((set, index) => Describe(set, index, volumes.Count(volume => ReferenceEquals(volume.EventSet, set))))];
        EventSetInfo[] globalSets = [.. settings.GlobalEventSets.Select((set, index) => Describe(set, index, 0))];

        return new EventSetListResult(volumeSets, globalSets, QueryFingerprint.Of((volumeSets, globalSets)));
    }

    /// <inheritdoc />
    public TextureListResult ListTextures()
    {
        List<LevelTexture> textures = Level.Settings.Textures;

        LevelTextureInfo[] levelTextures = [.. textures.Select(static (texture, index) => new LevelTextureInfo(
            index,
            string.IsNullOrEmpty(texture.Path) ? string.Empty : Path.GetFileNameWithoutExtension(texture.Path),
            texture.Path,
            texture.IsAvailable,
            texture.IsAvailable ? texture.Image.Width : 0,
            texture.IsAvailable ? texture.Image.Height : 0,
            texture.LoadException?.Message))];

        AnimatedSetInfo[] animatedSets = [.. Level.Settings.AnimatedTextureSets.Select((set, index) => new AnimatedSetInfo(
            index,
            set.Name,
            set.AnimationType,
            set.Fps,
            set.UvRotate,
            set.TenUvRotateDirection,
            set.TenUvRotateSpeed,
            [.. set.Frames.Select(frame => Describe(frame, textures))]))];

        return new TextureListResult(levelTextures, animatedSets, QueryFingerprint.Of((levelTextures, animatedSets)));
    }

    private static LevelPaths Paths(LevelSettings settings)
    {
        return new LevelPaths(
            string.IsNullOrEmpty(settings.LevelFilePath) ? null : settings.LevelFilePath,
            settings.MakeAbsolute(settings.GameDirectory),
            settings.MakeAbsolute(settings.GameLevelFilePath),
            settings.MakeAbsolute(settings.GameExecutableFilePath),
            settings.MakeAbsolute(settings.ScriptDirectory),
            settings.GameVersion == TRVersion.Game.TombEngine ? settings.MakeAbsolute(settings.TenLuaScriptFile) : null);
    }

    private static EventSetInfo Describe(EventSet set, int index, int volumes)
    {
        IReadOnlyList<VolumeActivator>? activators = set is VolumeEventSet volumeSet
            ? VolumeActivatorFlags.ToActivators(volumeSet.Activators)
            : null;

        EventInfo[] events = [.. set.Events.Where(static pair => !pair.Value.Empty).OrderBy(static pair => pair.Key).Select(static pair => Describe(pair.Key, pair.Value))];

        return new EventSetInfo(index, set.Name ?? string.Empty, set.Folder ?? string.Empty, activators, events, volumes);
    }

    private static EventInfo Describe(EventType type, Event value)
    {
        bool script = value.Mode == EventSetMode.LevelScript;

        return new EventInfo(type, value.Mode, script ? value.Function : null, script ? value.Argument : null, script ? 0 : value.Nodes.Count, value.CallCounter, value.Enabled);
    }

    private static AnimatedFrameInfo Describe(AnimatedTextureFrame frame, List<LevelTexture> textures)
    {
        int texture = frame.Texture is LevelTexture levelTexture ? textures.FindIndex(candidate => ReferenceEquals(candidate, levelTexture)) : -1;
        Rectangle2 area = Rectangle2.FromCoordinates(frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3);

        return new AnimatedFrameInfo(texture >= 0 ? texture : null, TextureRect.From(area), frame.Repeat);
    }
}
