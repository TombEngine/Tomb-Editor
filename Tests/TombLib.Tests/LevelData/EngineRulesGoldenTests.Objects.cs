using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData;

// What the compilers make of moveables, static meshes, sprites, cameras and Lua properties, and the warnings that they give.
public partial class EngineRulesGoldenTests
{
    // The pistols of TR1 as an item to pick up, a slot that the TR1 engine takes for another one.
    private const uint SubstitutedSlot = 99;
    private const uint NativeSlot = 84;

    // A flip effect of the extended trigger set whose timer is a room.
    private const ushort FlipEffectWithRoom = 176;

    private static readonly Dictionary<string, Action<MoveableInstance>> s_moveableChanges = new(StringComparer.Ordinal)
    {
        ["a color"] = static moveable => moveable.Color = new Vector3(1.0f, 0.6f, 0.2f),
        ["an OCB of 7"] = static moveable => moveable.Ocb = 7,
        ["code bits of 5"] = static moveable => moveable.CodeBits = 5,
        ["the invisible flag"] = static moveable => moveable.Invisible = true,
        ["the clear body flag"] = static moveable => moveable.ClearBody = true,
        ["a tilt"] = static moveable => moveable.RotationX = 90.0f,
        ["a roll"] = static moveable => moveable.Roll = 90.0f,
        ["a Lua name"] = static moveable => moveable.LuaName = "named"
    };

    private static readonly Dictionary<string, Action<StaticInstance>> s_staticChanges = new(StringComparer.Ordinal)
    {
        ["a color"] = static mesh => mesh.Color = new Vector3(1.0f, 0.6f, 0.2f),
        ["an OCB of 7"] = static mesh => mesh.Ocb = 7,
        ["a scale of 2"] = static mesh => mesh.Scale = 2.0f,
        ["a Lua name"] = static mesh => mesh.LuaName = "named mesh"
    };

    private static readonly Dictionary<string, Action<CameraInstance>> s_cameraChanges = new(StringComparer.Ordinal)
    {
        ["a plain camera"] = static _ => { },
        ["a locked camera"] = static camera => camera.CameraMode = CameraInstanceMode.Locked,
        ["a sniper camera"] = static camera => camera.CameraMode = CameraInstanceMode.Sniper,
        ["a camera that glides out"] = static camera => camera.GlideOut = true,
        ["a locked camera that glides out"] = static camera => (camera.CameraMode, camera.GlideOut) = (CameraInstanceMode.Locked, true),
        ["a sniper camera that glides out"] = static camera => (camera.CameraMode, camera.GlideOut) = (CameraInstanceMode.Sniper, true),
        ["a camera with a move timer of 3"] = static camera => camera.MoveTimer = 3,
        ["a sniper camera with a move timer of 3"] = static camera => (camera.CameraMode, camera.MoveTimer) = (CameraInstanceMode.Sniper, 3)
    };

