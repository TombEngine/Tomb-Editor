using System.Collections;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Wad;

namespace TombLib.Tests.LevelData;

// What the compilers make of rooms, lights, sectors and triggers.
// What the level has is read from the tables that the compiler writes; TRX gets some of it in data beside the level of the original game.
public partial class EngineRulesGoldenTests
{
    private const short LowFlipGroup = 2;
    private const short HighFlipGroup = 12;
    private const byte OfferedReverb = 3;
    private const byte ExtraReverb = 40;

    private static readonly Dictionary<string, Action<RoomProperties>> s_roomKinds = new(StringComparer.Ordinal)
    {
        ["a plain room"] = static _ => { },
        ["a water room"] = static room => room.Type = RoomType.Water,
        ["a quicksand room"] = static room => room.Type = RoomType.Quicksand,
        ["a rain room"] = static room => room.Type = RoomType.Rain,
        ["a snow room"] = static room => room.Type = RoomType.Snow,
        ["a room with horizon"] = static room => room.FlagHorizon = true,
        ["a room with wind"] = static room => room.FlagOutside = true,
        ["a room with damage"] = static room => room.FlagDamage = true,
        ["a cold room"] = static room => room.FlagCold = true,
        ["a room without lens flare"] = static room => room.FlagNoLensflare = true,
        ["a room without caustics"] = static room => room.FlagNoCaustics = true,
        ["a room with reflection"] = static room => room.LightEffect = RoomLightEffect.Reflection,
        ["a room with glow"] = static room => room.LightEffect = RoomLightEffect.Glow,
        ["a room with movement or flicker"] = static room => room.LightEffect = RoomLightEffect.Movement,
        ["a room with glow and movement or sunset"] = static room => room.LightEffect = RoomLightEffect.GlowAndMovement,
        ["a room with mist"] = static room => room.LightEffect = RoomLightEffect.Mist
    };

    private static readonly Dictionary<string, SectorFlags> s_sectorFlags = new(StringComparer.Ordinal)
    {
        ["a climbable wall"] = SectorFlags.ClimbPositiveX,
        ["a monkey swing"] = SectorFlags.Monkey,
        ["a climbable wall and a monkey swing"] = SectorFlags.ClimbPositiveX | SectorFlags.Monkey,
        ["a trigger triggerer"] = SectorFlags.TriggerTriggerer,
        ["a beetle flag"] = SectorFlags.Beetle,
        ["a trigger triggerer and a beetle flag"] = SectorFlags.TriggerTriggerer | SectorFlags.Beetle,
        ["a death flag"] = SectorFlags.DeathFire
    };

    private static readonly string[] s_reverbs = ["offered reverb", "extra reverb"];
    private static readonly string[] s_flipGroups = ["low flip group", "high flip group"];
    private static readonly string[] s_splits = ["split floor", "split ceiling"];
    private static readonly LightType[] s_lightTypes = Enum.GetValues<LightType>();
    private static readonly TriggerType[] s_triggerTypes = Enum.GetValues<TriggerType>();
    private static readonly TriggerTargetType[] s_targetTypes = Enum.GetValues<TriggerTargetType>();

    private static void AddRooms(LevelBuilder builder)
    {
        foreach ((string kind, Action<RoomProperties> change) in s_roomKinds)
        {
            RoomBuilder room = AddApart(builder, kind);
            change(room.Room.Properties);
            room.Room.Properties.LightEffectStrength = 2;
        }

        AddApart(builder, "offered reverb").Room.Properties.Reverberation = OfferedReverb;
        AddApart(builder, "extra reverb").Room.Properties.Reverberation = ExtraReverb;

        foreach ((string name, short group) in new[] { ("low flip group", LowFlipGroup), ("high flip group", HighFlipGroup) })
            builder.AddFlipRoom(AddApart(builder, name).Room, group).Room.Name = name + ", flipped";
    }

