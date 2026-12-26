#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.ObjectProperties;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Triggers;
using TombLib.LuaProperties;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Reads the values of the objects of a level into the answers of the queries: one object in full for <c>objects.get</c>, and the parts of a kind (a light, a volume, a portal, a trigger) for the
/// lists of a kind. It reads and changes nothing.
/// </summary>
internal static class ObjectDetailsReader
{
    /// <summary>Reads an object in full.</summary>
    /// <param name="level">The level.</param>
    /// <param name="book">The addresses of the objects of the level.</param>
    /// <param name="entry">The object with its address.</param>
    /// <returns>The answer of <c>objects.get</c>.</returns>
    public static ObjectDetailsResult Read(Level level, ObjectAddressBook book, ObjectAddressBook.Entry entry)
    {
        ObjectInstance instance = entry.Instance;
        TRVersion.Game version = level.Settings.GameVersion;

        ObjectDetailsResult details = new(
            entry.Summary,
            entry.Fingerprint,
            string.Empty,
            Rotation(instance),
            instance is IColorable colorable ? ToColor(colorable.Color) : null,
            instance is IScaleable scaleable ? scaleable.Scale : null,
            SizeOf(instance, level.Settings),
            instance is ItemInstance item ? Item(item, version) : null,
            instance is LightInstance light ? Light(light) : null,
            instance is VolumeInstance volume ? Volume(volume, level.Settings) : null,
            instance is PortalInstance portal ? Portal(portal, level) : null,
            instance is TriggerInstance trigger ? Trigger(trigger, level, book) : null,
            instance is CameraInstance camera ? new CameraDetails(camera.CameraMode, camera.MoveTimer, camera.GlideOut) : null,
            instance is FlybyCameraInstance flyby ? new FlybyDetails(flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags, flyby.Speed, flyby.Fov) : null,
            instance is SinkInstance sink ? sink.Strength : null,
            instance is SoundSourceInstance sound ? new SoundSourceDetails(sound.SoundId, sound.SoundNameToDisplay, sound.PlayMode) : null,
            instance is SpriteInstance sprite ? new SpriteDetails(sprite.Sequence, sprite.Frame) : null,
            instance is MemoInstance memo ? new MemoDetails(memo.Text ?? string.Empty, memo.AlwaysDisplay) : null,
            instance is ImportedGeometryInstance geometry ? ImportedGeometry(geometry) : null,
            instance is GhostBlockInstance ghost ? GhostBlock(ghost) : null,
            TriggeredBy(level, book, instance));

        return details with { StateFingerprint = QueryFingerprint.Of(details) };
    }

    /// <summary>Measures an object as it stands in its room, with its scale and before its rotation.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level, whose wads hold the meshes and whose headroom is the height of Lara.</param>
    /// <returns>The size, or <see langword="null"/> for an object without one.</returns>
    public static MeasuredSize? SizeOf(ObjectInstance instance, LevelSettings settings)
    {
        int laraHeight = MovementProfile.Of(settings).Headroom;

        return instance switch
        {
            ISizeable sizeable => MeasuredSize.Of(sizeable.Size, laraHeight),
            StaticInstance staticMesh => MeasuredSize.OfMeshes(settings.WadTryGetStatic(staticMesh.WadObjectId), staticMesh.Scale, laraHeight),
            MoveableInstance moveable => MeasuredSize.OfMeshes(settings.WadTryGetMoveable(moveable.WadObjectId), laraHeight: laraHeight),
            ImportedGeometryInstance { Model: { } model } geometry => MeasuredSize.OfModel(model, geometry.Scale, laraHeight),
            _ => null
        };
    }

    /// <summary>Reads the settings of a light.</summary>
    /// <param name="light">The light.</param>
    /// <returns>The settings.</returns>
    public static LightDetails Light(LightInstance light)
    {
        return new LightDetails(
            light.Type,
            ToColor(light.Color),
            light.Intensity,
            light.InnerRange,
            light.OuterRange,
            light.InnerAngle,
            light.OuterAngle,
            light.Enabled,
            light.Quality,
            light.IsObstructedByRoomGeometry,
            light.IsDynamicallyUsed,
            light.IsStaticallyUsed,
            light.IsUsedForImportedGeometry,
            light.CastDynamicShadows);
    }

    /// <summary>Reads the shape, the size and the event set of a volume.</summary>
    /// <param name="volume">The volume.</param>
    /// <param name="settings">The settings of the level, which hold the event sets.</param>
    /// <returns>The parts of the volume.</returns>
    public static VolumeDetails Volume(VolumeInstance volume, LevelSettings settings)
    {
        EventSet? eventSet = volume.EventSet;
        int eventSetIndex = eventSet is null ? -1 : settings.VolumeEventSets.FindIndex(candidate => ReferenceEquals(candidate, eventSet));

        return new VolumeDetails(
            volume.Shape(),
            volume is BoxVolumeInstance box ? new ObjectSize(box.Size.X, box.Size.Y, box.Size.Z) : null,
            volume is SphereVolumeInstance sphere ? sphere.Size : null,
            volume.Enabled,
            volume.DetectInAdjacentRooms,
            eventSet?.Name,
            eventSetIndex >= 0 ? eventSetIndex : null);
    }

