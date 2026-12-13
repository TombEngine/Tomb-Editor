using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization;

/// <summary>The game versions that the fixture is built for.</summary>
public enum FixtureKind
{
    /// <summary>The main fixture: a TombEngine level, which has volumes, Lua names and event sets.</summary>
    TombEngine,

    /// <summary>The same rooms for a legacy game (TR2): no volumes and no event sets, for the commands that depend on the game version.</summary>
    Tr2
}

/// <summary>
/// A small, varied level that is built in code, for the characterization tests. It has five rooms (a hall, an annex beside it, an upper room that holds
/// water over it, the flip room of the hall, and an island with quicksand and a sky that has no portals) joined by a wall portal and a floor and ceiling
/// portal, one in-memory texture, a few textured faces, sector splits, a ghost block, triggers (one in another room that targets an object), and one
/// object of most kinds, among them imported geometry that was never loaded, Lua properties and event set nodes.
/// </summary>
/// <remarks>
/// Nothing touches the disk or the renderer. The texture has a path that does not exist and a 256 by 256 image that lives in memory; the imported geometry
/// has a path that does not exist, so it keeps its settings and has no model. The <c>Editor</c> constructor watches the default configuration file next to
/// TombLib.dll and may create the <c>Configs</c> folder of the test output; that is not seamed without a change to the product, and <c>Dispose</c> stops
/// the watcher.
/// </remarks>
public static class FixtureLevel
{
    /// <summary>The slot of the hall.</summary>
    public const int HallSlot = 0;

    /// <summary>The slot of the annex.</summary>
    public const int AnnexSlot = 1;

    /// <summary>The slot of the upper room.</summary>
    public const int UpperSlot = 2;

    /// <summary>The slot of the flip room of the hall.</summary>
    public const int FlippedSlot = 3;

    /// <summary>The slot of the island, a room without portals.</summary>
    public const int IslandSlot = 4;

    /// <summary>Creates the level of the fixture with its handles.</summary>
    /// <param name="kind">The game version of the fixture.</param>
    public static (Level Level, FixtureHandles Handles) CreateLevel(FixtureKind kind = FixtureKind.TombEngine)
    {
        // The editor always runs with the engine catalogs loaded; loading them here also keeps the goldens independent of test order.
        EngineCatalog.EnsureLoaded();

        bool tombEngine = kind == FixtureKind.TombEngine;
        Level level = Level.CreateSimpleLevel(tombEngine ? TRVersion.Game.TombEngine : TRVersion.Game.TR2);

        level.Settings.LastSelectedRoom = HallSlot;
        level.Settings.DefaultAmbientLight = new Vector3(0.25f, 0.25f, 0.25f);

        var texture = new InMemoryTexture(level.Settings, "textures/fixture.png");

        level.Settings.Textures.Add(texture);
        level.Settings.SelectedSounds.AddRange([3, 7]);

        var hall = new Room(level, 10, 10, level.Settings.DefaultAmbientLight, "Hall");
        var annex = new Room(level, 8, 8, level.Settings.DefaultAmbientLight, "Annex") { Position = new VectorInt3(8, 0, 0) };
        var upper = new Room(level, 6, 6, level.Settings.DefaultAmbientLight, "Upper") { Position = new VectorInt3(2, 3072, 2) };
        var island = new Room(level, 6, 6, level.Settings.DefaultAmbientLight, "Island") { Position = new VectorInt3(30, 0, 30) };

        level.Rooms[HallSlot] = hall;
        level.Rooms[AnnexSlot] = annex;
        level.Rooms[UpperSlot] = upper;
        level.Rooms[IslandSlot] = island;

        hall.Properties.Tags.Add("main");
        annex.Properties.FlagOutside = true;
        upper.Properties.Type = RoomType.Water;
        island.Properties.Type = RoomType.Quicksand;
        island.Properties.FlagHorizon = true;

        ShapeHall(hall);

        (PortalInstance wallPortal, PortalInstance ceilingPortal) = AddPortals(level, hall, annex, upper);
        VolumeEventSet? eventSet = tombEngine ? CreateEventSet(level) : null;
        ImportedGeometry? importedGeometry = tombEngine ? CreateImportedGeometry(level) : null;
        FixtureObjects objects = AddObjects(level, hall, annex, upper, island, eventSet, importedGeometry, tombEngine);
        Room flipped = AddFlipRoom(level, hall);
        FixtureTriggers triggers = AddTriggers(level, hall, annex, upper, objects, eventSet);

        TextureFaces(hall, annex, texture);
        AddSettings(level, texture);

        foreach (Room room in level.ExistingRooms)
            room.Rebuild(relight: false);

        var handles = new FixtureHandles
        {
            Hall = hall,
            Annex = annex,
            Upper = upper,
            Flipped = flipped,
            Island = island,
            Texture = texture,
            Door = objects.Door,
            Statue = objects.Statue,
            Light = objects.Light,
            Camera = objects.Camera,
            Sink = objects.Sink,
            SoundSource = objects.SoundSource,
            BoxVolume = objects.BoxVolume,
            FlybyFirst = objects.FlybyFirst,
            FlybySecond = objects.FlybySecond,
            Memo = objects.Memo,
            Ghost = objects.Ghost,
            Imported = objects.Imported,
            WallPortal = wallPortal,
            CeilingPortal = ceilingPortal,
            AnnexStatic = objects.AnnexStatic,
            SphereVolume = objects.SphereVolume,
            AnnexMoveable = objects.AnnexMoveable,
            UpperMoveable = objects.UpperMoveable,
            UpperLight = objects.UpperLight,
            IslandStatic = objects.IslandStatic,
            SwitchTrigger = triggers.Switch,
            CameraTrigger = triggers.Camera,
            EffectTrigger = triggers.Effect,
            CrossRoomTrigger = triggers.CrossRoom,
            RoomTrigger = triggers.Room,
            StringTrigger = triggers.String
        };

        return (level, handles);
    }

