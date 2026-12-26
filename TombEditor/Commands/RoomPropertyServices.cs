#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that read rooms and change their properties (see the remarks of <see cref="RoomServices"/>).
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="roomNames">Renames rooms.</param>
public sealed class RoomPropertyServices(LevelSession session, EditorUndoManager history, ILevelDocument document, RoomNames roomNames)
{
    private Level Level
        => session.Level;

    /// <summary>Gets the slot of a room in the level.</summary>
    /// <param name="room">The room, which must be a room of the level.</param>
    /// <returns>The slot.</returns>
    public int GetSlot(Room room)
        => RoomLookup.GetSlot(Level, room);

    /// <summary>Lists every room of the level with its slot, name, position, size, flags, flip relation and tags. A read-back that changes nothing.</summary>
    /// <returns>The rooms, in the order of the slots.</returns>
    public RoomListResult List()
    {
        Room?[] slots = Level.Rooms;
        var rooms = new List<RoomSummary>();

        for (int slot = 0; slot < slots.Length; slot++)
        {
            if (slots[slot] is { } room)
                rooms.Add(Summarize(slot, room));
        }

        return new RoomListResult(rooms);
    }

    /// <summary>Reads one room in full: what <see cref="List"/> gives for it, its type, ambient light and effects, its height range and its portals. A read-back that changes nothing.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The room.</returns>
    public RoomDetailsResult Get(RoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RoomProperties properties = room.Properties;
        var book = new ObjectAddressBook(Level);

        RoomDetailsResult details = new(
            Summarize(arguments.Room, room),
            properties.Type,
            properties.TypeStrength,
            new ColorValue(properties.AmbientLight.X, properties.AmbientLight.Y, properties.AmbientLight.Z),
            (RoomEffect)properties.LightEffect,
            properties.LightEffectStrength,
            properties.LightInterpolationMode,
            properties.Reverberation,
            room.GetLowestCorner(),
            room.GetHighestCorner(),
            ObjectDetailsReader.Portals(book, arguments.Room, Level),
            book.ObjectsOf(room).Count,
            book.FingerprintOf(room),
            string.Empty);

        return details with { Fingerprint = QueryFingerprint.Of(details) };
    }

    /// <summary>Sets or toggles a flag of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomFlagResult SetFlag(SetRoomFlagArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RoomProperties properties = room.Properties;
        RoomRules rules = Level.Settings.Engine.Rooms;

