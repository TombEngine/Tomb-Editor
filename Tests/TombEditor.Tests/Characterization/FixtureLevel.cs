using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// A small, varied TombEngine level that is built in code, for the characterization tests. It has four rooms (a hall, an annex beside it, an upper room
/// over it, and the flip room of the hall) joined by a wall portal and a floor and ceiling portal, one in-memory texture, a few textured faces, sector
/// splits, a ghost block, triggers (one in another room that targets an object), and one object of most kinds.
/// </summary>
/// <remarks>
/// Nothing touches the disk or the renderer. The texture has a path that does not exist and a 256 by 256 image that lives in memory.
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
    public static (Level Level, FixtureHandles Handles) CreateLevel()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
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

        var handles = new FixtureHandles { Hall = hall, Annex = annex, Upper = upper, Island = island, Texture = texture };

        ShapeHall(hall);
        AddPortals(level, handles, hall, annex, upper);
        AddObjects(level, handles);
        AddFlipRoom(level, handles);
        AddTriggers(level, handles);
        TextureFaces(handles);
        AddSettings(level, handles);

        foreach (Room room in level.ExistingRooms)
            room.Rebuild(relight: false);

        return (level, handles);
    }

    /// <summary>Creates an editor over a new fixture level, with no unsaved changes.</summary>
    public static (Editor Editor, FixtureHandles Handles) CreateEditor()
    {
        (Level level, FixtureHandles handles) = CreateLevel();

        var editor = new Editor(new ImmediateSynchronizationContext(), new Configuration(), level);
        editor.HasUnsavedChanges = false;

        return (editor, handles);
    }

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

    private static void AddPortals(Level level, FixtureHandles handles, Room hall, Room annex, Room upper)
    {
        // The hall and the annex overlap by two columns; the portal sits on the east border of the hall.
        handles.WallPortal = new PortalInstance(new RectangleInt2(9, 2, 9, 4), PortalDirection.WallPositiveX, annex);
        hall.AddObject(level, handles.WallPortal);

        // A ceiling portal in the hall is a floor portal in the upper room.
        handles.CeilingPortal = new PortalInstance(new RectangleInt2(3, 6, 5, 7), PortalDirection.Ceiling, upper) { Opacity = PortalOpacity.TraversableFaces };
        hall.AddObject(level, handles.CeilingPortal);
    }

    private static void AddObjects(Level level, FixtureHandles handles)
    {
        Room hall = handles.Hall;

        handles.Door = new MoveableInstance
        {
            WadObjectId = new WadMoveableId(10),
            Position = new Vector3(7680.0f, 0.0f, 5632.0f),
            RotationY = 90.0f,
            Ocb = 5,
            Color = new Vector3(0.5f, 0.5f, 1.0f),
            LuaName = "door_main"
        };
        hall.AddObject(level, handles.Door);
        handles.Door.AllocateNewScriptId();

        handles.Statue = new StaticInstance
        {
            WadObjectId = new WadStaticId(3),
            Position = new Vector3(2560.0f, 0.0f, 2560.0f),
            RotationY = 30.0f,
            Scale = 1.5f,
            Color = new Vector3(0.8f, 0.8f, 0.8f),
            Ocb = 2
        };
        hall.AddObject(level, handles.Statue);
        handles.Statue.AllocateNewScriptId();

        handles.Light = new LightInstance(LightType.Point)
        {
            Position = new Vector3(4608.0f, 1536.0f, 4608.0f),
            Intensity = 0.8f,
            Color = new Vector3(1.0f, 0.9f, 0.7f),
            InnerRange = 2.0f,
            OuterRange = 6.0f
        };
        hall.AddObject(level, handles.Light);

        handles.Camera = new CameraInstance { Position = new Vector3(6656.0f, 1024.0f, 6656.0f), CameraMode = CameraInstanceMode.Locked, MoveTimer = 4, LuaName = "cam_one" };
        hall.AddObject(level, handles.Camera);

        handles.Sink = new SinkInstance { Position = new Vector3(1536.0f, 512.0f, 6656.0f), Strength = 3 };
        hall.AddObject(level, handles.Sink);

        handles.SoundSource = new SoundSourceInstance { Position = new Vector3(5632.0f, 512.0f, 1536.0f), SoundId = 12, PlayMode = SoundSourcePlayMode.Always };
        hall.AddObject(level, handles.SoundSource);

        var eventSet = new VolumeEventSet { Name = "Trap events", Folder = "traps", Activators = VolumeActivators.Player | VolumeActivators.NPCs };
        eventSet.Events[EventType.OnVolumeEnter] = new Event { Mode = EventSetMode.LevelScript, Function = "OnTrapEnter", Argument = "1, 2" };
        level.Settings.VolumeEventSets.Add(eventSet);

        handles.BoxVolume = new BoxVolumeInstance
        {
            Position = new Vector3(3584.0f, 512.0f, 7680.0f),
            Size = new Vector3(2048.0f, 1024.0f, 1024.0f),
            RotationY = 45.0f,
            EventSet = eventSet,
            LuaName = "vol_trap",
            DetectInAdjacentRooms = true
        };
        hall.AddObject(level, handles.BoxVolume);

        handles.FlybyFirst = new FlybyCameraInstance
        {
            Position = new Vector3(1536.0f, 1536.0f, 1536.0f),
            Sequence = 1,
            Number = 0,
            Timer = 32,
            Speed = 2.0f,
            Fov = 70.0f
        };
        hall.AddObject(level, handles.FlybyFirst);

        handles.FlybySecond = new FlybyCameraInstance
        {
            Position = new Vector3(8192.0f, 1536.0f, 1536.0f),
            Sequence = 1,
            Number = 1,
            RotationY = 180.0f
        };
        hall.AddObject(level, handles.FlybySecond);

        handles.Memo = new MemoInstance { Position = new Vector3(2048.0f, 256.0f, 8192.0f), Text = "Remember the key", AlwaysDisplay = true };
        hall.AddObject(level, handles.Memo);

        handles.Ghost = new GhostBlockInstance { Floor = new SectorSurface { XnZp = 256 }, Ceiling = new SectorSurface { XpZn = -256 } };
        handles.Ghost.SectorPosition = new VectorInt2(4, 3);
        hall.AddObject(level, handles.Ghost);

        Room annex = handles.Annex;

        handles.AnnexStatic = new StaticInstance { WadObjectId = new WadStaticId(5), Position = new Vector3(3584.0f, 0.0f, 3584.0f), ScriptId = null };
        annex.AddObject(level, handles.AnnexStatic);

        handles.SphereVolume = new SphereVolumeInstance { Position = new Vector3(2560.0f, 512.0f, 2560.0f), Scale = 4.0f, EventSet = eventSet, LuaName = "vol_sphere" };
        annex.AddObject(level, handles.SphereVolume);

        handles.AnnexMoveable = new MoveableInstance { WadObjectId = new WadMoveableId(20), Position = new Vector3(4608.0f, 0.0f, 4608.0f), LuaName = "annex_guard" };
        annex.AddObject(level, handles.AnnexMoveable);

        handles.UpperMoveable = new MoveableInstance { WadObjectId = new WadMoveableId(30), Position = new Vector3(3072.0f, 0.0f, 3072.0f), RotationY = 45.0f };
        handles.Upper.AddObject(level, handles.UpperMoveable);
        handles.UpperMoveable.AllocateNewScriptId();

        handles.IslandStatic = new StaticInstance { WadObjectId = new WadStaticId(7), Position = new Vector3(3072.0f, 0.0f, 3072.0f), RotationY = 270.0f };
        handles.Island.AddObject(level, handles.IslandStatic);

        handles.UpperLight = new LightInstance(LightType.Spot) { Position = new Vector3(3072.0f, 2048.0f, 3072.0f), RotationX = -90.0f, Intensity = 0.6f };
        handles.Upper.AddObject(level, handles.UpperLight);
    }

    private static void AddFlipRoom(Level level, FixtureHandles handles)
    {
        // The same steps as EditorActions.AlternateRoomEnable.
        Room flipped = handles.Hall.Clone(level, instance => instance.CopyToAlternateRooms);

        flipped.Properties.Locked = false;
        flipped.Name = "Hall (Flipped)";
        flipped.Rebuild(relight: false);

        level.Rooms[FlippedSlot] = flipped;
        handles.Hall.AlternateGroup = 0;
        handles.Hall.AlternateRoom = flipped;
        flipped.AlternateGroup = 0;
        flipped.AlternateBaseRoom = handles.Hall;

        handles.Flipped = flipped;
    }

    private static void AddTriggers(Level level, FixtureHandles handles)
    {
        handles.SwitchTrigger = new TriggerInstance(new RectangleInt2(6, 2, 6, 3))
        {
            TriggerType = TriggerType.Switch,
            TargetType = TriggerTargetType.Object,
            Target = handles.Door,
            Timer = new TriggerParameterUshort(3),
            OneShot = true,
            CodeBits = 0x0f
        };
        handles.Hall.AddObject(level, handles.SwitchTrigger);

        handles.CameraTrigger = new TriggerInstance(new RectangleInt2(6, 3, 7, 3))
        {
            TriggerType = TriggerType.Pad,
            TargetType = TriggerTargetType.Camera,
            Target = handles.Camera,
            Timer = new TriggerParameterUshort(0)
        };
        handles.Hall.AddObject(level, handles.CameraTrigger);

        handles.EffectTrigger = new TriggerInstance(new RectangleInt2(1, 8, 1, 8))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = TriggerTargetType.FlipEffect,
            Target = new TriggerParameterUshort(5),
            Timer = new TriggerParameterUshort(0)
        };
        handles.Hall.AddObject(level, handles.EffectTrigger);

        // A trigger in the annex that targets the door in the hall.
        handles.CrossRoomTrigger = new TriggerInstance(new RectangleInt2(3, 3, 3, 3))
        {
            TriggerType = TriggerType.Heavy,
            TargetType = TriggerTargetType.Object,
            Target = handles.Door,
            Timer = new TriggerParameterUshort(0)
        };
        handles.Annex.AddObject(level, handles.CrossRoomTrigger);
    }

    private static void TextureFaces(FixtureHandles handles)
    {
        TextureArea floor = Area(handles.Texture, BlendMode.Normal, false, 0.0f);
        TextureArea additive = Area(handles.Texture, BlendMode.Additive, true, 64.0f);

        handles.Hall.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, floor);
        handles.Hall.Sectors[2, 2].SetFaceTexture(SectorFace.Wall_PositiveX_QA, additive);
        handles.Hall.Sectors[6, 6].SetFaceTexture(SectorFace.Ceiling, additive);
        handles.Hall.Sectors[3, 2].SetFaceTexture(SectorFace.Floor_Triangle2, floor);
        handles.Hall.Sectors[5, 3].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        handles.Annex.Sectors[4, 4].SetFaceTexture(SectorFace.Floor, floor);
    }

    /// <summary>Creates the texture area that the selections of the tests give to the editor as its selected texture.</summary>
    /// <param name="texture">The texture of the fixture.</param>
    public static TextureArea CreateTextureArea(Texture texture)
        => Area(texture, BlendMode.Additive, true, 32.0f);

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

    private static void AddSettings(Level level, FixtureHandles handles)
    {

        var animated = new AnimatedTextureSet { Name = "Water", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 8.0f };
        animated.Frames.Add(new AnimatedTextureFrame { Texture = handles.Texture, TexCoord0 = new Vector2(0, 0), TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(64, 64), TexCoord3 = new Vector2(0, 64), Repeat = 2 });
        animated.Frames.Add(new AnimatedTextureFrame { Texture = handles.Texture, TexCoord0 = new Vector2(64, 0), TexCoord1 = new Vector2(128, 0), TexCoord2 = new Vector2(128, 64), TexCoord3 = new Vector2(64, 64) });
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
            LoadException = null;
        }
    }
}