    /// <summary>Creates an editor over a new fixture level, with no unsaved changes.</summary>
    /// <param name="kind">The game version of the fixture.</param>
    public static (Editor Editor, FixtureHandles Handles) CreateEditor(FixtureKind kind = FixtureKind.TombEngine)
    {
        (Level level, FixtureHandles handles) = CreateLevel(kind);

        // The statistics of the level are computed on a background task that reads the level and raises an event whenever it finishes, the watcher of the level
        // files reloads changed files, and the autosave saves on a timer; each acts in the background and is a race with
        // the test, so all three are off (configuration options, no product change).
        var configuration = new Configuration();

        configuration.Window_Layout.ShowStats = false;
        configuration.Editor_ReloadFilesAutomaticallyWhenChanged = false;
        configuration.AutoSave_Enable = false;

        var editor = new Editor(new ImmediateSynchronizationContext(), configuration, level)
        {
            HasUnsavedChanges = false
        };

        return (editor, handles);
    }

    /// <summary>Creates the texture area that the selections of the tests give to the editor as its selected texture.</summary>
    /// <param name="texture">The texture of the fixture.</param>
    /// <param name="blend">The blending mode.</param>
    /// <param name="doubleSided">Whether the texture is double-sided.</param>
    public static TextureArea CreateTextureArea(Texture texture, BlendMode blend = BlendMode.Normal, bool doubleSided = false)
        => Area(texture, blend, doubleSided, 32.0f);

    private static void ShapeHall(Room hall)
    {
        // A sloped floor, a diagonal floor step, a floor and a ceiling split, a flagged sector and a wall.
        hall.Sectors[2, 2].Floor.XnZp = 256;
        hall.Sectors[2, 2].Floor.XpZp = 256;

        hall.Sectors[3, 2].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        hall.Sectors[3, 2].Floor.XnZp = 512;

        hall.Sectors[4, 2].ExtraFloorSplits.Add(new SectorSplit(768, 768, 1024, 1024));
        hall.Sectors[4, 2].ExtraCeilingSplits.Add(new SectorSplit(2560));

        hall.Sectors[5, 3].Flags = SectorFlags.Box | SectorFlags.Monkey;
        hall.Sectors[2, 4].Type = SectorType.Wall;

        hall.Sectors[7, 7].Ceiling.XnZn = 2816;
        hall.Sectors[7, 7].Ceiling.XpZp = 2816;
        hall.Sectors[6, 6].Floor.XnZn = 128;
    }

