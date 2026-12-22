using System.Collections;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The tables of objects that the compilers number for the level file and the triggers, written out value by value for a level built for them: cameras
/// of every mode, sinks in two rooms, flyby cameras of three sequences with a duplicate, sound sources of every play mode in a plain room and in a
/// room with a flip room, an empty sound source and one whose sound is missing, and triggers that name moveables, an AI object, a moveable missing from
/// the wad, cameras, a sink and a flyby camera, and (with the extended trigger set) statics with and without a script id and a room. The goldens hold the number each object
/// gets, the camera, flyby camera, sink and sound source entries the compiler writes, the floor data words with the trigger parameters, and the
/// warnings, for every classic game version and TombEngine. The compiled output goldens hold most of these as checksums only.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CompiledObjectTablesGoldenTests
{
    private const int Click = Level.FullClickHeight;

    // A moveable id that no wad of the level holds, and a sound id that the sound catalog does not have.
    private const uint MissingMoveableId = 999;
    private const int MissingSoundId = 77;

    // Flip effects of the extended trigger set whose timer is a static and a room.
    private const ushort StaticTimerEffect = 160;
    private const ushort RoomTimerEffect = 176;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    // The index tables of the compilers, by the title in the golden: the moveables and AI objects in fields of the compiler, the cameras in its camera
    // tables.
    private static readonly (string Title, Func<LevelCompiler, object?> Table)[] s_tables =
    [
        ("moveables", compiler => CompilerStateText.Field(compiler, "_moveablesTable")),
        ("ai objects", compiler => CompilerStateText.Field(compiler, "_aiObjectsTable")),
        ("cameras", compiler => CameraTable(compiler, "Cameras")),
        ("flyby cameras", compiler => CameraTable(compiler, "FlybyCameras")),
        ("sinks", compiler => CameraTable(compiler, "Sinks"))
    ];

    [TestMethod]
    public void TheObjectTablesOfEveryClassicVersionAreWhatTheGoldenSays()
    {
        var text = new StringBuilder();

        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>().Where(version => version != TRVersion.Game.TombEngine))
        {
            text.AppendLine("== " + version + " ==");
            text.Append(Compile(version, ["_cameras", "_flyByCameras", "_soundSources"]));
            text.AppendLine();
        }

        Golden.Verify(s_goldenFolder, "ObjectTables.classic", text.ToString());
    }

    [TestMethod]
    public void TheObjectTablesOfTombEngineAreWhatTheGoldenSays()
        => Golden.Verify(s_goldenFolder, "ObjectTables.tombengine", Compile(TRVersion.Game.TombEngine, ["_cameras", "_sinks", "_flyByCameras", "_soundSources"]));

    private static string Compile(TRVersion.Game version, string[] lists)
    {
        Level level = CompileLevels.Build(Shape, version);
        CompiledLevel compiled = CompiledLevel.Compile(level, compiler => Describe(compiler, lists), game => CompileLevels.AddSound(level, game));
        var text = new StringBuilder();

        text.AppendLine("warnings: " + Invariant.I(compiled.Warnings.Count));

        foreach (string warning in compiled.Warnings)
            text.AppendLine("  " + warning);

        text.Append(compiled.State);
        return text.ToString();
    }

    private static string Describe(LevelCompiler compiler, string[] lists)
    {
        var text = new StringBuilder();

        foreach ((string title, Func<LevelCompiler, object?> read) in s_tables)
        {
            var table = (IDictionary?)read(compiler);
            int count = table?.Count ?? 0;

            text.AppendLine(title + " table: " + Invariant.I(count));

            if (table is null)
                continue;

            foreach (DictionaryEntry entry in table)
                text.AppendLine("  " + Label((PositionBasedObjectInstance)entry.Key) + " -> " + Invariant.I((int)(entry.Value ?? -1)));
        }

        foreach (string field in lists)
        {
            IReadOnlyList<object?> entries = CompilerStateText.Entries(CompilerStateText.RequiredField(compiler, field));

            text.AppendLine(field.TrimStart('_') + ": " + Invariant.I(entries.Count));

            foreach (object? entry in entries)
                text.AppendLine("  " + CompilerStateText.Line(entry));
        }

        var floorData = (IList)CompilerStateText.RequiredField(compiler, "_floorData");

        text.AppendLine("floor data: " + Invariant.I(floorData.Count));

        for (int start = 0; start < floorData.Count; start += 16)
        {
            IEnumerable<string> words = floorData.Cast<ushort>().Skip(start).Take(16).Select(word => word.ToString("X4"));
            text.AppendLine("  " + string.Join(" ", words));
        }

        return text.ToString();
    }

    private static object? CameraTable(LevelCompiler compiler, string name)
        => CompilerStateText.Property(CompilerStateText.RequiredField(compiler, "_cameraTables"), name);

    private static string Label(PositionBasedObjectInstance instance)
        => instance.GetType().Name + " in " + instance.Room.Name + " at " + Invariant.V(instance.Position, 0);

    // A hall with Lara, a moveable missing from the wad, an AI object (where the game version has one), the cameras and the triggers; a gallery beside it
    // with the second moveable of the wad; and a vault apart from both, with a flip room. Cameras, flyby cameras, sinks and sound sources are spread over
    // the rooms so their numbers depend on the order of the rooms.
    private static void Shape(LevelBuilder builder)
    {
        RoomBuilder hall = builder.AddRoom("Hall", 10, 8);
        RoomBuilder gallery = builder.AddRoom("Gallery", 8, 8, new VectorInt3(8, 0, 0));
        RoomBuilder vault = builder.AddRoom("Vault", 6, 6, new VectorInt3(20, 0, 0));
        RoomBuilder flipped = builder.AddFlipRoom(vault.Room, 1);
        TRVersion.Game version = builder.Level.Settings.GameVersion;

        hall.Portal(new RectangleInt2(9, 1, 9, 6), PortalDirection.WallPositiveX, gallery.Room);

        // Moveables: Lara, the second moveable of the wad, one whose wad object does not exist and, where the game version has one, an AI object.
        hall.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(1, 1), RotationY = 90.0f });
        MoveableInstance guard = gallery.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = Center(3, 3) });
        MoveableInstance missing = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(MissingMoveableId), Position = Center(8, 6) });
        MoveableInstance? ai = null;

        if (AiObjectId(version) is uint aiId)
        {
            builder.Level.Settings.Wads.Add(InMemoryWad.Create(AiWad(aiId)));
            ai = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(aiId), Position = Center(7, 6), Ocb = 2 });
        }

        // Statics: one that gets a script id when a trigger names it, one with a script id of its own.
        StaticInstance plain = hall.Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Center(1, 6) });
        StaticInstance scripted = gallery.Add(new StaticInstance { WadObjectId = new WadStaticId(1), Position = Center(5, 5) });

        scripted.AllocateNewScriptId();

        // Cameras of every mode, two of them gliding out, in three rooms; sinks in the hall and the vault.
        CameraInstance plainCamera = hall.Add(new CameraInstance { Position = Center(4, 1) + Up(3), GlideOut = true, MoveTimer = 2 });
        CameraInstance lockedCamera = gallery.Add(new CameraInstance { Position = Center(2, 6) + Up(2), CameraMode = CameraInstanceMode.Locked, GlideOut = true, MoveTimer = 7 });
        CameraInstance sniperCamera = vault.Add(new CameraInstance { Position = Center(2, 2) + Up(2), CameraMode = CameraInstanceMode.Sniper, MoveTimer = 3 });

        hall.Add(new SinkInstance { Position = Center(6, 3) + Up(1), Strength = 2 });
        SinkInstance vaultSink = vault.Add(new SinkInstance { Position = Center(3, 4) + Up(1), Strength = 5 });

        // Flyby cameras of three sequences, out of order over two rooms, with one camera number twice in a sequence.
        hall.Add(new FlybyCameraInstance { Position = Center(2, 3) + Up(2), Sequence = 1, Number = 1, Roll = 30.0f, Fov = 60.0f, Speed = 3.0f, Timer = 4, Flags = 0x0400 });
        hall.Add(new FlybyCameraInstance { Position = Center(3, 3) + Up(2), Sequence = 1, Number = 0, RotationY = 135.0f, RotationX = -20.0f });
        hall.Add(new FlybyCameraInstance { Position = Center(4, 3) + Up(1), Sequence = 0, Number = 0, RotationY = 270.0f, Speed = 0.5f });
        gallery.Add(new FlybyCameraInstance { Position = Center(2, 2) + Up(2), Sequence = 1, Number = 1, Roll = -45.0f });
        FlybyCameraInstance lastFlyby = gallery.Add(new FlybyCameraInstance
        {
            Position = Center(4, 2) + Up(3), Sequence = 2, Number = 0, RotationX = 10.0f, Fov = 45.0f,
            DofMode = DofMode.Front, DofDistance = 2.5f, DofRange = 1.25f, DofStrength = 0.75f
        });

        // Sound sources of every play mode in the hall, one with no sound and one whose sound is not in the catalog; and in the vault and its flip room.
        hall.Add(new SoundSourceInstance { Position = Center(2, 5) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.Automatic });
        hall.Add(new SoundSourceInstance { Position = Center(3, 5) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.Always });
        hall.Add(new SoundSourceInstance { Position = Center(4, 5) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.OnlyInBaseRoom });
        hall.Add(new SoundSourceInstance { Position = Center(5, 5) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.OnlyInAlternateRoom });
        hall.Add(new SoundSourceInstance { Position = Center(6, 5) + Up(1) });
        hall.Add(new SoundSourceInstance { Position = Center(7, 5) + Up(1), SoundId = MissingSoundId });
        vault.Add(new SoundSourceInstance { Position = Center(1, 1) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.Automatic });
        flipped.Add(new SoundSourceInstance { Position = Center(2, 1) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.Automatic });
        flipped.Add(new SoundSourceInstance { Position = Center(3, 1) + Up(1), SoundId = CompileLevels.SoundId, PlayMode = SoundSourcePlayMode.OnlyInAlternateRoom });

        // Triggers, one sector each, that name every kind of parameter the compilers number.
        int sector = 0;

        void Trigger(TriggerTargetType type, ITriggerParameter target, ITriggerParameter? timer = null, bool oneShot = false)
        {
            int x = 1 + sector % 8;
            int z = 1 + sector / 8;

            sector++;
            hall.Add(new TriggerInstance(new RectangleInt2(x, z, x, z))
            {
                TriggerType = TriggerType.Trigger,
                TargetType = type,
                Target = target,
                Timer = timer ?? new TriggerParameterUshort(0),
                OneShot = oneShot
            });
        }

        Trigger(TriggerTargetType.Object, guard);
        Trigger(TriggerTargetType.Object, missing);

        if (ai is not null)
            Trigger(TriggerTargetType.Object, ai);

        Trigger(TriggerTargetType.Camera, plainCamera, new TriggerParameterUshort(1));
        Trigger(TriggerTargetType.Camera, lockedCamera, new TriggerParameterUshort(5), oneShot: true);
        Trigger(TriggerTargetType.Camera, sniperCamera, new TriggerParameterUshort(2));
        Trigger(TriggerTargetType.Sink, vaultSink);
        Trigger(TriggerTargetType.FlyByCamera, lastFlyby);

        // The extended trigger set names statics and rooms in the timer of flip effects; the other game versions drop such triggers as invalid.
        if (builder.Level.IsNG)
        {
            Trigger(TriggerTargetType.FlipEffect, new TriggerParameterUshort(StaticTimerEffect), plain);
            Trigger(TriggerTargetType.FlipEffect, new TriggerParameterUshort(StaticTimerEffect), scripted);
            Trigger(TriggerTargetType.FlipEffect, new TriggerParameterUshort(RoomTimerEffect), vault.Room);
        }
    }

    // The first moveable that the catalog of a game version marks as an AI object, or none.
    private static uint? AiObjectId(TRVersion.Game version)
    {
        for (uint id = 0; id < 2048; id++)
        {
            if (TrCatalog.IsMoveableAI(version, id))
                return id;
        }

        return null;
    }

    // A wad that holds only the AI object, with a plain mesh.
    private static Wad2 AiWad(uint id)
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Moveables.Add(new WadMoveableId(id), WadFixture.SimpleMoveable(id, WadFixture.CheckerTexture(32, 32), WadFixture.StripeTexture(64, 32)));
        return wad;
    }

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);

    private static Vector3 Up(int clicks)
        => new(0.0f, clicks * Click, 0.0f);
}