    /// <summary>Reads the direction, the destination and the faces of a portal.</summary>
    /// <param name="portal">The portal.</param>
    /// <param name="level">The level.</param>
    /// <returns>The parts of the portal.</returns>
    public static PortalDetails Portal(PortalInstance portal, Level level)
    {
        int destination = portal.AdjoiningRoom is { } room ? Array.IndexOf(level.Rooms, room) : -1;

        PortalProperties reflect = portal.Properties;
        PortalReflections? reflections = level.Settings.Engine.Objects.HasPortalMirror
            ? new PortalReflections(reflect.ReflectLara, reflect.ReflectMoveables, reflect.ReflectStatics, reflect.ReflectSprites, reflect.ReflectLights)
            : null;

        return new PortalDetails(portal.Direction, destination >= 0 ? destination : null, portal.Opacity, portal.IsTraversable, portal.Effect == PortalEffectType.ClassicMirror, reflections);
    }

    /// <summary>Lists the portals of one room or of every room with their addresses.</summary>
    /// <param name="book">The addresses of the objects of the level.</param>
    /// <param name="slot">The slot of the room, or <see langword="null"/> for every room.</param>
    /// <param name="level">The level.</param>
    /// <returns>The portals, by room and then by index.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The slot names no room.</exception>
    public static PortalEntry[] Portals(ObjectAddressBook book, int? slot, Level level)
        => [.. book.ListOf<PortalInstance>(slot).Select(entry => new PortalEntry(entry.Summary, entry.Fingerprint, Portal((PortalInstance)entry.Instance, level)))];

    /// <summary>Reads a light with its address.</summary>
    /// <param name="entry">The light with its address.</param>
    /// <returns>The light as the queries list it.</returns>
    public static LightEntry LightEntryOf(ObjectAddressBook.Entry entry)
    {
        var light = (LightInstance)entry.Instance;

        return new LightEntry(entry.Summary, entry.Fingerprint, RotationYX(light), Light(light));
    }

    /// <summary>Reads a trigger with its address.</summary>
    /// <param name="entry">The trigger with its address.</param>
    /// <param name="level">The level.</param>
    /// <param name="book">The addresses of the objects of the level, for a parameter that names an object.</param>
    /// <returns>The trigger as the queries list it.</returns>
    public static TriggerEntry TriggerEntryOf(ObjectAddressBook.Entry entry, Level level, ObjectAddressBook book)
        => new(entry.Summary, entry.Fingerprint, Trigger((TriggerInstance)entry.Instance, level, book));

    /// <summary>Reads the type, the target and the parameters of a trigger.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <param name="level">The level.</param>
    /// <param name="book">The addresses of the objects of the level, for a parameter that names an object.</param>
    /// <returns>The parts of the trigger.</returns>
    public static TriggerDetails Trigger(TriggerInstance trigger, Level level, ObjectAddressBook book)
    {
        return new TriggerDetails(
            trigger.TriggerType,
            trigger.TargetType,
            Parameter(trigger.Target, trigger, level, book, static slots => slots.Target),
            Parameter(trigger.Timer, trigger, level, book, static slots => slots.Timer),
            Parameter(trigger.Extra, trigger, level, book, static slots => slots.Extra),
            Parameter(trigger.Plugin, trigger, level, book, static slots => slots.Plugin),
            trigger.OneShot,
            trigger.CodeBits);
    }

    private static TriggerParameter? Parameter(ITriggerParameter? parameter, TriggerInstance owner, Level level, ObjectAddressBook book, Func<TriggerSlots, TriggerSlot> slotOf)
    {
        switch (parameter)
        {
            // A trigger that names itself has no target; the editor shows it as none.
            case null:
            case TriggerInstance self when ReferenceEquals(self, owner):
                return null;

            case TriggerParameterUshort number:
                int value = NumberOf(number, owner, level, slotOf);

                return new TriggerParameter(TriggerParameterKind.Number, number.Name ?? value.ToString(), value, null, null, null, null);

            case TriggerParameterString text:
                return new TriggerParameter(TriggerParameterKind.Text, text.Value ?? string.Empty, null, text.Value ?? string.Empty, null, null, null);

            case Room room:
                int slot = Array.IndexOf(level.Rooms, room);

                return new TriggerParameter(TriggerParameterKind.Room, room.Name ?? string.Empty, null, null, null, null, slot >= 0 ? slot : null);

            case ObjectInstance instance:
                ObjectAddressBook.Entry? entry = book.Find(instance);

                return new TriggerParameter(TriggerParameterKind.Object, instance.ToShortString(), null, null, entry?.Summary, entry?.Fingerprint, null);

            default:
                return new TriggerParameter(TriggerParameterKind.Text, parameter.ToString() ?? string.Empty, null, parameter.ToString(), null, null, null);
        }
    }

