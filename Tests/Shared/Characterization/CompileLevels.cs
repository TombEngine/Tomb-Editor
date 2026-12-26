using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TestSupport;

/// <summary>
/// Small levels built in code for the golden tests of the compiled level files: the floor and portal levels of <see cref="PathfindingLevels"/> (steps,
/// slopes, diagonal splits, walls, water, monkey swings, wall and floor portals, flip rooms, ghost blocks) and six levels of their own for ceilings,
/// room shading, objects with triggers, imported geometry, diagonal steps with detached step halves, and portals of every shape. Every face is textured and every level gets a wad with Lara, so the compilers write
/// rooms, meshes and animations as they do for a real level.
/// </summary>
/// <remarks>
/// The texture lives in memory (no file), the wad is built in code by <see cref="WadFixture"/>, and the animated texture set animates frames but does not
/// rotate UVs: the classic compilers resample UV rotations through GDI+. Heights are world units relative to the room (256 is one click); room positions are sectors on X and
/// Z and world units on Y.
/// </remarks>
public static class CompileLevels
{
    private const int Click = Level.FullClickHeight;

    // The path that the texture of the levels pretends to have. No file is read from it; the TombEngine compiler names its material after it.
    private const string TexturePath = "textures/compile.png";

    /// <summary>The id of the second moveable of the wad, beside Lara.</summary>
    public const uint SecondMoveableId = 35;

    /// <summary>The id of the sound that <see cref="AddSound"/> puts into the sound catalog of a level.</summary>
    public const int SoundId = 5;

    // The pathfinding levels whose floors, walls and portals the floor data, the collision and the room geometry of the compilers read.
    private static readonly string[] s_pathfindingLevels =
        ["Steps", "Slopes", "DiagonalSplits", "Walls", "Water", "MonkeySwings", "WallPortals", "FloorPortals", "FlipRooms", "GhostBlocks", "DiagonalGhostBlocks"];

    private static readonly Dictionary<string, Action<LevelBuilder>> s_levels = new(StringComparer.Ordinal)
    {
        ["Ceilings"] = Ceilings,
        ["Shading"] = Shading,
        ["Objects"] = Objects,
        ["ImportedGeometry"] = ImportedModels,
        ["DetachedHalves"] = DetachedHalves,
        ["CrossingHalves"] = CrossingHalves,
        ["Portals"] = Portals,
        ["Effects"] = RoomLevels.Effects,
        ["Lights"] = RoomLevels.Lights,
        ["Edges"] = RoomLevels.Edges
    };

    /// <summary>Gets the names of the levels, in a fixed order.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. s_pathfindingLevels, .. s_levels.Keys];

    /// <summary>Builds one of the levels for a game version, with the texture on every face, the wad and Lara.</summary>
    /// <param name="name">The name of the level, one of <see cref="Names"/>.</param>
    /// <param name="version">The game version of the level.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no level of that name.</exception>
    public static Level Build(string name, TRVersion.Game version)
    {
        if (s_levels.TryGetValue(name, out Action<LevelBuilder>? shape))
            return Build(shape, version);

        if (!s_pathfindingLevels.Contains(name, StringComparer.Ordinal))
            throw new ArgumentOutOfRangeException(nameof(name), name, "There is no compile level of that name.");

        return Dress(PathfindingLevels.Build(name, version));
    }

    /// <summary>
    /// Builds a level of a test's own shape for a game version the way the named levels are built: with the texture on every face, the wad and Lara (on
    /// the first room, unless the shape places her).
    /// </summary>
    /// <param name="shape">Adds the rooms and objects of the level.</param>
    /// <param name="version">The game version of the level.</param>
    public static Level Build(Action<LevelBuilder> shape, TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        shape(builder);
        return Dress(builder.Build());
    }

    // Gives a built level the texture, the animated set, the wad and Lara, and loads the catalog of the extended trigger set, as the editors do at
    // start-up: the compilers check triggers against it.
    private static Level Dress(Level level)
    {
        NgCatalogLoader.EnsureLoaded();

        var texture = new InMemoryTexture(level.Settings, TexturePath);

        level.Settings.Textures.Add(texture);
        level.Settings.AnimatedTextureSets.Add(AnimatedSet(texture));
        level.Settings.Wads.Add(InMemoryWad.Create(CreateWad()));

        foreach (Room room in level.ExistingRooms)
            TextureFaces(room, texture);

        if (!level.ExistingRooms.SelectMany(room => room.Objects).OfType<MoveableInstance>().Any(item => item.WadObjectId == WadMoveableId.Lara))
            AddLara(level.ExistingRooms.First());

        return level;
    }