    private static void AskAboutRooms(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled rooms");
        table.AskEach("flags of {0}, in hex", s_roomKinds.Keys, (game, kind) => $"{RoomValue(things.For(game), kind, "Flags"):X4}");
        table.AskEach("flags that TRX gets beside the level for {0}, in hex", s_roomKinds.Keys, (game, kind) => BesideRoom(things.For(game), kind)?.Flags.ToString("X4"));
        table.AskEach("light mode of {0}", s_roomKinds.Keys.Where(static kind => kind.Contains(" with ")), (game, kind) => RoomValue(things.For(game), kind, "LightMode"));
        table.AskEach("effects on the vertices of {0}", s_roomKinds.Keys, (game, kind) => VertexEffects(things.For(game), kind));
        table.AskEach("water scheme of {0}", ["a plain room", "a water room"], (game, kind) => RoomValue(things.For(game), kind, "WaterScheme"));
        table.AskEach("{0} (3 is offered, 40 is extra) as the compiler keeps it", s_reverbs, (game, name) => RoomValue(things.For(game), name, "ReverbInfo"));
        table.AskEach("{0} that TRX gets beside the level", s_reverbs, (game, name) => BesideRoom(things.For(game), name)?.ReverbInfo);
        table.AskEach("{0} (2 is low, 12 is high) as the compiler keeps it", s_flipGroups, (game, name) => RoomValue(things.For(game), name, "AlternateGroup"));
        table.AskEach("{0} that TRX gets beside the level", s_flipGroups, (game, name) => BesideRoom(things.For(game), name)?.AlternateGroup);
        table.AskEach("{0} that TRX gets beside the level, with the option for flip groups", s_flipGroups, (game, name)
            => With(things.For(game), static (settings, on) => settings.TrxUseAlternateGroups = on, probe => BesideRoom(probe, name)?.AlternateGroup));
        table.AskEach("last bytes that the level has for {0}", ["a plain room", "a water room", .. s_reverbs, .. s_flipGroups], (game, name) => EndOfRoom(things.For(game), name));
    }

    private static void AddLights(LevelBuilder builder)
    {
        foreach (LightType type in s_lightTypes)
            AddApart(builder, "light " + type).Add(LightOf(type));

        AddApart(builder, "light with shadows").Add(LightOf(LightType.Spot)).CastDynamicShadows = true;
    }

    private static void AskAboutLights(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled lights");
        table.AskEach("number of the type of a light, or nothing if it is left out: {0}", s_lightTypes, (game, type) => LightsOf(things.For(game), "light " + type).Select(static light => Read(light, "LightType")));
        table.AskEach("color and intensity of a light: {0}", [LightType.Point, LightType.FogBulb],
            (game, type) => LightsOf(things.For(game), "light " + type).Select(static light => CompilerStateText.Line(Read(light, "Color")) + " at " + CompilerStateText.Line(Read(light, "Intensity"))));
        table.Ask("does a light that casts dynamic shadows say so", game => LightsOf(things.For(game), "light with shadows").Select(static light => light is TombEngineRoomLight { CastDynamicShadows: true }));
        table.Ask("one light color as the classic compiler packs it", static game => PackedColor(SettingsOf(game)));
        table.Ask("the same with the option for 32 bit light", static game => PackedColor(SettingsOf(game, static settings => settings.Room32BitLighting = true)));
        table.Ask("one light color as the classic compiler matches it at portals", static game => ColorAtPortals(SettingsOf(game)));
        table.Ask("the same with the option for 32 bit light, at portals", static game => ColorAtPortals(SettingsOf(game, static settings => settings.Room32BitLighting = true)));
    }

    private static void AddSectors(LevelBuilder builder)
    {
        foreach ((string kind, SectorFlags flags) in s_sectorFlags)
            AddApart(builder, kind).Flags(new RectangleInt2(1, 1, 1, 1), flags);

        AddApart(builder, "split floor").FloorCorners(1, 1, Click, 0, 0, 0);
        AddApart(builder, "split ceiling").CeilingCorners(1, 1, 7 * Click, 8 * Click, 8 * Click, 8 * Click);
    }

    private static void AskAboutSectors(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled sectors");
        table.AskEach("what the level has for {0}", s_sectorFlags.Keys, (game, kind) => SectorIn(things.For(game), kind));
        table.AskEach("what the level has for a {0}", s_splits, (game, kind) => SectorIn(things.For(game), kind));
        table.AskEach("what TRX gets beside the level for {0}", s_sectorFlags.Keys, (game, kind) => BesideSector(things.For(game), kind));
        table.AskEach("what TRX gets beside the level for a {0}", s_splits, (game, kind) => BesideSector(things.For(game), kind));
        table.Ask("footstep sound of a sector", game => FirstSector(things.For(game), "a plain room") switch
        {
            tr_room_sector sector => (sector.BoxIndex & 0xF).ToString("X"),
            TombEngineRoomSector sector => sector.StepSound,
            _ => null
        });
    }