        // The flags that the game version does not have are refused with the words of the old toast.
        (bool Supported, string Feature, Action<bool> Set) flag = arguments.Flag switch
        {
            RoomFlag.Outside => (true, string.Empty, state => properties.FlagOutside = state),
            RoomFlag.Skybox => (true, string.Empty, state => properties.FlagHorizon = state),
            RoomFlag.NoLensflare => (rules.HasLensFlareSwitch, "NL flag", state => properties.FlagNoLensflare = state),
            RoomFlag.NoPathfinding => (true, string.Empty, state => properties.FlagExcludeFromPathFinding = state),
            RoomFlag.Cold => (rules.HasCold, "Cold flag", state => properties.FlagCold = state),
            RoomFlag.NoCaustics => (rules.HasCausticsSwitch, "No caustics", state => properties.FlagNoCaustics = state),
            RoomFlag.Damage => (rules.HasDamage, "Damage flag", state => properties.FlagDamage = state),
            RoomFlag.Locked => (true, string.Empty, state => properties.Locked = state),
            RoomFlag.Hidden => (true, string.Empty, state => properties.Hidden = state),
            _ => throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} is not known.")
        };

        if (!flag.Supported)
            throw new CommandRefusedException(flag.Feature + " is not supported in current game version.", PopupType.Info);

        bool current = IsFlagSet(properties, arguments.Flag);
        bool value = arguments.Value ?? !current;

        // Setting a flag to the value that it has is no change, so it is no step of the history either.
        if (value != current)
        {
            history.PushRoomPropertiesChanged(room);
            flag.Set(value);
            document.AnnounceRoomPropertiesChange(room);
        }

        return new RoomFlagResult(arguments.Room, value);
    }

    /// <summary>Changes the environment of a room: its type and type strength, light effect and effect strength, light interpolation, reverb and tags, with the checks of the room options panel for the game version.</summary>
    /// <param name="arguments">The arguments; a value that is left out stays as it is.</param>
    /// <returns>The room after the edit and the values that changed.</returns>
    public RoomEditResult Edit(EditRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RoomProperties properties = room.Properties;
        LevelSettings settings = Level.Settings;
        var changed = new List<string>();

        // Every value is checked before anything changes, so a refusal leaves the room as it was.
        (RoomType type, int strength) = CheckType(arguments, properties, settings);
        CheckLighting(arguments, settings);
        CheckReverberation(arguments, settings);
        List<string>? tags = CheckTags(arguments);

        // The values that differ from the room are the change.
        changed.AddIf("type", type != properties.Type);
        changed.AddIf("typeStrength", strength != properties.TypeStrength);
        changed.AddIf("effect", arguments.Effect is { } newEffect && (RoomLightEffect)newEffect != properties.LightEffect);
        changed.AddIf("effectStrength", arguments.EffectStrength is { } newEffectStrength && newEffectStrength != properties.LightEffectStrength);
        changed.AddIf("lightInterpolation", arguments.LightInterpolation is { } newInterpolation && newInterpolation != properties.LightInterpolationMode);
        changed.AddIf("reverberation", arguments.Reverberation is { } newReverb && newReverb != properties.Reverberation);
        changed.AddIf("tags", tags is not null && !tags.SequenceEqual(properties.Tags, StringComparer.Ordinal));

        if (changed.Count > 0)
        {
            history.PushRoomPropertiesChanged(room);

            properties.Type = type;
            properties.TypeStrength = (byte)strength;
            properties.LightEffect = arguments.Effect is { } setEffect ? (RoomLightEffect)setEffect : properties.LightEffect;
            properties.LightEffectStrength = arguments.EffectStrength is { } setEffectStrength ? (byte)setEffectStrength : properties.LightEffectStrength;
            properties.LightInterpolationMode = arguments.LightInterpolation ?? properties.LightInterpolationMode;
            properties.Reverberation = arguments.Reverberation is { } setReverb ? (byte)setReverb : properties.Reverberation;
            properties.Tags = tags ?? properties.Tags;

            document.AnnounceRoomPropertiesChange(room);
        }

        return new RoomEditResult(Get(new RoomArguments(arguments.Room)), changed);
    }

    // The room type and its strength that the edit gives the room; a new type starts at the weakest strength, as the room options panel sets it.
    private static (RoomType Type, int Strength) CheckType(EditRoomArguments arguments, RoomProperties properties, LevelSettings settings)
    {
        RoomType type = arguments.Type ?? properties.Type;
        TRVersion.Game version = settings.GameVersion;
        IReadOnlyList<RoomType> types = settings.Engine.Rooms.Types;

        if (arguments.Type is { } newType && !types.Contains(newType))
        {
            throw new CommandRefusedException(
                $"A room in {version} cannot be {EnumNames.Of(newType)}; rain and snow rooms are TRNG only (Tomb Engine sets rain and snow by triggers or the script), quicksand is from TR3 on. The room types of {version}: {string.Join(", ", types.Select(EnumNames.Of))}.",
                PopupType.Info);
        }

        int strength = arguments.TypeStrength ?? (type == properties.Type ? properties.TypeStrength : 0);
        int maxStrength = settings.Engine.Rooms.MaxTypeStrength(type);

        if (arguments.TypeStrength is { } givenStrength && (givenStrength < 0 || givenStrength > maxStrength))
        {
            throw new CommandInvalidArgumentsException(maxStrength == 0
                ? $"A {EnumNames.Of(type)} room has no strength; only the rain and snow rooms of TRNG have one. Leave typeStrength out or pass 0."
                : $"The strength {givenStrength} of a {EnumNames.Of(type)} room is out of range; give from 0 to {maxStrength}.");
        }

        return (type, strength);
    }

    // Checks the light effect, its strength and the light interpolation that the edit gives.
    private static void CheckLighting(EditRoomArguments arguments, LevelSettings settings)
    {
        if ((arguments.Effect is not null || arguments.EffectStrength is not null) && !settings.Engine.Rooms.HasLightEffect)
            throw new CommandRefusedException($"The rooms of {settings.GameVersion} have no light effect; it is from TR2 on.", PopupType.Info);

        if (arguments.Effect is { } effect && !Enum.IsDefined(effect))
            throw new CommandInvalidArgumentsException($"The light effect {effect} is not known.");

        if (arguments.EffectStrength is { } effectStrength && (effectStrength < 0 || effectStrength > RoomRules.MaxEffectStrength))
            throw new CommandInvalidArgumentsException($"The strength {effectStrength} of the light effect is out of range; give from 0 to {RoomRules.MaxEffectStrength}.");

        if (arguments.LightInterpolation is { } interpolation && !Enum.IsDefined(interpolation))
            throw new CommandInvalidArgumentsException($"The light interpolation {interpolation} is not known.");
    }

    // Checks the reverb that the edit gives against the game version and the reverbs that the level has.
    private static void CheckReverberation(EditRoomArguments arguments, LevelSettings settings)
    {
        if (arguments.Reverberation is not { } reverb)
            return;

        if (!settings.Engine.Rooms.HasReverb)
            throw new CommandRefusedException($"The rooms of {settings.GameVersion} have no reverb; it is from TR3 on.", PopupType.Info);

        int count = settings.Engine.Rooms.ReverbCount(settings);

        if (reverb < 0 || reverb >= count)
            throw new CommandInvalidArgumentsException($"The reverb {reverb} is out of range; give from 0 to {count - 1} (rooms.get describes the numbers).");
    }

    // The tags that the edit gives the room, or null when it leaves them.
    private static List<string>? CheckTags(EditRoomArguments arguments)
    {
        if (arguments.Tags is not { } givenTags)
            return null;

        if (RoomTags.FindInvalid(givenTags) is { } invalid)
            throw new CommandInvalidArgumentsException($"The tag '{invalid}' is empty or has a space; a tag is one word, so give each word as a tag of its own.");

        return RoomTags.Parse(string.Join(' ', givenTags));
    }

    /// <summary>Renames a room.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult Rename(RenameRoomArguments arguments)
    {
        // The arguments come from JSON, where a name can be null although the record says that it cannot.
        if (arguments.Name is null)
            throw new CommandInvalidArgumentsException("The name of the room is missing.");

        roomNames.Rename(RoomLookup.Get(Level, arguments.Room), arguments.Name);

        return new RoomResult(arguments.Room);
    }

    // The flags that rooms.set-flag sets, read from the properties of a room.
    private static bool IsFlagSet(RoomProperties properties, RoomFlag flag)
        => flag switch
        {
            RoomFlag.Outside => properties.FlagOutside,
            RoomFlag.Skybox => properties.FlagHorizon,
            RoomFlag.NoLensflare => properties.FlagNoLensflare,
            RoomFlag.NoPathfinding => properties.FlagExcludeFromPathFinding,
            RoomFlag.Cold => properties.FlagCold,
            RoomFlag.NoCaustics => properties.FlagNoCaustics,
            RoomFlag.Damage => properties.FlagDamage,
            RoomFlag.Locked => properties.Locked,
            RoomFlag.Hidden => properties.Hidden,
            _ => throw new CommandInvalidArgumentsException($"The flag {flag} is not known.")
        };

    private RoomSummary Summarize(int slot, Room room)
    {
        RoomFlipInfo? flip = room.AlternateOpposite is { } opposite
            ? new RoomFlipInfo(Array.IndexOf(Level.Rooms, opposite) is >= 0 and var partner ? partner : null, room.IsAlternate, room.AlternateGroup >= 0 ? room.AlternateGroup : null)
            : null;

        return new RoomSummary(
            slot,
            room.Name,
            room.Position.X,
            room.Position.Y,
            room.Position.Z,
            room.NumXSectors,
            room.NumZSectors,
            [.. Enum.GetValues<RoomFlag>().Where(flag => IsFlagSet(room.Properties, flag))],
            flip,
            [.. room.Properties.Tags]);
    }
}
