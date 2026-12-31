using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.ObjectProperties;
using TombLib.Wad;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies what a level holds into the records of the extensions.
/// </summary>
/// <param name="ids">Numbers the rooms and the objects.</param>
public sealed class LevelReader(LevelIds ids)
{
    /// <summary>
    /// Gets the file of a level.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The full path, or <see langword="null"/> when the level was neither read from its file nor saved to it. An imported level names a file that can hold another level.</returns>
    public static string? GetFileName(Level level)
        => level.KnownFile is not null && level.Settings.LevelFilePath is { Length: > 0 } file ? file : null;

    /// <summary>
    /// Reads a level, on the UI thread.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="hasUnsavedChanges">Whether it has changes that were not saved.</param>
    /// <param name="revision">The revision of the level.</param>
    /// <returns>The copy.</returns>
    public LevelContent Read(Level level, bool hasUnsavedChanges, long revision) => new()
    {
        FileName = GetFileName(level),
        Engine = EngineCatalog.GetName(level.Settings.GameVersion),
        HasUnsavedChanges = hasUnsavedChanges,
        Revision = revision,
        LoadReport = ReadLoadReport(level),
        Setup = LevelSetupValues.Read(level.Settings),
        Rooms = [.. level.Rooms.Index().Where(static room => room.Item is not null).Select(room => ReadRoom(room.Item, room.Index))],
        CompiledRooms = [.. FindCompiledRooms(level).Select(ids.GetId)],
        Objects = [.. level.ExistingRooms.SelectMany(static room => room.AnyObjects).Select(instance => ReadObject(level.Settings, instance))],
        Files = [.. ReadFiles(level.Settings)],
        AnimatedTextures = [.. level.Settings.AnimatedTextureSets.Select(set => AnimatedTextureValues.Read(set, level.Settings))]
    };

    /// <summary>
    /// Reads some objects of a level, on the UI thread.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="wanted">The objects. One that is not in the level is left out.</param>
    /// <returns>The copies, in the order of the level.</returns>
    public IReadOnlyList<LevelObject> ReadObjects(Level level, IReadOnlySet<ObjectId> wanted)
        => wanted.Count == 0 ? [] : [.. level.ExistingRooms.SelectMany(static room => room.AnyObjects).Where(instance => wanted.Contains(ids.GetId(instance))).Select(instance => ReadObject(level.Settings, instance))];

    /// <summary>
    /// Gets the sectors of a rectangle.
    /// </summary>
    /// <param name="area">The rectangle, whose corners both count.</param>
    /// <returns>The sectors.</returns>
    public static SectorArea GetArea(RectangleInt2 area)
        => new(area.X0, area.Y0, area.Width + 1, area.Height + 1);

    /// <summary>
    /// Gets the rooms in the order in which the two compilers number them. The one that keeps the order has no use for the option.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The rooms.</returns>
    internal static IEnumerable<Room> FindCompiledRooms(Level level)
        => level.Settings.Engine.Options.IsUsed(LevelOption.RearrangeVerticalRooms) ? level.GetRearrangedRooms().Where(static room => room is not null) : level.ExistingRooms;

    private static LevelLoadReport? ReadLoadReport(Level level) => level.LoadWarnings is not { } warnings ? null : new LevelLoadReport
    {
        IsFromNewerVersion = level.Settings.HasUnknownData,
        IsDamaged = level.HasDamagedData,
        Repairs = level.RepairMessage,
        Warnings = [.. warnings]
    };

    /// <summary>
    /// Reads the files that a level uses.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The files.</returns>
    internal static IEnumerable<LevelFile> ReadFiles(LevelSettings settings)
    {
        IEnumerable<LevelFile> textures = settings.Textures.Where(static texture => !string.IsNullOrEmpty(texture.Path))
            .Select(texture => new LevelFile(LevelFileKind.Texture, settings.MakeAbsolute(texture.Path))
            {
                Problem = texture.LoadException?.Message,
                Width = texture.IsAvailable ? texture.Image.Width : null,
                Height = texture.IsAvailable ? texture.Image.Height : null
            });

        IEnumerable<LevelFile> wads = settings.Wads.Where(static wad => !string.IsNullOrEmpty(wad.Path))
            .Select(wad => new LevelFile(LevelFileKind.Wad, settings.MakeAbsolute(wad.Path))
            {
                Problem = wad.LoadException?.Message,
                Engine = wad.Wad is { } loaded ? EngineCatalog.GetName(loaded.GameVersion) : null
            });

        IEnumerable<LevelFile> models = settings.ImportedGeometries.Where(static geometry => !string.IsNullOrEmpty(geometry.Info.Path))
            .Select(geometry => new LevelFile(LevelFileKind.ImportedGeometry, settings.MakeAbsolute(geometry.Info.Path))
            {
                Problem = geometry.LoadException?.Message,
                Name = geometry.Info.Name,
                Scale = geometry.Info.Scale,
                TriangleCount = geometry.LoadedModel?.TotalTriangles,
                Size = geometry.LoadedModel is { } model ? model.BoundingBox.Maximum - model.BoundingBox.Minimum : null
            });

        return
        [
            .. textures,
            .. wads,
            .. settings.SoundCatalogs.SelectMany(catalog => Read(LevelFileKind.SoundCatalog, catalog.Path, catalog.LoadException)),
            .. models,
            .. Read(LevelFileKind.Font, settings.FontTextureFilePath),
            .. Read(LevelFileKind.Sky, settings.SkyTextureFilePath),
            .. Read(LevelFileKind.ExtraSprites, settings.Tr5ExtraSpritesFilePath)
        ];

        IEnumerable<LevelFile> Read(LevelFileKind kind, string? path, Exception? problem = null)
            => string.IsNullOrEmpty(path) ? [] : [new LevelFile(kind, settings.MakeAbsolute(path)) { Problem = problem?.Message }];
    }