    private static void AddObjects(LevelBuilder builder)
    {
        LevelSettings settings = builder.Level.Settings;
        AddMoveable(builder, "moveable with nothing", CompileLevels.SecondMoveableId);

        foreach ((string name, Action<MoveableInstance> change) in s_moveableChanges)
            change(AddMoveable(builder, "moveable with " + name, CompileLevels.SecondMoveableId));

        AddToWad(settings, SubstitutedSlot);
        MoveableInstance substituted = AddMoveable(builder, "moveable in slot 99", SubstitutedSlot);
        substituted.LuaName = "substituted";
        SetProperties(settings, substituted);

        // The same with the slot that the engine takes it for.
        AddToWad(settings, NativeSlot);
        MoveableInstance native = AddMoveable(builder, "moveable in slot 84", NativeSlot);
        native.LuaName = "native";
        SetProperties(settings, native);

        if (AiObjectOf(settings.GameVersion) is { } ai)
        {
            AddToWad(settings, ai);
            AddMoveable(builder, "AI object", ai);
        }

        AddStatic(builder, "static mesh with nothing");

        foreach ((string name, Action<StaticInstance> change) in s_staticChanges)
            change(AddStatic(builder, "static mesh with " + name));

        AddApart(builder, "sprite").Add(new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId, Position = Center(1, 1, 1) });
    }

    private static void AskAboutObjects(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled objects");
        table.AskEach("what the level has for a moveable with {0}, where it differs from a plain one", s_moveableChanges.Keys,
            (game, name) => Differences(ItemIn(things.For(game), "moveable with " + name), ItemIn(things.For(game), "moveable with nothing")));
        table.AskEach("what the level has for a static mesh with {0}, where it differs from a plain one", s_staticChanges.Keys,
            (game, name) => Differences(StaticIn(things.For(game), "static mesh with " + name), StaticIn(things.For(game), "static mesh with nothing")));
        table.Ask("light of a plain moveable", game => ItemIn(things.For(game), "moveable with nothing") switch
        {
            tr_item item => $"{item.Intensity1:X4}, OCB {item.Ocb}",
            TombEngineItem item => $"{CompilerStateText.Line(item.Color)}, OCB {item.OCB}",
            _ => null
        });
        table.Ask("lights of a plain static mesh", game => StaticIn(things.For(game), "static mesh with nothing") switch
        {
            tr_room_staticmesh mesh => $"{mesh.Intensity1:X4} {mesh.Intensity2:X4}",
            TombEngineRoomStaticMesh mesh => CompilerStateText.Line(mesh.Color),
            _ => null
        });
        table.Ask("slot that the level has for a moveable in slot 99", game => Read(ItemIn(things.For(game), "moveable in slot 99"), "ObjectID"));
        table.Ask("slots of the AI objects, which are no items", game => things.For(game).Table<IList>("_aiItems").Cast<object>().Select(static item => Read(item, "ObjectID")));
        table.Ask("flags of the static meshes of the wad", game => things.For(game).Table<IList>("_staticMeshes").Cast<object>().Select(static mesh => Read(mesh, "Flags")));
        table.Ask("sprites of a room with one sprite", game => ((ICollection?)Read(CompiledRoom(things.For(game), "sprite"), "Sprites"))?.Count);
        table.Ask("slots of the moveables that the level gets", game => things.For(game).Table<IList>("_moveables").Cast<object>().Select(static moveable => Read(moveable, "ObjectID")));
        table.AskEach("does bone 14 of slot {0} take the mesh of the skin", Enumerable.Range(0, 10), (game, slot)
            => game == TRVersion.Game.TombEngine ? null : CompilerStateText.Call(things.For(game).Compiler, "IsSkinBoneValid", game, (uint)slot, 14));
    }

    private static void AddCameras(LevelBuilder builder)
    {
        foreach ((string name, Action<CameraInstance> change) in s_cameraChanges)
        {
            RoomBuilder room = AddApart(builder, name);
            CameraInstance camera = room.Add(new CameraInstance { Position = Center(1, 1, 1) });

            change(camera);
            room.Add(TriggerOf(TriggerType.Trigger, TriggerTargetType.Camera, camera, 1, 1));
        }

        // Fast flyby cameras, so that few frames are made of them.
        RoomBuilder flybys = AddApart(builder, "flyby cameras");
        flybys.Add(new FlybyCameraInstance { Position = Center(1, 1, 2), Number = 0, Speed = 90.0f, Fov = 60.0f, Flags = 0x8001 });
        flybys.Add(new FlybyCameraInstance { Position = Center(1, 1, 3), Number = 1, Speed = 90.0f, Fov = 60.0f });
    }

    private static void AskAboutCameras(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled cameras");
        table.AskEach("flags of {0}", s_cameraChanges.Keys, (game, name) => Read(CameraIn(things.For(game), name), "Flags"));
        table.AskEach("speed of {0}", s_cameraChanges.Keys.Where(static name => name.Contains("timer")), (game, name) => Read(CameraIn(things.For(game), name), "Speed"));
        table.AskEach("words of a trigger for {0}", s_cameraChanges.Keys, (game, name) => SectorIn(things.For(game), name));
        table.Ask("flags of the flyby cameras, in hex", game => things.For(game).Table<IList>("_flyByCameras").Cast<object>().Select(static camera => $"{Read(camera, "Flags"):X4}"));
        table.Ask("flyby cameras that TRX gets beside the level", game => things.For(game).BesideTheLevel("GenerateFlybyCameras").Count);
        table.Ask("flyby cameras that TRX gets beside the level, with the option for frames", game => With(things.For(game), SetFrames, static probe => probe.BesideTheLevel("GenerateFlybyCameras").Count));
        table.Ask("has the level frames that are made of flyby cameras", game => HasFrames(things.For(game)));
        table.Ask("has the level frames that are made of flyby cameras, with the option for frames", game => With(things.For(game), SetFrames, HasFrames));
    }

    private static void AskAboutProperties(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled Lua properties and names of objects in the slots 99 and 84; the TR1 engine takes the first for the second");
        table.Ask("properties of the objects in the wad, beside the level of TRX", game => PropertiesIn(things.For(game), "GenerateTrxGlobalMoveableProperties"));
        table.Ask("properties of the placed objects, beside the level of TRX", game => PropertiesIn(things.For(game), "GenerateTrxInstanceMoveableProperties"));
        table.Ask("Lua names, beside the level of TRX", game => things.For(game).BesideTheLevel("GenerateTrxItemNameEdits").OfType<TrxItemNameEdit>().Select(static edit => edit.Name));
        table.Ask("does the Lua script of the properties hold those of a placed object", game => game == TRVersion.Game.TombEngine
            ? things.For(game).Table<KeyValuePair<int, string>>("_luaPropertyScriptBlob").Value.Contains("substituted")
            : null);
    }

    // The warnings about the level with all things. Many rooms give the same one, so each is shown once and without its place.
    private static void AskAboutWarnings(EngineTable table, ProbeLevel things)
    {
        table.Section("Compiled level: warnings about everything above, each once and without its place");

        foreach (string warning in EngineTable.Engines.SelectMany(game => WarningsOf(things.For(game))).Distinct().Order(StringComparer.Ordinal))
            table.Ask(warning, game => WarningsOf(things.For(game)).Contains(warning));
    }

    private static MoveableInstance AddMoveable(LevelBuilder builder, string room, uint slot)
        => AddApart(builder, room).Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = Center(1, 1) });

    private static StaticInstance AddStatic(LevelBuilder builder, string room)
        => AddApart(builder, room).Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Center(1, 1) });

    // Gives a placed object and the object in the wad every property that the catalog has for the slot or for the one that stands for it.
    private static void SetProperties(LevelSettings settings, MoveableInstance placed)
    {
        uint slot = placed.WadObjectId.TypeId;
        WadMoveable inWad = settings.WadTryGetMoveable(placed.WadObjectId) ?? throw new InvalidOperationException("The wad has no moveable in the slot.");

        foreach (uint asked in new[] { slot, TrCatalog.GetSubstituteID(settings.GameVersion, slot) }.Distinct())
        {
            foreach (LuaPropertyDefinition definition in LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, asked, settings.GameVersion))
            {
                placed.LuaProperties.SetValue(definition.InternalName, OtherThanTheDefault(definition));
                inWad.LuaProperties.SetValue(definition.InternalName, OtherThanTheDefault(definition));
            }
        }

        placed.LuaProperties.SetValue("unknown", "1");
    }

    private static object ItemIn(CompiledProbe probe, string room)
    {
        MoveableInstance moveable = RoomNamed(probe.Level, room).Objects.OfType<MoveableInstance>().Single(static item => item.WadObjectId != WadMoveableId.Lara);
        return Entry(probe, "_items", probe.Table<IDictionary>("_moveablesTable")[moveable]);
    }

    private static object StaticIn(CompiledProbe probe, string room)
        => ((IEnumerable?)Read(CompiledRoom(probe, room), "StaticMeshes") ?? Array.Empty<object>()).Cast<object>().Single();

    private static object CameraIn(CompiledProbe probe, string room)
    {
        var numbers = (IDictionary?)CompilerStateText.Property(probe.Table<object>("_cameraTables"), "Cameras");
        return Entry(probe, "_cameras", numbers?[RoomNamed(probe.Level, room).Objects.OfType<CameraInstance>().Single()]);
    }

    private static object Entry(CompiledProbe probe, string table, object? number)
        => probe.Table<IList>(table)[Convert.ToInt32(number)] ?? throw new InvalidOperationException($"The table {table} has no entry {number}.");

    private static string Differences(object entry, object plain)
        => string.Join(", ", CompilerStateText.Members(entry, "X", "Y", "Z", "Room").Zip(CompilerStateText.Members(plain, "X", "Y", "Z", "Room"))
            .Select(static pair => (pair.First.Name, Now: CompilerStateText.Line(pair.First.Value), Before: CompilerStateText.Line(pair.Second.Value)))
            .Where(static field => field.Now != field.Before)
            .Select(static field => $"{field.Name} {field.Now}")) is { Length: > 0 } differences ? differences : "nothing";

    private static void SetFrames(LevelSettings settings, bool on)
        => settings.TrxConvertFlybysToCinematicFrames = on;

    private static bool? HasFrames(CompiledProbe probe)
        => probe.Compiler is LevelCompilerClassicTR compiler ? compiler.GetCinematicFrames().Count > 0 : null;

    private static IReadOnlyList<string> WarningsOf(CompiledProbe probe)
        => [.. probe.Output.Warnings.Select(warning => WithoutEngine(PlaceInWarning().Replace(warning, "..."), probe.Level.Settings.GameVersion)).Distinct()];

    // The warnings that a plain level does not give.
    private static IEnumerable<string> WarningsBeside(CompiledProbe probe, CompiledProbe plain)
        => WarningsOf(probe).Except(WarningsOf(plain));

    private static string WithoutEngine(string warning, TRVersion.Game game)
        => warning.Replace($"supported by {game}.", "supported by the engine.", StringComparison.Ordinal);

    private static string PropertiesIn(CompiledProbe probe, string method)
        => probe.BesideTheLevel(method).OfType<TrxPropertyEdit>().Select(static edit => string.Join(" ", edit.Properties.Select(static property => property.Name))) is var edits && edits.Any()
            ? string.Join("; ", edits)
            : "nothing";

    private static string OtherThanTheDefault(LuaPropertyDefinition definition)
        => definition.Type switch
        {
            LuaPropertyType.Bool => definition.DefaultValue == "true" ? "false" : "true",
            LuaPropertyType.Int or LuaPropertyType.Enum => definition.DefaultValue == "1" ? "0" : "1",
            LuaPropertyType.Float => LuaValueParser.BoxFloat(12.5f),
            LuaPropertyType.Color => LuaValueParser.BoxColor(1, 2, 3),
            _ => throw new InvalidOperationException($"The property {definition.InternalName} is of a type that the test has no value for: {definition.Type}.")
        };

    private static uint? AiObjectOf(TRVersion.Game game)
        => TrCatalog.GetAllMoveables(game).Keys.Order().Where(id => TrCatalog.IsMoveableAI(game, id)).Select(static id => (uint?)id).FirstOrDefault();

    private static void AddToWad(LevelSettings settings, uint slot)
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Moveables.Add(new WadMoveableId(slot), WadFixture.SimpleMoveable(slot, WadFixture.CheckerTexture(32, 32), WadFixture.StripeTexture(64, 32)));
        settings.Wads.Add(InMemoryWad.Create(wad));
    }
}