    private static (PortalInstance Wall, PortalInstance Ceiling) AddPortals(Level level, Room hall, Room annex, Room upper)
    {
        // The hall and the annex overlap by two columns; the portal sits on the east border of the hall.
        var wall = new PortalInstance(new RectangleInt2(9, 2, 9, 4), PortalDirection.WallPositiveX, annex);

        hall.AddObject(level, wall);

        // A ceiling portal in the hall is a floor portal in the upper room.
        var ceiling = new PortalInstance(new RectangleInt2(3, 6, 5, 7), PortalDirection.Ceiling, upper) { Opacity = PortalOpacity.TraversableFaces };

        hall.AddObject(level, ceiling);
        return (wall, ceiling);
    }

    private static VolumeEventSet CreateEventSet(Level level)
    {
        var eventSet = new VolumeEventSet { Name = "Trap events", Folder = "traps", Activators = VolumeActivators.Player | VolumeActivators.NPCs };

        eventSet.Events[EventType.OnVolumeEnter] = new Event { Mode = EventSetMode.LevelScript, Function = "OnTrapEnter", Argument = "1, 2" };

        // A node graph: an action that leads to another action, and a condition with an else branch.
        var heal = new TriggerNodeAction { Function = "Lara.SetHealth", Name = "Heal", Color = new Vector3(0.2f, 0.8f, 0.4f), ScreenPosition = new Vector2(10.0f, 20.0f) };
        var log = new TriggerNodeAction { Function = "Util.Log", Name = "Log", Previous = heal, ScreenPosition = new Vector2(10.0f, 60.0f) };
        var elseNode = new TriggerNodeAction { Function = "Util.Log", Name = "Else log", ScreenPosition = new Vector2(120.0f, 100.0f) };
        var condition = new TriggerNodeCondition { Function = "Lara.HasItem", Name = "Has key", Locked = true, Else = elseNode, ScreenPosition = new Vector2(10.0f, 100.0f) };

        heal.Arguments.Add(new TriggerNodeArgument { Name = "amount", Value = "50" });
        log.Arguments.Add(new TriggerNodeArgument { Name = "text", Value = "healed 'once'" });
        elseNode.Arguments.Add(new TriggerNodeArgument { Name = "text", Value = "no key" });
        condition.Arguments.Add(new TriggerNodeArgument { Name = "item", Value = "KEY_1" });
        condition.Arguments.Add(new TriggerNodeArgument { Name = "operator", Value = "Equal" });
        elseNode.Previous = condition;
        heal.Next = log;

        eventSet.Events[EventType.OnVolumeLeave] = new Event { Mode = EventSetMode.NodeEditor, CallCounter = 2, Nodes = [heal, condition], NodePosition = new Vector2(5.0f, 5.0f) };
        level.Settings.VolumeEventSets.Add(eventSet);

        return eventSet;
    }

    private static ImportedGeometry CreateImportedGeometry(Level level)
    {
        var geometry = new ImportedGeometry();
        var info = new ImportedGeometryInfo
        {
            Name = "Crate",
            Path = "models/crate.obj",
            Scale = 0.5f,
            SwapXZ = true,
            FlipY = true,
            FlipZ = true,
            MappedUV = true,
            InvertFaces = true
        };

        level.Settings.ImportedGeometries.Add(geometry);

        // The file does not exist, so the geometry keeps its settings and has no model (nothing graphical is touched).
        level.Settings.ImportedGeometryUpdate(geometry, info);
        return geometry;
    }