    /// <summary>
    /// Gets the kind of an object.
    /// </summary>
    /// <param name="instance">The object.</param>
    /// <returns>The kind, <see cref="LevelObjectKind.Other"/> for one that has no name there.</returns>
    public static LevelObjectKind GetKind(ObjectInstance instance) => instance switch
    {
        MoveableInstance => LevelObjectKind.Moveable,
        StaticInstance => LevelObjectKind.Static,
        ImportedGeometryInstance => LevelObjectKind.ImportedGeometry,
        SpriteInstance => LevelObjectKind.Sprite,
        LightInstance => LevelObjectKind.Light,
        CameraInstance => LevelObjectKind.Camera,
        FlybyCameraInstance => LevelObjectKind.FlybyCamera,
        SinkInstance => LevelObjectKind.Sink,
        SoundSourceInstance => LevelObjectKind.SoundSource,
        VolumeInstance => LevelObjectKind.Volume,
        MemoInstance => LevelObjectKind.Memo,
        GhostBlockInstance => LevelObjectKind.GhostBlock,
        TriggerInstance => LevelObjectKind.Trigger,
        PortalInstance => LevelObjectKind.Portal,
        _ => LevelObjectKind.Other
    };

    /// <summary>
    /// Gets the slot that an object shows.
    /// </summary>
    /// <param name="instance">The object.</param>
    /// <returns>The slot, or <see langword="null"/> for an object without one.</returns>
    public static WadSlot? GetSlot(ObjectInstance instance) => instance switch
    {
        MoveableInstance moveable => WadSlots.GetSlot(moveable.WadObjectId),
        StaticInstance wadStatic => WadSlots.GetSlot(wadStatic.WadObjectId),
        SpriteInstance { Sequence: >= 0 } sprite => WadSlots.GetSlot(new WadSpriteSequenceId((uint)sprite.Sequence)),
        _ => null
    };

    /// <summary>
    /// Gets the type of a light or a trigger, or the shape of a volume.
    /// </summary>
    /// <param name="instance">The object.</param>
    /// <returns>The name, or <see langword="null"/> for an object of another kind.</returns>
    public static string? GetType(ObjectInstance instance) => instance switch
    {
        TriggerInstance trigger => trigger.TriggerType.ToString(),
        LightInstance light => light.Type.ToString(),
        VolumeInstance volume => volume.Shape().ToString(),
        _ => null
    };

    private LevelRoom ReadRoom(Room room, int number) => new()
    {
        Id = ids.GetId(room),
        Number = number,
        Name = room.Name,
        Position = room.WorldPos,
        Width = room.NumXSectors,
        Length = room.NumZSectors,
        Tags = [.. room.Properties.Tags],
        IsLocked = room.Properties.Locked,
        Settings = RoomSettingValues.Read(room.Properties, room.Level.Settings.Engine.Rooms),
        FlipMap = room.Alternated ? room.AlternateGroup : null,
        FlipRoom = GetRoom(room.AlternateOpposite),
        IsFlipped = room.IsAlternate
    };

    private LevelObject ReadObject(LevelSettings settings, ObjectInstance instance)
    {
        var trigger = instance as TriggerInstance;

        return new LevelObject
        {
            Id = ids.GetId(instance),
            Kind = GetKind(instance),
            Room = ids.GetId(instance.Room),
            Description = instance.ToShortString(),
            Position = (instance as PositionBasedObjectInstance)?.WorldPosition,
            Area = instance is SectorBasedObjectInstance sectors ? GetArea(sectors.Area) : null,
            RotationY = (instance as IRotateableY)?.RotationY,
            RotationX = (instance as IRotateableYX)?.RotationX,
            Roll = (instance as IRotateableYXRoll)?.Roll,
            Scale = (instance as IScaleable)?.Scale,
            Size = (instance as ISizeable)?.Size,
            Color = (instance as IColorable)?.Color,
            Slot = GetSlot(instance),
            GeometryFile = instance is ImportedGeometryInstance { Model.Info.Path: { Length: > 0 } path } ? settings.MakeAbsolute(path) : null,
            Ocb = (instance as ItemInstance)?.Ocb,
            LuaName = instance is IHasLuaName { LuaName: { Length: > 0 } name } ? name : null,
            ScriptId = (instance as IHasScriptID)?.ScriptId,
            Type = GetType(instance),
            LuaProperties = settings.Engine.Objects.HasLuaProperties && instance is ItemInstance item ? ItemLuaProperties.ValuesOf(item)?.GetAll().ToDictionary() : null,
            Text = (instance as MemoInstance)?.Text,
            Sound = instance is SoundSourceInstance { SoundId: >= 0 } source ? source.SoundId : null,
            Settings = ObjectSettingValues.Read(instance, settings),
            TargetObject = trigger?.Target is ObjectInstance target ? ids.GetId(target) : null,
            TargetRoom = GetRoom((instance as PortalInstance)?.AdjoiningRoom ?? trigger?.Target as Room),
            Trigger = trigger is null ? null : TriggerValues.Read(trigger, settings.Engine.Triggers, ids),
            Portal = instance is PortalInstance portal ? PortalValues.Read(portal) : null
        };
    }

    private RoomId? GetRoom(Room? room)
        => room is null ? null : ids.GetId(room);
}