/// <summary>The objects of <see cref="FixtureLevel"/> by name, for the selections of the tests.</summary>
public sealed class FixtureHandles
{
    public Room Hall { get; set; } = null!;

    public Room Annex { get; set; } = null!;

    public Room Upper { get; set; } = null!;

    public Room Flipped { get; set; } = null!;

    public Room Island { get; set; } = null!;

    public LevelTexture Texture { get; set; } = null!;

    public MoveableInstance Door { get; set; } = null!;

    public StaticInstance Statue { get; set; } = null!;

    public LightInstance Light { get; set; } = null!;

    public CameraInstance Camera { get; set; } = null!;

    public SinkInstance Sink { get; set; } = null!;

    public SoundSourceInstance SoundSource { get; set; } = null!;

    public BoxVolumeInstance BoxVolume { get; set; } = null!;

    public FlybyCameraInstance FlybyFirst { get; set; } = null!;

    public FlybyCameraInstance FlybySecond { get; set; } = null!;

    public MemoInstance Memo { get; set; } = null!;

    public GhostBlockInstance Ghost { get; set; } = null!;

    public PortalInstance WallPortal { get; set; } = null!;

    public PortalInstance CeilingPortal { get; set; } = null!;

    public StaticInstance AnnexStatic { get; set; } = null!;

    public SphereVolumeInstance SphereVolume { get; set; } = null!;

    public MoveableInstance AnnexMoveable { get; set; } = null!;

    public MoveableInstance UpperMoveable { get; set; } = null!;

    public LightInstance UpperLight { get; set; } = null!;

    public StaticInstance IslandStatic { get; set; } = null!;

    public TriggerInstance SwitchTrigger { get; set; } = null!;

    public TriggerInstance CameraTrigger { get; set; } = null!;

    public TriggerInstance EffectTrigger { get; set; } = null!;

    public TriggerInstance CrossRoomTrigger { get; set; } = null!;

    /// <summary>Gets an object of the fixture by its name.</summary>
    /// <param name="name">The name, which is the name of the property.</param>
    public ObjectInstance Get(string name)
        => (ObjectInstance)typeof(FixtureHandles).GetProperty(name)!.GetValue(this)!;
}

/// <summary>A synchronization context that runs a callback at once on the calling thread.</summary>
internal sealed class ImmediateSynchronizationContext : SynchronizationContext
{
    public override void Send(SendOrPostCallback callback, object? state)
        => callback(state);
}