    private static FixtureObjects AddObjects(Level level, Room hall, Room annex, Room upper, Room island, VolumeEventSet? eventSet, ImportedGeometry? importedGeometry,
        bool tombEngine)
    {
        var door = new MoveableInstance
        {
            WadObjectId = new WadMoveableId(10),
            Position = new Vector3(7680.0f, 0.0f, 5632.0f),
            RotationY = 90.0f,
            Ocb = 5,
            Color = new Vector3(0.5f, 0.5f, 1.0f),
            LuaName = "door_main"
        };

        door.LuaProperties.SetValue("health", "100");
        door.LuaProperties.SetValue("locked", "true");
        hall.AddObject(level, door);
        door.AllocateNewScriptId();

        var statue = new StaticInstance
        {
            WadObjectId = new WadStaticId(3),
            Position = new Vector3(2560.0f, 0.0f, 2560.0f),
            RotationY = 30.0f,
            Scale = 1.5f,
            Color = new Vector3(0.8f, 0.8f, 0.8f),
            Ocb = 2
        };

        statue.LuaProperties.SetValue("shatter", "true");
        hall.AddObject(level, statue);
        statue.AllocateNewScriptId();

        var light = new LightInstance(LightType.Point)
        {
            Position = new Vector3(4608.0f, 1536.0f, 4608.0f),
            Intensity = 0.8f,
            Color = new Vector3(1.0f, 0.9f, 0.7f),
            InnerRange = 2.0f,
            OuterRange = 6.0f
        };

        hall.AddObject(level, light);

        var camera = new CameraInstance { Position = new Vector3(6656.0f, 1024.0f, 6656.0f), CameraMode = CameraInstanceMode.Locked, MoveTimer = 4, LuaName = "cam_one" };

        hall.AddObject(level, camera);

        var sink = new SinkInstance { Position = new Vector3(1536.0f, 512.0f, 6656.0f), Strength = 3 };

        hall.AddObject(level, sink);

        var soundSource = new SoundSourceInstance { Position = new Vector3(5632.0f, 512.0f, 1536.0f), SoundId = 12, PlayMode = SoundSourcePlayMode.Always };

        hall.AddObject(level, soundSource);

        BoxVolumeInstance? boxVolume = null;

        if (tombEngine)
        {
            boxVolume = new BoxVolumeInstance
            {
                Position = new Vector3(3584.0f, 512.0f, 7680.0f),
                Size = new Vector3(2048.0f, 1024.0f, 1024.0f),
                RotationY = 45.0f,
                EventSet = eventSet,
                LuaName = "vol_trap",
                DetectInAdjacentRooms = true
            };

            hall.AddObject(level, boxVolume);
        }

        var flybyFirst = new FlybyCameraInstance
        {
            Position = new Vector3(1536.0f, 1536.0f, 1536.0f),
            Sequence = 1,
            Number = 0,
            Timer = 32,
            Speed = 2.0f,
            Fov = 70.0f
        };

        hall.AddObject(level, flybyFirst);

        var flybySecond = new FlybyCameraInstance
        {
            Position = new Vector3(8192.0f, 1536.0f, 1536.0f),
            Sequence = 1,
            Number = 1,
            RotationY = 180.0f
        };

        hall.AddObject(level, flybySecond);

        var memo = new MemoInstance { Position = new Vector3(2048.0f, 256.0f, 8192.0f), Text = "Remember the key", AlwaysDisplay = true };

        hall.AddObject(level, memo);

        ImportedGeometryInstance? imported = null;

        if (importedGeometry is not null)
        {
            imported = new ImportedGeometryInstance
            {
                Model = importedGeometry,
                Position = new Vector3(5632.0f, 0.0f, 7680.0f),
                Scale = 2.0f,
                Color = new Vector3(0.9f, 0.9f, 1.0f),
                LightingModel = ImportedGeometryLightingModel.VertexColors,
                SharpEdges = true
            };

            hall.AddObject(level, imported);
        }

        var ghost = new GhostBlockInstance { Floor = new SectorSurface { XnZp = 256 }, Ceiling = new SectorSurface { XpZn = -256 }, SelectedCorner = SectorEdge.XpZp };

        ghost.SectorPosition = new VectorInt2(4, 3);
        hall.AddObject(level, ghost);

        var annexStatic = new StaticInstance { WadObjectId = new WadStaticId(5), Position = new Vector3(3584.0f, 0.0f, 3584.0f) };

        annex.AddObject(level, annexStatic);

        SphereVolumeInstance? sphereVolume = null;

        if (tombEngine)
        {
            sphereVolume = new SphereVolumeInstance { Position = new Vector3(2560.0f, 512.0f, 2560.0f), Scale = 4.0f, EventSet = eventSet, LuaName = "vol_sphere" };
            annex.AddObject(level, sphereVolume);
        }

        var annexMoveable = new MoveableInstance { WadObjectId = new WadMoveableId(20), Position = new Vector3(4608.0f, 0.0f, 4608.0f), LuaName = "annex_guard" };

        annex.AddObject(level, annexMoveable);

        var upperMoveable = new MoveableInstance { WadObjectId = new WadMoveableId(30), Position = new Vector3(3072.0f, 0.0f, 3072.0f), RotationY = 45.0f };

        upper.AddObject(level, upperMoveable);
        upperMoveable.AllocateNewScriptId();

        var upperLight = new LightInstance(LightType.Spot) { Position = new Vector3(3072.0f, 2048.0f, 3072.0f), RotationX = -90.0f, Intensity = 0.6f };

        upper.AddObject(level, upperLight);

        var islandStatic = new StaticInstance { WadObjectId = new WadStaticId(7), Position = new Vector3(3072.0f, 0.0f, 3072.0f), RotationY = 270.0f };

        island.AddObject(level, islandStatic);

        return new FixtureObjects
        {
            Door = door,
            Statue = statue,
            Light = light,
            Camera = camera,
            Sink = sink,
            SoundSource = soundSource,
            BoxVolume = boxVolume,
            FlybyFirst = flybyFirst,
            FlybySecond = flybySecond,
            Memo = memo,
            Ghost = ghost,
            Imported = imported,
            AnnexStatic = annexStatic,
            SphereVolume = sphereVolume,
            AnnexMoveable = annexMoveable,
            UpperMoveable = upperMoveable,
            UpperLight = upperLight,
            IslandStatic = islandStatic
        };
    }

