using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Cameras;
using TombLib.LevelData.Engines;
using TombLib.LevelData.IO;
using TombLib.LevelData.Lighting;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;
using TombLib.NG;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Data.Tests.LevelData;

public partial class EngineRulesGoldenTests
{
    private const uint ClassicPistols = 99;

    private static void AskAboutObjects(EngineTable table)
    {
        table.Section("Objects");
        table.Ask("does a moveable have an OCB", static game => EngineSpec.Of(game).Objects.HasMoveableOcb);
        table.Ask("does a static mesh have an OCB", static game => EngineSpec.Of(game).Objects.HasStaticOcb);
        table.Ask("can a static mesh be scaled", static game => EngineSpec.Of(game).Objects.HasStaticScale);
        table.Ask("are there room sprites", static game => EngineSpec.Of(game).Objects.HasRoomSprites);
        table.Ask("can a portal be a mirror", static game => EngineSpec.Of(game).Objects.HasPortalMirror);
        table.Ask("do objects have Lua properties", static game => EngineSpec.Of(game).Objects.HasLuaProperties);
        table.Ask("scale of a static mesh whose own scale is 2", static game => Placed(game, new StaticInstance { Scale = 2.0f }).Scale);
        table.Ask("scale of a static mesh whose OCB asks for 2", static game => Placed(game, new StaticInstance { Ocb = (short)((int)StaticMeshFlags.Scalable | 800) }).Scale);
        table.Ask("rotation about X that a moveable keeps of 30 degrees", static game => Placed(game, new MoveableInstance { RotationX = 30.0f }).RotationX);
        table.Ask("roll that a moveable keeps of 30 degrees", static game => Placed(game, new MoveableInstance { Roll = 30.0f }).Roll);
        table.Ask("slot of the teeth spikes that the OCB turns", static game => EngineSpec.Of(game).Objects.TeethSpikesSlot);
        table.Ask("doors and trapdoors that open with an animation", static game => string.Join(" ", EngineSpec.Of(game).Objects.OpeningMoveables.OpenStates.OrderBy(static slot => slot.Key).Select(static slot => $"{slot.Key}:{string.Join("+", slot.Value)}")));
        table.Ask("doors that their first animation opens", static game => string.Join(" ", EngineSpec.Of(game).Objects.OpeningMoveables.OpenedByFirstAnimation.Order()));
        table.Ask("doors that an OCB of 1 raises", static game => string.Join(" ", EngineSpec.Of(game).Objects.OpeningMoveables.RaisedByOcb.Order()));
        table.Ask("boulders that roll the way they are turned", static game => string.Join("; ", EngineSpec.Of(game).Objects.OpeningMoveables.Rolling.OrderBy(static slot => slot.Key).Select(static slot => $"{slot.Key} looks {slot.Value.Ahead?.ToString() ?? "its depth"} ahead, {(slot.Value.Headroom is BoulderHeadroom.None ? "not at the ceiling" : $"needs {slot.Value.Height?.ToString() ?? "its height"} {slot.Value.Headroom}")}")));
        table.Ask("balls that the floor leads, and how far they look", static game => EngineSpec.Of(game).Objects.OpeningMoveables.FloorBalls is { } balls ? $"{string.Join(" ", balls.Slots.Order())}, {balls.FarProbe}{(balls.FeelCeilings ? ", and at the ceiling" : "")}" : "none");
        table.Ask("objects that a ball lies on or runs against", static game => string.Join(" ", EngineSpec.Of(game).Objects.OpeningMoveables.FloorObjects.Order()));
        table.Ask("look of fire and smoke", static game => EngineSpec.Of(game).Objects.Emitters.Style);
        table.Ask("sprites of a fire", static game => EngineSpec.Of(game).Objects.Emitters.FireSprites);
        table.Ask("sprites of a jet and of smoke", static game => EngineSpec.Of(game).Objects.Emitters.SparkSprites);
        table.Ask("sprites of the waterfall emitter", static game => EngineSpec.Of(game).Objects.Emitters.WaterfallSprites);
        table.Ask("sprites of the firefly emitter", static game => EngineSpec.Of(game).Objects.Emitters.FireflySprites);
        table.AskEach("emitters: {0}", Enum.GetValues<EmitterKind>(), static (game, kind) => EngineSpec.Of(game).Objects.Emitters.Slots.Where(slot => slot.Value == kind).Select(static slot => (uint?)slot.Key).SingleOrDefault());

        table.Section("Objects: names");
        table.AskEach("can it have a Lua name: {0}", s_named.Keys, static (game, kind) => Placed(game, s_named[kind]()).SupportsLuaName());
        table.AskEach("Lua name that is made for it: {0}", s_named.Keys, static (game, kind) =>
        {
            PositionAndScriptBasedObjectInstance instance = Placed(game, s_named[kind]());
            instance.AllocateNewLuaName();
            return instance.LuaName;
        });
        table.Ask("name shown for an object with a script ID and a Lua name", static game => Described(game, shortened: true));
        table.Ask("long name shown for an object with a script ID and a Lua name", static game => Described(game, shortened: false));
        table.Ask("name of the moveable in slot 3", static game => new WadMoveableId(3).ToString(game));
        table.Ask("name of the moveable in slot 3, asked of a placed one", static game => Placed(game, MoveableOf(3)).ItemType.ToString());
        table.Ask("name of the moveable in slot 3, asked of the one in the wad", static game => new WadMoveable(new WadMoveableId(3)).ToString(game));
        table.Ask("name of the static mesh in slot 5", static game => new WadStaticId(SomeStatic).ToString(game));
        table.Ask("name of the static mesh in slot 5, asked of a placed one", static game => Placed(game, StaticOf(SomeStatic)).ItemType.ToString());
        table.Ask("name of the sprite sequence in slot 463", static game => new WadSpriteSequenceId(WadFixture.SpriteSequenceId).ToString(game));
        table.Ask("name of a room sprite of the sequence in slot 463", static game =>
        {
            RoomBuilder room = RoomIn(game);
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(WadFixture.SpriteSequenceId));
            sequence.Sprites.Add(WadFixture.Sprite(8, 8, 1));
            var wad = new Wad2 { GameVersion = game };
            wad.SpriteSequences.Add(sequence.Id, sequence);
            room.Room.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
            return room.Add(new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId }).ShortName();
        });
        table.Ask("name of slot 3 in the list of the slots of the wads", static game =>
        {
            RoomBuilder room = RoomIn(game);
            InMemoryWad.AddMoveable(room.Room.Level.Settings, new WadMoveableId(3));
            return new NgParameterRange(NgParameterKind.WadSlots).BuildList(room.Room.Level).Single().ToString();
        });
        table.Ask("slot whose objects are listed as start positions of Lara", static game =>
        {
            RoomBuilder room = RoomIn(game);

            for (uint id = 0; id < 1200; id++)
                room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(id), Ocb = (short)id });

            return ((TriggerParameterUshort)new NgParameterRange(NgParameterKind.LaraStartPosOcb).BuildList(room.Room.Level).Single()).Key;
        });

        table.Section("Objects: own colors");
        table.AskEach("can a moveable have its own color, {0}", s_meshes.Keys, static (game, mesh) => CanBeColored(game, SomeMoveable, isStatic: false, mesh));
        table.AskEach("can a static mesh have its own color, {0}", s_meshes.Keys, static (game, mesh) => CanBeColored(game, SomeStatic, isStatic: true, mesh));
        table.Ask("can the moveable in slot 99 have its own color, lit by its normals", static game => CanBeColored(game, ClassicPistols, isStatic: false, "lit by its normals"));
        table.Ask("can a room sprite have its own color", static game => Placed(game, new SpriteInstance()).CanBeColored());
        table.AskEach("can a light have its own color: {0}", Enum.GetValues<LightType>(), static (game, type) => Placed(game, new LightInstance(type)).CanBeColored());
        table.Ask("can a group with one fog bulb have its own color", static game =>
        {
            RoomBuilder room = RoomIn(game);
            return new ObjectGroup(room.Add(new LightInstance(LightType.FogBulb))).CanBeColored();
        });

        table.Section("Objects: Lua properties");
        table.Ask("which catalogs hold the properties", CatalogsWithTheProperties);
        table.Ask("properties of the moveable in slot 99, asked of a placed one", static game => NamesOf(ItemLuaProperties.Definitions(MoveableOf(ClassicPistols), SettingsOf(game))));
        table.Ask("properties of the moveable in slot 99, asked of the one in the wad", static game => NamesOf(LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, ClassicPistols, game)));
        table.Ask("is there a static mesh with properties", static game => LuaPropertyCatalog.GetCatalog(game).Keys.Any(static key => key.Kind == ObjectKind.Static));

        table.Section("Enemies");
        table.Ask("units over the feet where the room of an enemy is looked up", static game => EngineSpec.Of(game).Enemies.RoomLookupHeight);
        table.Ask("units over the feet where the room of a swimmer is looked up", static game => EngineSpec.Of(game).Enemies.RoomLookupHeightOfSwimmers);
        table.Ask("does a tilted bridge slope to whatever angle it has", static game => EngineSpec.Of(game).Objects.HasBridgesOfAnyAngle);
        table.Ask("units across the sector where a tilted bridge is highest", static game => EngineSpec.Of(game).Objects.BridgeEdge);
    }

    private static void AskAboutSavedLevels(EngineTable table)
    {
        table.Section("What a saved level gives back");
        table.Ask("camera mode, of a sniper camera", static game => Reloaded<CameraInstance>(game).CameraMode);
        table.Ask("move timer of a camera, of 7", static game => Reloaded<CameraInstance>(game).MoveTimer);
        table.Ask("glide out of a camera that has it", static game => Reloaded<CameraInstance>(game).GlideOut);
        table.Ask("Lua name of a camera, of \"camera\"", static game => Reloaded<CameraInstance>(game).LuaName);
        table.Ask("script ID of a camera, of 21", static game => Reloaded<CameraInstance>(game).ScriptId);
        table.Ask("Lua name of a moveable, of \"moveable\"", static game => Reloaded<MoveableInstance>(game).LuaName);
        table.Ask("script ID of a moveable, of 22", static game => Reloaded<MoveableInstance>(game).ScriptId);
        table.Ask("rotation about X of a moveable, of 30", static game => MathF.Round(Reloaded<MoveableInstance>(game).RotationX));
        table.Ask("OCB of a moveable, of 9", static game => Reloaded<MoveableInstance>(game).Ocb);
        table.Ask("Lua properties of a moveable that has 1", static game => Reloaded<MoveableInstance>(game).LuaProperties.Count);
        table.Ask("Lua name of a static mesh, of \"static\"", static game => Reloaded<StaticInstance>(game).LuaName);
        table.Ask("scale of a static mesh, of 2", static game => Reloaded<StaticInstance>(game).Scale);
        table.Ask("Lua properties of a static mesh that has 1", static game => Reloaded<StaticInstance>(game).LuaProperties.Count);
        table.Ask("Lua name of a sink, of \"sink\"", static game => Reloaded<SinkInstance>(game).LuaName);
        table.Ask("Lua name of a sound source, of \"source\"", static game => Reloaded<SoundSourceInstance>(game).LuaName);
        table.Ask("is the remapping of animated textures still on", static game => SavedAndLoaded(game).Settings.RemapAnimatedTextures);
        table.Ask("is the order of the rooms still changed", static game => SavedAndLoaded(game).Settings.RearrangeVerticalRooms);
    }

    private static void AskAboutCameras(EngineTable table)
    {
        table.Section("Cameras");
        table.AskEach("offered as the mode of a camera: {0}", Enum.GetValues<CameraInstanceMode>(), static (game, mode) => EngineSpec.Of(game).Cameras.Modes.Contains(mode));
        table.Ask("can a camera be locked, asked of the engine", static game => EngineSpec.Of(game).Cameras.Modes.Contains(CameraInstanceMode.Locked));
        table.Ask("can a camera glide out", static game => EngineSpec.Of(game).Cameras.HasGlideOut);
        table.Ask("are flyby cameras kept as flybys", static game => EngineSpec.Of(game).Cameras.HasFlybys(SettingsOf(game)));
        table.Ask("are flyby cameras kept as flybys, with flybys turned into cinematic frames",
            static game => EngineSpec.Of(game).Cameras.HasFlybys(SettingsOf(game, static settings => settings.TrxConvertFlybysToCinematicFrames = true)));
        table.Ask("does a flyby camera have depth of field", static game => EngineSpec.Of(game).Cameras.HasDepthOfField);
        table.AskEach("name of the flag {0} of a flyby camera", Enumerable.Range(0, CameraRules.FlybyFlagCount), static (game, bit) => FlybyFlagNames.Of(bit, game));
    }

    private static void AskAboutLights(EngineTable table)
    {
        LightType[] types = Enum.GetValues<LightType>();

        table.Section("Lights");
        table.AskEach("does it do anything: {0}", types, static (game, type) => EngineSpec.Of(game).Lights.IsAvailable(type));
        table.AskEach("is it baked into the rooms: {0}", types, static (_, type) => LightTypeTraits.IsBaked(type));
        table.AskEach("does it light moveables: {0}", types, static (game, type) => EngineSpec.Of(game).Lights.LightsMoveables(type));
        table.AskEach("can it cast dynamic shadows: {0}", types, static (game, type) => EngineSpec.Of(game).Lights.DynamicShadowCasters.Contains(type));
        table.AskEach("does it cast dynamic shadows when it is told to: {0}", types, static (game, type) => Placed(game, new LightInstance(type) { CastDynamicShadows = true }).CanCastDynamicShadows);
    }

    private static readonly Dictionary<string, Func<PositionAndScriptBasedObjectInstance>> s_named = new()
    {
        ["moveable"] = static () => MoveableOf(3),
        ["static mesh"] = static () => StaticOf(SomeStatic),
        ["camera"] = static () => new CameraInstance(),
        ["flyby camera"] = static () => new FlybyCameraInstance(),
        ["sink"] = static () => new SinkInstance(),
        ["sound source"] = static () => new SoundSourceInstance(),
        ["volume"] = static () => new BoxVolumeInstance()
    };

    private static readonly Dictionary<string, WadMeshLightingType?> s_meshes = new()
    {
        ["lit by its normals"] = WadMeshLightingType.Normals,
        ["lit by its vertex colors"] = WadMeshLightingType.VertexColors,
        ["in no wad"] = null
    };

    private static bool CanBeColored(TRVersion.Game game, uint id, bool isStatic, string mesh)
    {
        RoomBuilder room = RoomIn(game);

        if (s_meshes[mesh] is { } lighting)
        {
            var wad = new Wad2 { GameVersion = game };
            WadTexture texture = WadFixture.GradientTexture(16, 16);
            WadMoveable moveable = WadFixture.BareMoveable(id, texture);

            moveable.Bones[0].Mesh.LightingType = lighting;
            wad.Moveables.Add(moveable.Id, moveable);
            wad.Statics.Add(new WadStaticId(id), WadFixture.Static(id, texture, lighting));
            room.Room.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
        }

        return isStatic ? room.Add(StaticOf(id)).CanBeColored() : room.Add(MoveableOf(id)).CanBeColored();
    }

    private static string Described(TRVersion.Game game, bool shortened)
    {
        MoveableInstance moveable = Placed(game, MoveableOf(3));
        moveable.LuaName = "name";
        moveable.ScriptId = 21;
        return moveable.GetScriptIDOrName(shortened).Trim();
    }

    private static string CatalogsWithTheProperties(TRVersion.Game game)
    {
        string root = DefaultPaths.CatalogsDirectory;
        string found = ContentOf(LuaPropertyCatalog.GetCatalog(game));
        var folders = new Dictionary<string, string>
        {
            ["TEN"] = "TEN Property Catalogs",
            ["TR1X"] = Path.Combine("TRX Property Catalogs", "TR1X"),
            ["TR2X"] = Path.Combine("TRX Property Catalogs", "TR2X"),
            ["TR3X"] = Path.Combine("TRX Property Catalogs", "TR3X"),
            ["none"] = "no such folder"
        };

        return folders.Single(folder => ContentOf(LuaPropertyCatalog.LoadCatalog(Path.Combine(root, folder.Value), game)) == found).Key;
    }

    private static string ContentOf(Dictionary<LuaPropertyObjectKey, List<LuaPropertyDefinition>> catalog)
        => string.Join("\n", catalog.OrderBy(static entry => entry.Key.Kind).ThenBy(static entry => entry.Key.TypeId).Select(static entry => $"{entry.Key}: {NamesOf(entry.Value)}"));

    private static string? NamesOf(IReadOnlyCollection<LuaPropertyDefinition> definitions)
        => definitions.Count == 0 ? null : string.Join(", ", definitions.Select(static definition => definition.InternalName));

    private static T Reloaded<T>(TRVersion.Game game) where T : ObjectInstance
        => SavedAndLoaded(game).Rooms[0].Objects.OfType<T>().Single();

    private static Level SavedAndLoaded(TRVersion.Game game)
    {
        RoomBuilder room = RoomIn(game);
        Level level = room.Room.Level;

        level.Settings.RemapAnimatedTextures = true;
        level.Settings.RearrangeVerticalRooms = true;
        room.Add(new CameraInstance { CameraMode = CameraInstanceMode.Sniper, MoveTimer = 7, GlideOut = true, LuaName = "camera", ScriptId = 21 });
        room.Add(new SinkInstance { LuaName = "sink", ScriptId = 23 });
        room.Add(new SoundSourceInstance { LuaName = "source", ScriptId = 24 });

        MoveableInstance moveable = room.Add(MoveableOf(3));
        moveable.LuaName = "moveable";
        moveable.ScriptId = 22;
        moveable.RotationX = 30.0f;
        moveable.Ocb = 9;
        moveable.LuaProperties.SetValue("Property", "1");

        StaticInstance staticMesh = room.Add(StaticOf(SomeStatic));
        staticMesh.LuaName = "static";
        staticMesh.ScriptId = 25;
        staticMesh.Scale = 2.0f;
        staticMesh.LuaProperties.SetValue("Property", "1");

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;
        return Prj2Loader.LoadFromPrj2("level.prj2", stream, new CollectingProgressReporter(), CancellationToken.None, new Prj2Loader.Settings());
    }
}