    // The wad of the levels: Lara with four bones, a skin, three animations, state changes and commands; a second moveable; two statics; and a sprite
    // sequence of two sprites. The ids are the same for every game version; the compilers write them as they are.
    private static Wad2 CreateWad()
    {
        WadTexture first = WadFixture.GradientTexture(64, 64);
        WadTexture second = WadFixture.CheckerTexture(32, 32);
        WadTexture third = WadFixture.StripeTexture(128, 32);

        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Moveables.Add(WadMoveableId.Lara, WadFixture.RichMoveable(WadMoveableId.Lara.TypeId, first, second));
        wad.Moveables.Add(new WadMoveableId(SecondMoveableId), WadFixture.SimpleMoveable(SecondMoveableId, second, third));
        wad.Statics.Add(new WadStaticId(0), WadFixture.Static(0, first, WadMeshLightingType.VertexColors));
        wad.Statics.Add(new WadStaticId(1), WadFixture.Static(1, third, WadMeshLightingType.Normals));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(WadFixture.SpriteSequenceId));
        sequence.Sprites.Add(WadFixture.Sprite(16, 16, 1));
        sequence.Sprites.Add(WadFixture.Sprite(32, 16, 2));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        return wad;
    }

    /// <summary>
    /// Puts what a level needs from the game folder there before it is compiled: for the objects level, the sound of its sound source
    /// (<see cref="AddSound"/>). The other levels need nothing.
    /// </summary>
    /// <param name="name">The name of the level, one of <see cref="Names"/>.</param>
    /// <param name="level">The level, built by <see cref="Build(string, TRVersion.Game)"/>.</param>
    /// <param name="gameFolder">The game folder that the level is compiled into.</param>
    public static void FillGameFolder(string name, Level level, string gameFolder)
    {
        if (name == "Objects")
            AddSound(level, gameFolder);
    }

    /// <summary>
    /// Puts a sound catalog with the sound <see cref="SoundId"/> and its sample (a short tone in the sample format of the game version) into the game
    /// folder and selects it in the level settings. TR5 levels get no sound: their samples are compressed through the Windows audio codecs.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="gameFolder">The game folder that the level is compiled into.</param>
    /// <param name="alsoForTr5">Whether a TR5 level gets the sound too, for a test that does not write its samples.</param>
    public static void AddSound(Level level, string gameFolder, bool alsoForTr5 = false)
    {
        TRVersion.Game version = level.Settings.GameVersion;

        if (version == TRVersion.Game.TR5 && !alsoForTr5)
            return;

        string samples = Path.Combine(gameFolder, "Sound", "Samples");
        string catalog = Path.Combine(gameFolder, "Sound", "compile.xml");
        var sound = new WadSoundInfo(SoundId)
        {
            Name = "COMPILE_TONE",
            Volume = 80,
            RangeInSectors = 10,
            Chance = 90,
            PitchFactor = 4,
            RandomizePitch = true,
            LoopBehaviour = WadSoundLoopBehaviour.OneShotRewound,
            Indexed = true,
            Samples = [new WadSample("compile_tone.wav")]
        };

        Directory.CreateDirectory(samples);
        File.WriteAllBytes(Path.Combine(samples, "compile_tone.wav"), Tone(TrCatalog.GetLimit(version, Limit.SoundSampleRate), TrCatalog.GetLimit(version, Limit.SoundBitsPerSample)));
        WadSounds.SaveToXml(catalog, new WadSounds([sound]));

        level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, catalog));
        level.Settings.SelectedSounds.Add(SoundId);
    }

    // A mono PCM wave file of a quarter second of a sawtooth tone, in the sample rate and bits of a game version, so the compilers take it as it is.
    private static byte[] Tone(int sampleRate, int bits)
    {
        int count = sampleRate / 4;
        int bytesPerSample = bits / 8;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF"u8);
        writer.Write(36 + count * bytesPerSample);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * bytesPerSample);
        writer.Write((short)bytesPerSample);
        writer.Write((short)bits);
        writer.Write("data"u8);
        writer.Write(count * bytesPerSample);

        for (int i = 0; i < count; i++)
        {
            int ramp = i % 64 * 4 - 128;

            if (bytesPerSample == 1)
                writer.Write((byte)(ramp + 128));
            else
                writer.Write((short)(ramp * 64));
        }

        writer.Flush();
        return stream.ToArray();
    }

    // A room whose ceiling has slopes rising toward each direction, steps, raised and lowered corners with diagonal splits, ceiling splits, and sectors
    // where the floor and the ceiling are both shaped; and a room above it joined by a ceiling portal.
    private static void Ceilings(LevelBuilder builder)
    {
        const int High = 12 * Click;
        RoomBuilder vault = builder.AddRoom("Vault", 14, 12, ceiling: High);
        RoomBuilder loft = builder.AddRoom("Loft", 6, 6, new VectorInt3(8, High, 6));

        Direction[] directions = [Direction.PositiveX, Direction.NegativeX, Direction.PositiveZ, Direction.NegativeZ];

        for (int d = 0; d < directions.Length; d++)
        {
            int column = 1 + 3 * d;

            vault.CeilingSlope(new RectangleInt2(column, 1, column + 1, 2), directions[d], (d + 1) * Click, High - 6 * Click)
                .CeilingSteps(new RectangleInt2(column, 3, column + 1, 4), directions[d], Click, High - 5 * Click);
        }

        foreach ((DiagonalSplit split, int x) in new[] { (DiagonalSplit.XnZp, 1), (DiagonalSplit.XpZp, 3), (DiagonalSplit.XpZn, 5), (DiagonalSplit.XnZn, 7) })
        {
            int Corner(DiagonalSplit corner) => corner == split ? High - 2 * Click : High;

            vault.CeilingCorners(x, 6, Corner(DiagonalSplit.XnZp), Corner(DiagonalSplit.XpZp), Corner(DiagonalSplit.XpZn), Corner(DiagonalSplit.XnZn), split)
                .CeilingCorners(x, 8, Corner(DiagonalSplit.XnZp), Corner(DiagonalSplit.XpZp), Corner(DiagonalSplit.XpZn), Corner(DiagonalSplit.XnZn), split, splitToggled: true);
        }

        vault.CeilingCorners(1, 10, High, High - 2 * Click, High, High - 2 * Click)
            .CeilingCorners(3, 10, High - Click, High - 3 * Click, High - 2 * Click, High)
            .CeilingSplit(5, 10, new SectorSplit(High - 2 * Click))
            .FloorCorners(7, 10, Click, 0, 0, 2 * Click, DiagonalSplit.XpZn)
            .CeilingCorners(7, 10, High, High - 2 * Click, High - 2 * Click, High, DiagonalSplit.XnZp)
            .FloorSlope(new RectangleInt2(9, 10, 9, 10), Direction.PositiveX, 2 * Click)
            .CeilingSlope(new RectangleInt2(9, 10, 9, 10), Direction.NegativeZ, 2 * Click, High - 4 * Click);

        vault.Portal(new RectangleInt2(10, 7, 11, 9), PortalDirection.Ceiling, loft.Room);
    }

    // Two rooms of other ambient light joined by a wall portal, lit by a point, a spot, a sun, a shadow and an effect light; a water room under a
    // floor portal of the first one; and a room with a glowing, moving light effect.
    private static void Shading(LevelBuilder builder)
    {
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8);
        RoomBuilder side = builder.AddRoom("Side", 8, 8, new VectorInt3(6, 0, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(1, -4 * Click, 1));
        RoomBuilder glow = builder.AddRoom("Glow", 5, 5, new VectorInt3(20, 0, 0));

        hall.Room.Properties.AmbientLight = new Vector3(0.2f, 0.25f, 0.4f);
        side.Room.Properties.AmbientLight = new Vector3(0.6f, 0.4f, 0.2f);
        pool.Room.Properties.Type = RoomType.Water;
        pool.Room.Properties.AmbientLight = new Vector3(0.1f, 0.3f, 0.5f);
        glow.Room.Properties.LightEffect = RoomLightEffect.GlowAndMovement;
        glow.Room.Properties.LightEffectStrength = 2;
        glow.Room.Properties.FlagOutside = true;

        hall.FloorSlope(new RectangleInt2(5, 5, 6, 6), Direction.PositiveZ, Click);
        hall.Portal(new RectangleInt2(7, 1, 7, 6), PortalDirection.WallPositiveX, side.Room);
        hall.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, pool.Room);

        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(3.5f * 1024.0f, 2.0f * Click, 3.5f * 1024.0f), Color = new Vector3(1.0f, 0.8f, 0.6f), Intensity = 0.9f, InnerRange = 1.0f, OuterRange = 4.0f });
        hall.Add(new LightInstance(LightType.Shadow) { Position = new Vector3(1.5f * 1024.0f, Click, 5.5f * 1024.0f), InnerRange = 0.5f, OuterRange = 2.0f });
        side.Add(new LightInstance(LightType.Spot) { Position = new Vector3(4.5f * 1024.0f, 3.0f * Click, 4.5f * 1024.0f), RotationX = -60.0f, RotationY = 45.0f, Color = new Vector3(0.4f, 0.6f, 1.0f), Intensity = 0.7f });
        side.Add(new LightInstance(LightType.Sun) { Position = new Vector3(2.5f * 1024.0f, 3.0f * Click, 2.5f * 1024.0f), RotationX = -45.0f, RotationY = 120.0f, Intensity = 0.4f });
        side.Add(new LightInstance(LightType.Effect) { Position = new Vector3(5.5f * 1024.0f, Click, 1.5f * 1024.0f), Color = new Vector3(1.0f, 0.2f, 0.2f) });
        pool.Add(new LightInstance(LightType.Point) { Position = new Vector3(3.0f * 1024.0f, 2.0f * Click, 3.0f * 1024.0f), Color = new Vector3(0.2f, 0.9f, 0.9f), OuterRange = 3.0f });
    }

    // Lara and the other objects of the wad, a camera, a sink, two flyby cameras, a sound source and triggers of several kinds: they all go into the
    // item and camera tables and the trigger lists of the floor data.
    private static void Objects(LevelBuilder builder)
    {
        RoomBuilder start = builder.AddRoom("Start", 10, 8);
        RoomBuilder annex = builder.AddRoom("Annex", 6, 8, new VectorInt3(8, 0, 0));

        start.FloorSteps(new RectangleInt2(6, 5, 7, 6), Direction.PositiveX, Click);
        start.Portal(new RectangleInt2(9, 1, 9, 6), PortalDirection.WallPositiveX, annex.Room);

        start.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(2, 2), RotationY = 90.0f });
        MoveableInstance guard = start.Add(new MoveableInstance { WadObjectId = new WadMoveableId(SecondMoveableId), Position = Center(4, 5), RotationY = 180.0f, Ocb = 3, CodeBits = 0x15 });
        MoveableInstance far = annex.Add(new MoveableInstance { WadObjectId = new WadMoveableId(SecondMoveableId), Position = Center(3, 3), Invisible = true });

        start.Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Center(1, 6), RotationY = 270.0f });
        annex.Add(new StaticInstance { WadObjectId = new WadStaticId(1), Position = Center(4, 6), RotationY = 45.0f, Color = new Vector3(0.6f, 0.7f, 0.8f) });

        CameraInstance camera = start.Add(new CameraInstance { Position = Center(7, 2) + new Vector3(0.0f, 3.0f * Click, 0.0f), CameraMode = CameraInstanceMode.Locked, MoveTimer = 4 });
        SinkInstance sink = annex.Add(new SinkInstance { Position = Center(2, 5) + new Vector3(0.0f, Click, 0.0f), Strength = 3 });

        start.Add(new FlybyCameraInstance { Position = Center(2, 4) + new Vector3(0.0f, 2.0f * Click, 0.0f), Sequence = 0, Number = 0, Timer = 8, Speed = 2.0f });
        start.Add(new FlybyCameraInstance { Position = Center(6, 4) + new Vector3(0.0f, 2.0f * Click, 0.0f), Sequence = 0, Number = 1, RotationY = 90.0f });
        start.Add(new SoundSourceInstance { Position = Center(5, 2) + new Vector3(0.0f, Click, 0.0f), SoundId = SoundId, PlayMode = SoundSourcePlayMode.Always });

        start.Add(new TriggerInstance(new RectangleInt2(3, 1, 4, 2)) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.Object, Target = guard, Timer = new TriggerParameterUshort(0) });
        start.Add(new TriggerInstance(new RectangleInt2(3, 1, 3, 1)) { TriggerType = TriggerType.Pad, TargetType = TriggerTargetType.Camera, Target = camera, Timer = new TriggerParameterUshort(2) });
        start.Add(new TriggerInstance(new RectangleInt2(6, 1, 6, 1)) { TriggerType = TriggerType.Switch, TargetType = TriggerTargetType.Object, Target = far, Timer = new TriggerParameterUshort(5), OneShot = true, CodeBits = 0x1F });
        start.Add(new TriggerInstance(new RectangleInt2(6, 1, 6, 1)) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.Object, Target = guard, Timer = new TriggerParameterUshort(0) });
        start.Add(new TriggerInstance(new RectangleInt2(6, 5, 7, 6)) { TriggerType = TriggerType.Heavy, TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(7), Timer = new TriggerParameterUshort(0) });
        annex.Add(new TriggerInstance(new RectangleInt2(2, 2, 3, 3)) { TriggerType = TriggerType.Antipad, TargetType = TriggerTargetType.Sink, Target = sink, Timer = new TriggerParameterUshort(0) });
        annex.Add(new TriggerInstance(new RectangleInt2(4, 1, 4, 2)) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });
        annex.Add(new TriggerInstance(new RectangleInt2(1, 5, 1, 6)) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });
    }

    // A hall with one imported model placed four times, once in each lighting model, turned, scaled, tinted and with sharp edges, lit by a light that
    // reaches imported geometry and one that does not; the same model imported a second time without mapped texture coordinates; and in a room of its
    // own a geometry whose file is missing, which has no model and is skipped. The model files are written to a temporary folder and read when the
    // level is built: the geometry keeps its meshes and textures in memory.
    private static void ImportedModels(LevelBuilder builder)
    {
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8);
        RoomBuilder store = builder.AddRoom("Store", 4, 4, new VectorInt3(10, 0, 0));
        LevelSettings settings = builder.Level.Settings;
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        ImportedGeometry mapped;
        ImportedGeometry unmapped;
        ImportedGeometry missing;

        try
        {
            string model = WriteImportedModel(folder.FullName);

            mapped = LoadImportedGeometry(settings, "Mapped", model, mappedUV: true);
            unmapped = LoadImportedGeometry(settings, "Unmapped", model, mappedUV: false);
            missing = LoadImportedGeometry(settings, "Missing", Path.Combine(folder.FullName, "missing.obj"), mappedUV: true);
        }
        finally
        {
            folder.Delete(true);
        }

        if (mapped.LoadedModel is null || unmapped.LoadedModel is null)
            throw new InvalidOperationException("The imported model of the compile level did not load: " + (mapped.LoadException ?? unmapped.LoadException));

        hall.Room.Properties.AmbientLight = new Vector3(0.3f, 0.3f, 0.35f);

        hall.Add(new ImportedGeometryInstance { Model = mapped, Position = Center(2, 2), LightingModel = ImportedGeometryLightingModel.VertexColors });
        hall.Add(new ImportedGeometryInstance { Model = mapped, Position = Center(5, 2), RotationY = 45.0f, Scale = 1.5f, SharpEdges = true });
        hall.Add(new ImportedGeometryInstance { Model = mapped, Position = Center(2, 5), RotationX = 30.0f, Roll = 90.0f, LightingModel = ImportedGeometryLightingModel.TintAsAmbient, Color = new Vector3(0.8f, 0.5f, 0.3f) });
        hall.Add(new ImportedGeometryInstance { Model = unmapped, Position = Center(5, 5), LightingModel = ImportedGeometryLightingModel.NoLighting, Color = new Vector3(0.5f, 1.0f, 0.75f) });
        store.Add(new ImportedGeometryInstance { Model = missing, Position = Center(2, 2) });

        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(4.0f * 1024.0f, 3.0f * Click, 3.0f * 1024.0f), Color = new Vector3(1.0f, 0.9f, 0.7f), Intensity = 0.8f, InnerRange = 1.0f, OuterRange = 5.0f });
        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(6.0f * 1024.0f, 2.0f * Click, 6.0f * 1024.0f), Color = new Vector3(0.2f, 0.2f, 1.0f), OuterRange = 3.0f, IsUsedForImportedGeometry = false });
    }

    // An OBJ model of a box with a stone texture and a pane of glass whose material name makes it additive and double-sided, with vertex colors on
    // the box, and its textures.
    private static string WriteImportedModel(string folder)
    {
        string path = Path.Combine(folder, "crate.obj");

        TexturePictures.ColoredTiles(64, 64, 16, seed: 23).SaveToFile(Path.Combine(folder, "stone.png"));
        TexturePictures.Patterned(32, 32, 16).SaveToFile(Path.Combine(folder, "glass.png"));

        File.WriteAllText(Path.Combine(folder, "crate.mtl"), """
            newmtl Stone
            map_Kd stone.png
            newmtl TeBlDS_Glass
            map_Kd glass.png
            """);
        File.WriteAllText(path, """
            mtllib crate.mtl
            o Box
            usemtl Stone
            v -256 0 -256 1.0 0.5 0.25
            v 256 0 -256 0.25 1.0 0.5
            v 256 0 256 0.5 0.25 1.0
            v -256 0 256 1.0 1.0 1.0
            v -256 384 -256 0.75 0.75 0.75
            v 256 384 -256 0.5 0.5 0.5
            v 256 384 256 0.25 0.25 0.25
            v -256 384 256 1.0 0.0 0.0
            vt 0 0
            vt 1 0
            vt 1 1
            vt 0 1
            vt 0.5 0.5
            f 1/1 2/2 3/3 4/4
            f 8/1 7/2 6/3 5/4
            f 1/1 5/4 6/3 2/2
            f 2/1 6/4 7/3 3/2
            f 3/1 7/4 8/3 4/2
            f 4/1 8/4 5/5 1/2
            o Pane
            usemtl TeBlDS_Glass
            v -256 384 0
            v 256 384 0
            v 256 640 0
            v -256 640 0
            f 9/1 10/2 11/3
            f 9/1 11/3 12/4
            """);

        return path;
    }

    private static ImportedGeometry LoadImportedGeometry(LevelSettings settings, string name, string path, bool mappedUV)
    {
        var geometry = new ImportedGeometry();
        ImportedGeometryInfo info = ImportedGeometryInfo.Default;

        info.Name = name;
        info.Path = path;
        info.MappedUV = mappedUV;

        settings.ImportedGeometries.Add(geometry);
        settings.ImportedGeometryUpdate(geometry, info);
        return geometry;
    }

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);

    // Diagonal steps and walls whose step halves have heights of their own, for each split, on the floor and the ceiling: a step half that keeps the same
    // step over a main half that slopes along the diagonal, a twisted step, a diagonal wall with a tilted floor and ceiling half, a step half detached at
    // the height of its apex, and a ghost block over a detached step half. Beside them, two rooms joined through a diagonal wall whose open halves are
    // tilted alike, so the portal between them follows the step halves. Heights in clicks; floors at 0, ceilings at 12.
    private static void DetachedHalves(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom("Halves", 11, 13);
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

        for (int i = 0; i < splits.Length; i++)
        {
            DiagonalSplit split = splits[i];
            int x = 2 + 2 * i;

            DetachedStep(room, x, 2, split, floor: true, main: 2, mainAtHighXEnd: 3, apex: 0, riseAtLowXEnd: -1, riseAtHighXEnd: -1);
            DetachedStep(room, x, 2, split, floor: false, main: 10, mainAtHighXEnd: 9, apex: 12, riseAtLowXEnd: 1, riseAtHighXEnd: 1);

            DetachedStep(room, x, 4, split, floor: true, main: 3, mainAtHighXEnd: 3, apex: 1, riseAtLowXEnd: -1, riseAtHighXEnd: -2);
            DetachedStep(room, x, 4, split, floor: false, main: 9, mainAtHighXEnd: 9, apex: 11, riseAtLowXEnd: 1, riseAtHighXEnd: 2);

            DetachedStep(room, x, 6, split, floor: true, main: 2, mainAtHighXEnd: 2, apex: 0, riseAtLowXEnd: -2, riseAtHighXEnd: -1);
            DetachedStep(room, x, 6, split, floor: false, main: 10, mainAtHighXEnd: 10, apex: 12, riseAtLowXEnd: 2, riseAtHighXEnd: 1);
            room.DiagonalWall(x, 6, split);

            DetachedStep(room, x, 8, split, floor: true, main: 2, mainAtHighXEnd: 3, apex: 0, riseAtLowXEnd: -2, riseAtHighXEnd: -3);

            DetachedStep(room, x, 10, split, floor: true, main: 2, mainAtHighXEnd: 3, apex: 0, riseAtLowXEnd: -1, riseAtHighXEnd: -1);
            room.GhostBlock(x, 10, new SectorSurface { XnZp = Click, XpZp = 0, XpZn = 2 * Click, XnZn = 0 }, default);
        }

        RoomBuilder upper = builder.AddRoom("Upper", 5, 5, new VectorInt3(12, 0, 0));
        RoomBuilder lower = builder.AddRoom("Lower", 5, 5, new VectorInt3(12, -4 * Click, 0), ceiling: 4 * Click);

        DetachedStep(upper, 2, 2, DiagonalSplit.XpZn, floor: true, main: 2, mainAtHighXEnd: 2, apex: 0, riseAtLowXEnd: -2, riseAtHighXEnd: -1);
        DetachedStep(lower, 2, 2, DiagonalSplit.XpZn, floor: false, main: 2, mainAtHighXEnd: 2, apex: 4, riseAtLowXEnd: 2, riseAtHighXEnd: 3);
        upper.DiagonalWall(2, 2, DiagonalSplit.XpZn);
        lower.DiagonalWall(2, 2, DiagonalSplit.XpZn);
        upper.Portal(new RectangleInt2(2, 2, 2, 2), PortalDirection.Floor, lower.Room);
    }

    // Diagonal steps whose halves cross in the middle of the sector, a column per split. The rows: a floor and a ceiling step that cross, with the step half
    // past the main half at the end of the higher X; the same at the other end; flat step halves under a main half that slopes through them; a floor step cut by
    // an extra split; and a floor step whose halves meet at one end and are past each other at the other.
    private static void CrossingHalves(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom("Crossing", 11, 13);
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

        for (int i = 0; i < splits.Length; i++)
        {
            DiagonalSplit split = splits[i];
            int x = 2 + 2 * i;

            DetachedStep(room, x, 2, split, floor: true, main: 3, mainAtHighXEnd: 2, apex: 1, riseAtLowXEnd: -2, riseAtHighXEnd: 1);
            DetachedStep(room, x, 2, split, floor: false, main: 9, mainAtHighXEnd: 10, apex: 11, riseAtLowXEnd: 2, riseAtHighXEnd: -1);

            DetachedStep(room, x, 4, split, floor: true, main: 2, mainAtHighXEnd: 3, apex: 1, riseAtLowXEnd: 2, riseAtHighXEnd: -2);
            DetachedStep(room, x, 4, split, floor: false, main: 10, mainAtHighXEnd: 9, apex: 11, riseAtLowXEnd: -2, riseAtHighXEnd: 2);

            DetachedStep(room, x, 6, split, floor: true, main: 3, mainAtHighXEnd: 0, apex: 1, riseAtLowXEnd: -2, riseAtHighXEnd: 1);
            DetachedStep(room, x, 6, split, floor: false, main: 9, mainAtHighXEnd: 12, apex: 11, riseAtLowXEnd: 2, riseAtHighXEnd: -1);

            DetachedStep(room, x, 8, split, floor: true, main: 5, mainAtHighXEnd: 2, apex: 1, riseAtLowXEnd: -4, riseAtHighXEnd: 1);
            room.FloorSplit(x, 8, new SectorSplit { XnZp = 3 * Click, XpZp = 3 * Click, XpZn = 3 * Click, XnZn = 3 * Click });

            DetachedStep(room, x, 10, split, floor: true, main: 2, mainAtHighXEnd: 2, apex: 1, riseAtLowXEnd: 0, riseAtHighXEnd: 2);
        }
    }

    // Floor and ceiling portals in every shape the compilers write a quad for, and a wall portal on each side of a room. A hall stands over three rooms:
    // an opening whose sectors lie in many planes (tilted along X, along Z and along both, flat at two heights, steep, and split in two triangles along
    // either diagonal), a ramp along X whose ceiling side is a mirror, and a ramp tilted on both axes whose floor side is a mirror. A hub has a room on
    // each side, with other floor and ceiling heights, one of them lower and one of them a mirror.
    private static void Portals(LevelBuilder builder)
    {
        const int Depth = 8;
        RoomBuilder hall = builder.AddRoom("Hall", 15, 5);

        // Each sector of the opening by its corners in clicks (negative X and positive Z first, then clockwise), and whether its split is toggled.
        (int XnZp, int XpZp, int XpZn, int XnZn, bool Toggled)[,] opening =
        {
            { (1, 2, 2, 1, false), (2, 2, 2, 2, false), (3, 1, 1, 3, false), (2, 2, 1, 1, false) },
            { (1, 1, 4, 4, false), (2, 3, 1, 0, false), (1, 1, 3, 1, false), (1, 1, 3, 1, true) },
            { (2, 2, 2, 2, false), (3, 3, 3, 3, false), (0, 6, 6, 0, false), (2, 0, 2, 0, false) }
        };

        RoomBuilder pit = builder.AddRoom("Pit", 6, 5, new VectorInt3(1, -Depth * Click, 0), ceiling: Depth * Click);

        for (int row = 0; row < opening.GetLength(0); row++)
        {
            for (int column = 0; column < opening.GetLength(1); column++)
            {
                var (xnZp, xpZp, xpZn, xnZn, toggled) = opening[row, column];

                hall.FloorCorners(2 + column, 1 + row, xnZp * Click, xpZp * Click, xpZn * Click, xnZn * Click, splitToggled: toggled);
                pit.CeilingCorners(1 + column, 1 + row, (Depth + xnZp) * Click, (Depth + xpZp) * Click, (Depth + xpZn) * Click, (Depth + xnZn) * Click,
                    splitToggled: toggled);
            }
        }

        hall.Portal(new RectangleInt2(2, 1, 5, 3), PortalDirection.Floor, pit.Room);

        RoomBuilder rampX = builder.AddRoom("RampX", 4, 4, new VectorInt3(7, -Depth * Click, 0), ceiling: Depth * Click);
        hall.FloorSlope(new RectangleInt2(8, 1, 9, 2), Direction.PositiveX, Click);
        rampX.CeilingSlope(new RectangleInt2(1, 1, 2, 2), Direction.PositiveX, Click, Depth * Click);
        hall.Portal(new RectangleInt2(8, 1, 9, 2), PortalDirection.Floor, rampX.Room);
        rampX.Room.Portals.Single(portal => portal.AdjoiningRoom == hall.Room).Effect = PortalEffectType.ClassicMirror;

        RoomBuilder rampXZ = builder.AddRoom("RampXZ", 4, 4, new VectorInt3(11, -Depth * Click, 0), ceiling: Depth * Click);

        for (int x = 0; x < 2; x++)
        {
            for (int z = 0; z < 2; z++)
            {
                int Height(int cornerX, int cornerZ) => (4 + cornerX - 2 * cornerZ) * Click;

                hall.FloorCorners(12 + x, 1 + z, Height(x, z + 1), Height(x + 1, z + 1), Height(x + 1, z), Height(x, z));
                rampXZ.CeilingCorners(1 + x, 1 + z, Depth * Click + Height(x, z + 1), Depth * Click + Height(x + 1, z + 1), Depth * Click + Height(x + 1, z),
                    Depth * Click + Height(x, z));
            }
        }

        hall.Portal(new RectangleInt2(12, 1, 13, 2), PortalDirection.Floor, rampXZ.Room).Effect = PortalEffectType.ClassicMirror;

        RoomBuilder hub = builder.AddRoom("Hub", 6, 6, new VectorInt3(6, 0, 12));
        RoomBuilder west = builder.AddRoom("West", 5, 6, new VectorInt3(3, 0, 12), ceiling: 10 * Click);
        RoomBuilder east = builder.AddRoom("East", 5, 6, new VectorInt3(10, 0, 12));
        RoomBuilder south = builder.AddRoom("South", 6, 5, new VectorInt3(6, -2 * Click, 9));
        RoomBuilder north = builder.AddRoom("North", 6, 5, new VectorInt3(6, 0, 16));

        east.Floor(new RectangleInt2(1, 1, 3, 4), Click);
        north.FloorSlope(new RectangleInt2(1, 1, 4, 3), Direction.PositiveZ, Click);
        hub.Portal(new RectangleInt2(0, 1, 0, 4), PortalDirection.WallNegativeX, west.Room);
        hub.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, east.Room).Effect = PortalEffectType.ClassicMirror;
        hub.Portal(new RectangleInt2(1, 0, 4, 0), PortalDirection.WallNegativeZ, south.Room);
        hub.Portal(new RectangleInt2(1, 5, 4, 5), PortalDirection.WallPositiveZ, north.Room);
    }

    // Sets the floor or ceiling of a sector to a diagonal step whose step half has heights of its own: the main half at one height with its corner at the
    // diagonal end of the higher X at another, the apex, and the step half raised over the main half by a rise at each end of the diagonal. In clicks.
    private static void DetachedStep(RoomBuilder room, int x, int z, DiagonalSplit split, bool floor, int main, int mainAtHighXEnd, int apex,
        int riseAtLowXEnd, int riseAtHighXEnd)
    {
        var surface = new SectorSurface { XnZp = main * Click, XpZp = main * Click, XpZn = main * Click, XnZn = main * Click, DiagonalSplit = split };
        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();

        surface.SetHeight(highXEnd, mainAtHighXEnd * Click);
        surface.SetHeight(split.GetApex(), apex * Click);
        surface.SetStepDiagonal((main + riseAtLowXEnd) * Click, (mainAtHighXEnd + riseAtHighXEnd) * Click);

        if (floor)
            room.Room.Sectors[x, z].Floor = surface;
        else
            room.Room.Sectors[x, z].Ceiling = surface;
    }

    // Lara on the first sector inside the border of a room, on its floor.
    private static void AddLara(Room room)
    {
        Sector sector = room.Sectors[1, 1];
        var lara = new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(1, 1) + new Vector3(0.0f, sector.Floor.Max, 0.0f) };

        room.AddObject(room.Level, lara);
    }

    // Gives every face of every sector of a room one of eight areas of the texture, picked from the sector and the face, so the rooms use many object
    // textures; some of them double-sided and some blended. Faces that have no geometry are skipped by the compilers.
    private static void TextureFaces(Room room, LevelTexture texture)
    {
        SectorFace[] faces = Enum.GetValues<SectorFace>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (SectorFace face in faces)
                {
                    int pick = (x * 7 + z * 3 + (int)face) % 8;
                    room.Sectors[x, z].SetFaceTexture(face, Area(texture, pick));
                }
            }
        }
    }

    // A frame animation over the first three areas of the texture, so the faces that have one of them are compiled as animated.
    private static AnimatedTextureSet AnimatedSet(LevelTexture texture)
    {
        var set = new AnimatedTextureSet { Name = "Compile", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 6.0f };

        for (int pick = 0; pick < 3; pick++)
        {
            TextureArea area = Area(texture, pick);

            set.Frames.Add(new AnimatedTextureFrame
            {
                Texture = texture,
                TexCoord0 = area.TexCoord0,
                TexCoord1 = area.TexCoord1,
                TexCoord2 = area.TexCoord2,
                TexCoord3 = area.TexCoord3,
                Repeat = pick + 1
            });
        }

        return set;
    }

    private static TextureArea Area(LevelTexture texture, int pick)
    {
        float left = pick % 4 * 64.0f;
        float top = pick / 4 * 64.0f;

        return new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(left, top),
            TexCoord1 = new Vector2(left + 64.0f, top),
            TexCoord2 = new Vector2(left + 64.0f, top + 64.0f),
            TexCoord3 = new Vector2(left, top + 64.0f),
            ParentArea = new Rectangle2(left, top, left + 64.0f, top + 64.0f),
            BlendMode = pick == 5 ? BlendMode.Additive : BlendMode.Normal,
            DoubleSided = pick == 6
        };
    }

    /// <summary>A level texture of 256 by 256 pixels that lives in memory, with footstep sounds; its path names no file.</summary>
    private sealed class InMemoryTexture : LevelTexture
    {
        public InMemoryTexture(LevelSettings settings, string path)
            : base(settings, path)
        {
            ImageC image = TexturePictures.ColoredTiles(256, 256, 64, seed: 11);

            // The TombEngine compiler keys its materials by the file name of the image.
            image.FileName = path;
            Image = image;
            LoadException = null;

            ResizeFootStepSounds(4, 4);
            SetFootStepSound(1, 0, TextureFootStep.Type.Wood);
            SetFootStepSound(2, 1, TextureFootStep.Type.Metal);
            SetFootStepSound(3, 3, TextureFootStep.Type.Water);
        }
    }
}