    // The same steps as EditorActions.AlternateRoomEnable.
    private static Room AddFlipRoom(Level level, Room hall)
    {
        Room flipped = hall.Clone(level, instance => instance.CopyToAlternateRooms);

        flipped.Properties.Locked = false;
        flipped.Name = "Hall (Flipped)";
        flipped.Rebuild(relight: false);

        level.Rooms[FlippedSlot] = flipped;
        hall.AlternateGroup = 0;
        hall.AlternateRoom = flipped;
        flipped.AlternateGroup = 0;
        flipped.AlternateBaseRoom = hall;

        return flipped;
    }

    private static FixtureTriggers AddTriggers(Level level, Room hall, Room annex, Room upper, FixtureObjects objects, VolumeEventSet? eventSet)
    {
        var switchTrigger = new TriggerInstance(new RectangleInt2(6, 2, 6, 3))
        {
            TriggerType = TriggerType.Switch,
            TargetType = TriggerTargetType.Object,
            Target = objects.Door,
            Timer = new TriggerParameterUshort(3),
            OneShot = true,
            CodeBits = 0x0f
        };

        hall.AddObject(level, switchTrigger);

        var cameraTrigger = new TriggerInstance(new RectangleInt2(6, 3, 7, 3))
        {
            TriggerType = TriggerType.Pad,
            TargetType = TriggerTargetType.Camera,
            Target = objects.Camera,
            Timer = new TriggerParameterUshort(0)
        };

        hall.AddObject(level, cameraTrigger);

        var effectTrigger = new TriggerInstance(new RectangleInt2(1, 8, 1, 8))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = TriggerTargetType.FlipEffect,
            Target = new TriggerParameterUshort(5),
            Timer = new TriggerParameterUshort(0)
        };

        hall.AddObject(level, effectTrigger);

        // A trigger in the annex that targets the door in the hall.
        var crossRoomTrigger = new TriggerInstance(new RectangleInt2(3, 3, 3, 3))
        {
            TriggerType = TriggerType.Heavy,
            TargetType = TriggerTargetType.Object,
            Target = objects.Door,
            Timer = new TriggerParameterUshort(0)
        };

        annex.AddObject(level, crossRoomTrigger);