    private static void AddTriggers(LevelBuilder builder)
    {
        RoomBuilder store = AddApart(builder, "targets");
        MoveableInstance item = store.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = Center(1, 1) });
        CameraInstance camera = store.Add(new CameraInstance { Position = Center(1, 1, 2) });
        SinkInstance sink = store.Add(new SinkInstance { Position = Center(1, 1, 1) });
        FlybyCameraInstance flyby = store.Add(new FlybyCameraInstance { Position = Center(1, 1, 2), Sequence = 4 });

        foreach (TriggerType type in s_triggerTypes)
        {
            RoomBuilder room = AddApart(builder, "trigger type " + type);
            TriggerTargetType target = type == TriggerType.ConditionNg ? TriggerTargetType.ParameterNg : TriggerTargetType.FlipOn;

            room.Add(TriggerOf(type, target, new TriggerParameterUshort(1), 1, 1));

            // A trigger that waits for an object needs something to do as well.
            room.Add(TriggerOf(TriggerType.Trigger, TriggerTargetType.FlipOff, new TriggerParameterUshort(2), 1, 1));
        }

        foreach (TriggerTargetType target in s_targetTypes)
        {
            ITriggerParameter parameter = target switch
            {
                TriggerTargetType.Object or TriggerTargetType.ActionNg => item,
                TriggerTargetType.Camera => camera,
                TriggerTargetType.Sink => sink,
                TriggerTargetType.FlyByCamera => flyby,
                TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent => new TriggerParameterString("event"),
                _ => new TriggerParameterUshort(1)
            };

            AddApart(builder, "trigger target " + target).Add(TriggerOf(TriggerType.Trigger, target, parameter, 1, 1));
        }

        TriggerInstance extended = TriggerOf(TriggerType.Trigger, TriggerTargetType.FlipEffect, new TriggerParameterUshort(FlipEffectWithRoom), 1, 1);
        extended.Timer = store.Room;
        AddApart(builder, "extended flip effect").Add(extended);
    }

    private static void AskAboutTriggers(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled triggers: the words of a one shot trigger with a timer of 5");
        table.AskEach("type {0}, with a second trigger", s_triggerTypes, (game, type) => SectorIn(things.For(game), "trigger type " + type));
        table.AskEach("target type {0}", s_targetTypes, (game, target) => SectorIn(things.For(game), "trigger target " + target));
        table.Ask("a flip effect of the extended trigger set, whose timer is a room", game => SectorIn(things.For(game), "extended flip effect"));
    }

    private static TriggerInstance TriggerOf(TriggerType type, TriggerTargetType targetType, ITriggerParameter target, int x, int z)
        => new(new RectangleInt2(x, z, x, z)) { TriggerType = type, TargetType = targetType, Target = target, Timer = new TriggerParameterUshort(5), OneShot = true };

    // Gives the answer about a compiled level with an option on that is read only when what is beside the level is made.
    private static T With<T>(CompiledProbe probe, Action<LevelSettings, bool> set, Func<CompiledProbe, T> answer)
    {
        set(probe.Level.Settings, true);

        try
        {
            return answer(probe);
        }
        finally
        {
            set(probe.Level.Settings, false);
        }
    }

    private static int? RoomValue(CompiledProbe probe, string name, string field)
        => Read(CompiledRoom(probe, name), field) is { } value ? Convert.ToInt32(value) & 0xFFFF : null;

    private static TRXRoomPropertyEntry? BesideRoom(CompiledProbe probe, string name)
        => probe.BesideTheLevel("GenerateTrxSectorEdits").OfType<TRXRoomPropertyEntry>().SingleOrDefault(edit => edit.RoomIndex == NumberOf(probe, name));

    private static string? VertexEffects(CompiledProbe probe, string name)
        => CompiledRoom(probe, name) switch
        {
            tr_room room => string.Join(" ", room.Vertices.Select(static vertex => vertex.Attributes).Distinct().Order().Select(static attributes => attributes.ToString("X4"))),
            TombEngineRoom room => string.Join(" ", room.Vertices.Select(static vertex => FormattableString.Invariant($"glow {vertex.Glow:0.##} move {vertex.Move:0.##}")).Distinct().Order()),
            _ => null
        };

    // The compilers of the original games write a room in five ways; the one whose bytes the file holds is the one that was used.
    private static string? EndOfRoom(CompiledProbe probe, string name)
    {
        const int shownBytes = 7;

        if (CompiledRoom(probe, name) is not tr_room room)
            return null;

        byte[] geometry = GeometryOf(probe.Output.File);
        MethodInfo[] writers = [.. typeof(tr_room).GetMethods().Where(static method => method.Name.StartsWith("WriteTr", StringComparison.Ordinal))];
        byte[] written = writers.Select(writer => CompilerStateText.Written(output => writer.Invoke(room, [output]))).Where(bytes => geometry.AsSpan().IndexOf(bytes) >= 0).MaxBy(static bytes => bytes.Length)
            ?? throw new InvalidOperationException($"The file does not have the room {name}.");

        return Convert.ToHexString(written.AsSpan()[^shownBytes..]);
    }

    private static IEnumerable<object> LightsOf(CompiledProbe probe, string name)
        => ((IEnumerable?)Read(CompiledRoom(probe, name), "Lights") ?? Array.Empty<object>()).Cast<object>();

    private static string? PackedColor(LevelSettings settings)
    {
        if (settings.GameVersion == TRVersion.Game.TombEngine)
            return null;

        (ushort first, ushort second) = LevelCompilerClassicTR.PackLightColor(new Vector3(1.0f, 0.6f, 0.2f), settings);
        return $"{first:X4} {second:X4}";
    }

    private static string? ColorAtPortals(LevelSettings settings)
    {
        if (settings.GameVersion == TRVersion.Game.TombEngine)
            return null;

        ClassicShadeColorRules rules = ClassicShadeColorRules.For(settings);
        (ushort first, ushort second) = LevelCompilerClassicTR.PackLightColor(new Vector3(1.0f, 0.6f, 0.2f), settings);

        uint color = rules.Read(new tr_room_vertex { Lighting1 = first, Lighting2 = second, Color = 0xFF336699 });

        return $"{color:X8}, mixed with 0 {rules.Blend(color, 0):X8}";
    }

    private static object? FirstSector(CompiledProbe probe, string name)
        => CompiledRoom(probe, name) switch
        {
            tr_room room => room.Sectors[room.NumZSectors + 1],
            TombEngineRoom room => room.Sectors[room.NumZSectors + 1],
            _ => null
        };

    // The floor data of the only sector of a room, and with Tomb Engine the flags and splits that the sector itself has.
    private static string SectorIn(CompiledProbe probe, string name)
    {
        IReadOnlyList<ushort> floorData = probe.Table<List<ushort>>("_floorData");

        switch (FirstSector(probe, name))
        {
            case tr_room_sector sector:
                return sector.FloorDataIndex == 0
                    ? "nothing"
                    : WordsFrom(floorData, sector.FloorDataIndex, StartsOf(probe, static other => ((tr_room_sector)other).FloorDataIndex));

            case TombEngineRoomSector sector:
                string flags = string.Join(" ", typeof(TombEngineSectorFlags).GetFields().Where(field => field.GetValue(sector.Flags) is true).Select(static field => field.Name));
                string words = sector.TriggerIndex < 0 ? string.Empty : WordsFrom(floorData, sector.TriggerIndex, StartsOf(probe, static other => ((TombEngineRoomSector)other).TriggerIndex));
                string planes = string.Join(" and ", new[] { sector.FloorCollision, sector.CeilingCollision }.Select(static surface => surface.Planes.Distinct().Count()));

                return $"{flags} {words} planes: {planes}".Trim();

            default:
                throw new InvalidOperationException("The compiler has no sector of a kind that is known.");
        }
    }

    private static IEnumerable<int> StartsOf(CompiledProbe probe, Func<object, int> startOf)
        => probe.Table<IDictionary>("_tempRooms").Values.Cast<object>().SelectMany(static room => ((Array?)Read(room, "Sectors") ?? Array.Empty<object>()).Cast<object>()).Select(startOf);

    private static string WordsFrom(IReadOnlyList<ushort> floorData, int start, IEnumerable<int> starts)
    {
        int end = starts.Where(other => other > start).DefaultIfEmpty(floorData.Count).Min();
        return string.Join(" ", floorData.Skip(start).Take(end - start).Select(static word => word.ToString("X4")));
    }

    private static string BesideSector(CompiledProbe probe, string name)
    {
        int index = NumberOf(probe, name);

        return string.Join(" ", probe.BesideTheLevel("GenerateTrxSectorEdits").OfType<TrxSectorEdit>().Where(edit => edit.RoomIndex == index).Select(static edit => edit switch
        {
            TrxClimbEntry climb => $"climb {climb.Flags}",
            TrxMineCartEntry cart => $"mine cart {cart.Type}",
            TrxTriangulationEntry split => $"split {(split.Floor is null ? "ceiling" : "floor")}",
            _ => edit.GetType().Name
        })) is { Length: > 0 } edits ? edits : "nothing";
    }
}