    // Only a number of all 16 bits can be a negative one, and what a parameter takes is not read for the others: a level has thousands of triggers.
    private static int NumberOf(TriggerParameterUshort number, TriggerInstance owner, Level level, Func<TriggerSlots, TriggerSlot> slotOf)
    {
        if (number.Key <= short.MaxValue)
            return number.Key;

        TriggerSlots slots = TriggerSlots.For(level.Settings, owner.TriggerType, owner.TargetType, owner.Target, owner.Timer, owner.Plugin, owner);

        return slotOf(slots).NumberOf(number);
    }

    /// <summary>Reads the rotation of an object that turns.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The rotation in degrees, or <see langword="null"/> for an object that does not turn.</returns>
    public static ObjectRotation? Rotation(ObjectInstance instance)
        => instance switch
        {
            IRotateableYXRoll rolling => new ObjectRotation(rolling.RotationY, rolling.RotationX, rolling.Roll),
            IRotateableYX tilting => RotationYX(tilting),
            IRotateableY turning => new ObjectRotation(turning.RotationY, null, null),
            _ => null
        };

    /// <summary>Reads the rotation of an object that turns and tilts, such as a light.</summary>
    /// <param name="tilting">The object.</param>
    /// <returns>The rotation in degrees, without a roll.</returns>
    public static ObjectRotation RotationYX(IRotateableYX tilting)
        => new(tilting.RotationY, tilting.RotationX, null);

    private static ItemDetails Item(ItemInstance item, TRVersion.Game version)
    {
        TRVersion.Game native = version.Native();
        ItemType type = item.ItemType;
        MoveableInstance? moveable = item as MoveableInstance;

        LuaPropertyContainer? properties = ItemLuaProperties.ValuesOf(item);

        return new ItemDetails(
            type.IsStatic ? type.StaticId.TypeId : type.MoveableId.TypeId,
            type.IsStatic ? type.StaticId.ShortName(native) : type.MoveableId.ShortName(native),
            item.Ocb,
            moveable?.Invisible,
            moveable?.ClearBody,
            moveable?.CodeBits,
            properties is null ? [] : [.. properties.GetAll().OrderBy(static property => property.Key, StringComparer.Ordinal).Select(static property => new LuaPropertyValue(property.Key, property.Value))],
            item is StaticInstance && EngineSpec.OfOrUnknown(version).Objects.HasStaticOcb ? NgStaticFlagValues.Read(item.Ocb) : null);
    }

    private static ImportedGeometryDetails ImportedGeometry(ImportedGeometryInstance geometry)
    {
        return new ImportedGeometryDetails(
            geometry.Model?.Info.Name,
            geometry.Model?.Info.Path,
            geometry.LightingModel,
            geometry.SharpEdges,
            geometry.Hidden,
            geometry.UseAlphaTestInsteadOfAlphaBlend);
    }

    private static IReadOnlyList<TriggerEntry> TriggeredBy(Level level, ObjectAddressBook book, ObjectInstance instance)
        => [.. level.GetAllTriggersPointingToObject(instance).Select(book.Find).OfType<ObjectAddressBook.Entry>().Select(entry => TriggerEntryOf(entry, level, book))];

    private static GhostBlockDetails GhostBlock(GhostBlockInstance ghost)
    {
        return new GhostBlockDetails(
            Offsets(ghost.Floor),
            Offsets(ghost.Ceiling),
            CornersWithoutEffect(ghost),
            SplitOf(ghost.Floor),
            SplitOf(ghost.Ceiling),
            GhostBlockShapeEdit.GetStepHalf(ghost.Floor),
            GhostBlockShapeEdit.GetStepHalf(ghost.Ceiling),
            ghost.HasWallHalf);

        static DiagonalSplit? SplitOf(SectorSurface offsets)
            => offsets.DiagonalSplit == DiagonalSplit.None ? null : offsets.DiagonalSplit;
    }

    private static string? CornersWithoutEffect(GhostBlockInstance ghost)
    {
        (SectorEdge Corner, string Name)[] corners = [(SectorEdge.XnZn, "xnZn"), (SectorEdge.XpZn, "xpZn"), (SectorEdge.XpZp, "xpZp"), (SectorEdge.XnZp, "xnZp")];
        string hidden = string.Join(", ", corners.Where(corner => ghost.IsHiddenCorner(corner.Corner)).Select(static corner => corner.Name));

        return hidden.Length > 0 ? hidden : null;
    }

    private static CornerOffsets Offsets(SectorSurface surface)
        => new(surface.XnZn, surface.XpZn, surface.XpZp, surface.XnZp);

    private static ColorValue ToColor(Vector3 color)
        => new(color.X, color.Y, color.Z);
}