        // A trigger whose target is a room, and a trigger whose parameters are strings.
        var roomTrigger = new TriggerInstance(new RectangleInt2(8, 8, 8, 8))
        {
            TriggerType = TriggerType.Antitrigger,
            TargetType = TriggerTargetType.FlipMap,
            Target = upper,
            Timer = new TriggerParameterUshort(1)
        };

        hall.AddObject(level, roomTrigger);

        var stringTrigger = new TriggerInstance(new RectangleInt2(2, 8, 3, 8))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = eventSet is null ? TriggerTargetType.ActionNg : TriggerTargetType.VolumeEvent,
            Target = new TriggerParameterString("Trap events"),
            Extra = new TriggerParameterString("extra 'text'"),
            Timer = new TriggerParameterString("5")
        };

        hall.AddObject(level, stringTrigger);

        return new FixtureTriggers { Switch = switchTrigger, Camera = cameraTrigger, Effect = effectTrigger, CrossRoom = crossRoomTrigger, Room = roomTrigger, String = stringTrigger };
    }

    private static void TextureFaces(Room hall, Room annex, LevelTexture texture)
    {
        TextureArea floor = Area(texture, BlendMode.Normal, false, 0.0f);
        TextureArea additive = Area(texture, BlendMode.Additive, true, 64.0f);

        hall.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, floor);
        hall.Sectors[2, 2].SetFaceTexture(SectorFace.Wall_PositiveX_QA, additive);
        hall.Sectors[6, 6].SetFaceTexture(SectorFace.Ceiling, additive);
        hall.Sectors[3, 2].SetFaceTexture(SectorFace.Floor_Triangle2, floor);
        hall.Sectors[5, 3].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        annex.Sectors[4, 4].SetFaceTexture(SectorFace.Floor, floor);
    }

    private static TextureArea Area(Texture texture, BlendMode blend, bool doubleSided, float offset)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(offset, offset),
            TexCoord1 = new Vector2(offset + 64.0f, offset),
            TexCoord2 = new Vector2(offset + 64.0f, offset + 64.0f),
            TexCoord3 = new Vector2(offset, offset + 64.0f),
            ParentArea = new Rectangle2(offset, offset, offset + 64.0f, offset + 64.0f),
            BlendMode = blend,
            DoubleSided = doubleSided
        };

    private static void AddSettings(Level level, LevelTexture texture)
    {
        var animated = new AnimatedTextureSet { Name = "Water", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 8.0f };

        animated.Frames.Add(new AnimatedTextureFrame
        {
            Texture = texture,
            TexCoord0 = new Vector2(0.0f, 0.0f),
            TexCoord1 = new Vector2(64.0f, 0.0f),
            TexCoord2 = new Vector2(64.0f, 64.0f),
            TexCoord3 = new Vector2(0.0f, 64.0f),
            Repeat = 2
        });

        animated.Frames.Add(new AnimatedTextureFrame
        {
            Texture = texture,
            TexCoord0 = new Vector2(64.0f, 0.0f),
            TexCoord1 = new Vector2(128.0f, 0.0f),
            TexCoord2 = new Vector2(128.0f, 64.0f),
            TexCoord3 = new Vector2(64.0f, 64.0f)
        });

        level.Settings.AnimatedTextureSets.Add(animated);

        var global = new GlobalEventSet { Name = "Level loop", Folder = string.Empty };

        global.Events[EventType.OnLoop] = new Event { Mode = EventSetMode.LevelScript, Function = "OnLoop", CallCounter = 3 };
        level.Settings.GlobalEventSets.Add(global);
    }

    /// <summary>A level texture whose image lives in memory; its path is relative and names no file.</summary>
    private sealed class InMemoryTexture : LevelTexture
    {
        public InMemoryTexture(LevelSettings settings, string path)
            : base(settings, path)
        {
            Image = ImageC.CreateNew(256, 256);
            ResizeFootStepSounds(4, 4);
            ResizeBumpMappingInfos(4, 4);
            SetFootStepSound(1, 1, TextureFootStep.Type.Stone);
            SetFootStepSound(3, 0, TextureFootStep.Type.Wood);
            SetBumpMappingLevel(2, 0, BumpMappingLevel.Level2);
            LoadException = null;
        }
    }

    private sealed class FixtureObjects
    {
        public required MoveableInstance Door { get; init; }

        public required StaticInstance Statue { get; init; }

        public required LightInstance Light { get; init; }

        public required CameraInstance Camera { get; init; }

        public required SinkInstance Sink { get; init; }

        public required SoundSourceInstance SoundSource { get; init; }

        public required BoxVolumeInstance? BoxVolume { get; init; }

        public required FlybyCameraInstance FlybyFirst { get; init; }

        public required FlybyCameraInstance FlybySecond { get; init; }

        public required MemoInstance Memo { get; init; }

        public required GhostBlockInstance Ghost { get; init; }

        public required ImportedGeometryInstance? Imported { get; init; }

        public required StaticInstance AnnexStatic { get; init; }

        public required SphereVolumeInstance? SphereVolume { get; init; }

        public required MoveableInstance AnnexMoveable { get; init; }

        public required MoveableInstance UpperMoveable { get; init; }

        public required LightInstance UpperLight { get; init; }

        public required StaticInstance IslandStatic { get; init; }
    }

    private sealed class FixtureTriggers
    {
        public required TriggerInstance Switch { get; init; }

        public required TriggerInstance Camera { get; init; }

        public required TriggerInstance Effect { get; init; }

        public required TriggerInstance CrossRoom { get; init; }

        public required TriggerInstance Room { get; init; }

        public required TriggerInstance String { get; init; }
    }
}

/// <summary>The objects of <see cref="FixtureLevel"/> by name, for the selections of the tests. The objects that only the TombEngine fixture has are <see langword="null"/> in the legacy one.</summary>
public sealed class FixtureHandles
{
    public required Room Hall { get; init; }

    public required Room Annex { get; init; }

    public required Room Upper { get; init; }

    public required Room Flipped { get; init; }

    public required Room Island { get; init; }

    public required LevelTexture Texture { get; init; }

    public required MoveableInstance Door { get; init; }

    public required StaticInstance Statue { get; init; }

    public required LightInstance Light { get; init; }

    public required CameraInstance Camera { get; init; }

    public required SinkInstance Sink { get; init; }

    public required SoundSourceInstance SoundSource { get; init; }

    public required BoxVolumeInstance? BoxVolume { get; init; }

    public required FlybyCameraInstance FlybyFirst { get; init; }

    public required FlybyCameraInstance FlybySecond { get; init; }

    public required MemoInstance Memo { get; init; }

    public required GhostBlockInstance Ghost { get; init; }

    public required ImportedGeometryInstance? Imported { get; init; }

    public required PortalInstance WallPortal { get; init; }

    public required PortalInstance CeilingPortal { get; init; }

    public required StaticInstance AnnexStatic { get; init; }

    public required SphereVolumeInstance? SphereVolume { get; init; }

    public required MoveableInstance AnnexMoveable { get; init; }

    public required MoveableInstance UpperMoveable { get; init; }

    public required LightInstance UpperLight { get; init; }

    public required StaticInstance IslandStatic { get; init; }

    public required TriggerInstance SwitchTrigger { get; init; }

    public required TriggerInstance CameraTrigger { get; init; }

    public required TriggerInstance EffectTrigger { get; init; }

    public required TriggerInstance CrossRoomTrigger { get; init; }

    public required TriggerInstance RoomTrigger { get; init; }

    public required TriggerInstance StringTrigger { get; init; }

    /// <summary>Gets an object of the fixture by its name.</summary>
    /// <param name="name">The name, which is the name of the property.</param>
    public ObjectInstance Get(string name)
        => typeof(FixtureHandles).GetProperty(name)?.GetValue(this) as ObjectInstance
            ?? throw new InvalidOperationException($"The fixture has no object named {name}.");
}

/// <summary>A synchronization context that runs a callback at once on the calling thread.</summary>
internal sealed class ImmediateSynchronizationContext : SynchronizationContext
{
    public override void Send(SendOrPostCallback callback, object? state)
        => callback(state);
}
