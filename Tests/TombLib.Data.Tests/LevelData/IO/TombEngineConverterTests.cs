using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The conversion of a whole project to TombEngine, compared with goldens: the log, what changes in each object of each wad, and what changes in the level. The projects, their wads and the reference
/// wad are small and made in code, so the goldens do not depend on the wad that ships with the editors.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEngineConverterTests
{
    private const string ProjectName = "palace";

    // The slots of the TR4 catalog that the tests use.
    private const uint Lara = 0;
    private const uint ShotgunAnim = 3;
    private const uint LaraHolsters = 13;
    private const uint Hair = 30;
    private const uint Motorbike = 31;
    private const uint Jeep = 32;
    private const uint VehicleExtra = 33;
    private const uint Skeleton = 35;
    private const uint Guide = 37;
    private const uint GuideMip = 38;
    private const uint VonCroyMip = 40;
    private const uint Trapdoor1 = 122;
    private const uint ScalingTrapdoor = 129;
    private const uint TeethSpikes = 132;
    private const uint FireRope = 147;
    private const uint TwoBlockPlatform = 150;
    private const uint ExpandingPlatform = 153;
    private const uint SwitchType1 = 306;
    private const uint TurnSwitch = 316;
    private const uint MemcardLoadItem = 376;
    private const uint MemcardSaveItem = 377;
    private const uint Animating12 = 449;
    private const uint BinocularGraphics = 461;
    private const uint DefaultSprites = 463;
    private const uint MiscSprites = 464;
    private const uint FontSprites = 470;

    // Slots of TombEngine.
    private const uint JeepLaraAnims = 62;
    private const uint MotorbikeLaraAnims = 64;
    private const uint Stopwatch = 987;
    private const uint FireSprites = 1360;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "IO", "Goldens");

    private string _folder = string.Empty;

    [ClassInitialize]
    public static void WriteReferenceWad(TestContext context)
    {
        CatalogSetup.EnsureLoaded();
        Directory.CreateDirectory(Path.GetDirectoryName(TombEngineConverter.ReferenceWadPath) ?? string.Empty);
        Wad2Writer.SaveToFile(CreateReferenceWad(), TombEngineConverter.ReferenceWadPath);
    }

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("TombEngineConverterTests").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void AProjectWithOneWadIsConvertedAsTheGoldenSays_AlsoWhenItIsForTrng(TRVersion.Game version)
    {
        Wad2 wad = CreateMainWad();
        string result = Describe(CreateLevel(version, wad), wad);

        // TRNG runs the game of TR4 with the same objects, so nothing but the name of the engine is different.
        Golden.Verify(s_goldenFolder, "TombEngineConversion.TR4.OneWad", result.Replace($"GameVersion={version}\n", "GameVersion=TR4\n", StringComparison.Ordinal));
    }

    // The extra objects of all wads have slots of their own, and one that both wads have has the same slot in both.
    [TestMethod]
    public void AProjectWithTwoWadsIsConvertedAsTheGoldenSays()
    {
        WadTexture first = WadFixture.GradientTexture(32, 32);
        WadTexture second = WadFixture.CheckerTexture(32, 32);
        Wad2 front = CreateWad(SimpleMoveables(first, second, VehicleExtra, Skeleton, GuideMip));
        Wad2 back = CreateWad(SimpleMoveables(second, first, Guide, GuideMip, VonCroyMip, ScalingTrapdoor));

        AddSprites(front, FontSprites, 3);
        AddSprites(back, FontSprites, 4);
        AddSprites(back, MiscSprites, 5);

        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, slot: 0);

        foreach (uint slot in new[] { VehicleExtra, Skeleton, Guide, GuideMip, VonCroyMip, ScalingTrapdoor })
            hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = new Vector3(slot, 0, slot) });

        Golden.Verify(s_goldenFolder, "TombEngineConversion.TR4.TwoWads", Describe(builder.Build(), front, back));
    }

    // The load and save items need the stopwatch of the reference wad, also when a vehicle has taken its own objects from there before.
    [TestMethod]
    public void WhatExtensionsKeepGoesAlongWithTheLevelAndItsWads()
    {
        Wad2 wad = CreateMainWad();
        Level level = CreateLevel(TRVersion.Game.TR4, wad);
        string wadPath = Path.Combine(_folder, "wad0.wad2");

        wad.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.credits", "Credits", 2, new byte[] { 1, 2 }));
        level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Room Notes", 1, new byte[] { 3 }));

        Wad2Writer.SaveToFile(wad, wadPath);
        level.Settings.Wads.Add(new ReferencedWad(level.Settings, wadPath));

        Level converted = Load(TombEngineConverter.Start(Save(level), new CollectingProgressReporter(), CancellationToken.None));

        CollectionAssert.AreEqual(new byte[] { 3 }, converted.ExtensionParts.Find("sample.notes")?.Content.ToArray());
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, converted.Settings.Wads[0].Wad.ExtensionParts.Find("sample.credits")?.Content.ToArray());
    }

    [TestMethod]
    public void AProjectWithVehiclesIsConvertedAsTheGoldenSays()
    {
        WadTexture texture = WadFixture.GradientTexture(32, 32);
        Wad2 wad = CreateWad(SimpleMoveables(texture, texture, Motorbike, Jeep, MemcardLoadItem, MemcardSaveItem));
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, slot: 0);

        hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(Motorbike) });
        hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(Jeep) });

        Golden.Verify(s_goldenFolder, "TombEngineConversion.TR4.Vehicles", Describe(builder.Build(), wad));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, "Only TR4, TRNG and TRNG Community Edition projects can be converted to TEN at this time.")]
    [DataRow(TRVersion.Game.TombEngine, "You are trying to convert a project which is already TEN project.")]
    public void AProjectOfAnotherGameIsRefused(TRVersion.Game version, string expected)
    {
        var builder = new LevelBuilder(version);
        builder.AddRoom("Hall", 6, 6, slot: 0);

        string source = Save(builder.Build());
        var progress = new CollectingProgressReporter();

        Assert.ThrowsException<Exception>(() => TombEngineConverter.Start(source, progress, CancellationToken.None));
        CollectionAssert.AreEqual(new[] { expected }, progress.Warnings);
        Assert.AreEqual(1, Directory.GetFiles(_folder).Length, "Nothing is written.");
    }

    /// <summary>
    /// The objects of all old games, which WadTool converts one by one: a small and a large object in each slot that TombEngine has a slot for. Only those that the conversion changes are listed, with what
    /// it says and a checksum of the result.
    /// </summary>
    [TestMethod]
    public void TheObjectsOfAllOldGamesAreConvertedAsTheGoldenSays()
    {
        WadTexture texture = WadFixture.GradientTexture(32, 32);
        Wad2 reference = CreateReferenceWad();
        var text = new StringBuilder();

        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5 })
        {
            foreach (uint slot in TrCatalog.GetAllMoveables(version).Keys)
            {
                AppendConversion(text, version, "small", WadFixture.SimpleMoveable(slot, texture, texture), reference);
                AppendConversion(text, version, "large", BonesOnly(slot, 16, 9, texture), reference);
            }
        }

        Golden.Verify(s_goldenFolder, "TombEngineConversion.Moveables", text.ToString());
    }

    private static void AppendConversion(StringBuilder text, TRVersion.Game version, string size, WadMoveable moveable, Wad2 reference)
    {
        // Two single frames, as a switch has them, and a box that is no power of two.
        moveable.Animations.Add(WadFixture.Animation("First", 1, 0, 1, moveable.Bones.Count, 0, 0));
        moveable.Animations.Add(WadFixture.Animation("Second", 1, 1, 1, moveable.Bones.Count, 0, 0));
        moveable.Animations[1].StateChanges.Add(new WadStateChange { StateId = 1 });

        string before = Dump(moveable);
        var progress = new CollectingProgressReporter();

        Assert.AreSame(moveable, moveable.ConvertMoveable(version, reference, progress), "The object itself is changed.");

        string after = Dump(moveable);

        if (progress.Log.Count > 0 || before != after)
            text.Append($"{version} {TrCatalog.GetMoveableName(version, moveable.Id.TypeId)}, {size}: {TextChecksum.OfLines(after.Split('\n'))} {string.Join("; ", progress.Log.Select(static line => line.Trim()))}\n");

        static string Dump(WadMoveable moveable)
        {
            var wad = new Wad2();
            wad.Moveables.Add(moveable.Id, moveable);

            return Golden.Normalize(WadTextDump.Dump(wad));
        }
    }

    /// <summary>The objects that a rule of the conversion changes, extra objects, an animated object with sounds, two statics and three sprite sequences.</summary>
    private static Wad2 CreateMainWad()
    {
        WadTexture first = WadFixture.GradientTexture(32, 32);
        WadTexture second = WadFixture.CheckerTexture(32, 32);

        Wad2 wad = CreateWad(SimpleMoveables(first, second,
            Lara, VehicleExtra, GuideMip, Trapdoor1, FireRope, TwoBlockPlatform, ExpandingPlatform, SwitchType1, TurnSwitch, MemcardLoadItem, MemcardSaveItem, Animating12, BinocularGraphics));

        foreach (WadMoveable moveable in new[]
        {
            BonesOnly(ShotgunAnim, 15, 5, first),
            BonesOnly(LaraHolsters, 9, 5, second),
            BonesOnly(Hair, 3, 8, first),
            WadFixture.RichMoveable(Skeleton, first, second),
            WadFixture.BareMoveable(TeethSpikes, second)
        })
            wad.Moveables.Add(moveable.Id, moveable);

        // A switch whose states are exchanged, which the conversion puts right.
        WadMoveable flipped = wad.Moveables[new WadMoveableId(SwitchType1)];
        flipped.Animations.Clear();
        flipped.Animations.Add(WadFixture.Animation("Down", 1, 0, 1, 2, 0, 0));
        flipped.Animations.Add(WadFixture.Animation("Up", 1, 1, 1, 2, 1, 0));
        flipped.Animations.Add(WadFixture.Animation("Pull", 1, 1, 4, 2, 1, 0));
        flipped.Animations[0].StateChanges.Add(new WadStateChange { StateId = 1, Dispatches = { new WadAnimDispatch(0, 1, 2, 0) } });
        flipped.Animations[1].StateChanges.Add(new WadStateChange { StateId = 0, Dispatches = { new WadAnimDispatch(0, 1, 0, 0) } });

        // The condition of an old wad is in the upper bits of the number, and a sound that the catalog does not know keeps its number.
        List<WadAnimCommand> commands = wad.Moveables[new WadMoveableId(Skeleton)].Animations[2].AnimCommands;
        commands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 0, Parameter2 = 0x4000 | 12 });
        commands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 1, Parameter2 = 400 });

        wad.Statics.Add(new WadStaticId(5), WadFixture.Static(5, first, WadMeshLightingType.VertexColors));
        wad.Statics.Add(new WadStaticId(6), WadFixture.Static(6, second, WadMeshLightingType.Normals));

        AddSprites(wad, DefaultSprites, 1);
        AddSprites(wad, MiscSprites, 2);
        AddSprites(wad, FontSprites, 3);

        return wad;
    }

    private static Wad2 CreateReferenceWad()
    {
        WadTexture texture = WadFixture.StripeTexture(32, 32);
        Wad2 wad = CreateWad(SimpleMoveables(texture, texture, JeepLaraAnims, MotorbikeLaraAnims, Stopwatch));
        WadMoveable lara = BonesOnly(Lara, 15, 7, texture);

        wad.GameVersion = TRVersion.Game.TombEngine;
        wad.Moveables.Add(lara.Id, lara);
        AddSprites(wad, 1354, 11);
        AddSprites(wad, 1355, 12);
        AddSprites(wad, FireSprites, 13);

        return wad;
    }

    private static Wad2 CreateWad(IEnumerable<WadMoveable> moveables)
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        foreach (WadMoveable moveable in moveables)
            wad.Moveables.Add(moveable.Id, moveable);

        return wad;
    }

    private static IEnumerable<WadMoveable> SimpleMoveables(WadTexture first, WadTexture second, params uint[] slots)
        => slots.Select(slot => WadFixture.SimpleMoveable(slot, first, second));

    /// <summary>A moveable in the size of one that has a rule for certain bones or vertices.</summary>
    private static WadMoveable BonesOnly(uint slot, int boneCount, int vertexCount, WadTexture texture)
    {
        var moveable = new WadMoveable(new WadMoveableId(slot));

        for (int i = 0; i < boneCount; i++)
        {
            moveable.Bones.Add(new WadBone
            {
                Name = "Bone" + i,
                OpCode = WadLinkOpcode.NotUseStack,
                Translation = new Vector3(i * 10, i * -20, i),
                Mesh = WadFixture.Mesh($"M{slot}_{i}", vertexCount, texture, i + 1, WadMeshLightingType.Normals)
            });
        }

        moveable.Animations.Add(WadFixture.Animation("Only", 1, 0, 2, boneCount, 0, 0));

        return moveable;
    }

    private static void AddSprites(Wad2 wad, uint slot, int seed)
    {
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(slot));

        sequence.Sprites.Add(WadFixture.Sprite(16, 16, seed));
        wad.SpriteSequences.Add(sequence.Id, sequence);
    }

    /// <summary>One room with every object of the wad that a level can hold, and what else the conversion changes in a level.</summary>
    private static Level CreateLevel(TRVersion.Game version, Wad2 wad)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 12, 12, slot: 0);
        int number = 0;

        foreach (WadMoveableId id in wad.Moveables.Keys.Where(static id => id.TypeId != TeethSpikes))
            hall.Add(new MoveableInstance { WadObjectId = id, Position = new Vector3(1024 + number++ * 128, 0, 1536), Color = new Vector3(0.5f, 0.25f, 1.0f) });

        // The number of a set of spikes says in the lower bits where it points and in the others how it moves.
        foreach (short ocb in new short[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 + 2, 8 + 6, 16 + 1, 32 + 3 })
            hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(TeethSpikes), Position = new Vector3(2560, 0, 2560), Ocb = ocb, RotationY = 90.0f });

        MoveableInstance missing = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(99), Position = new Vector3(3584, 0, 3584) });

        hall.Add(new StaticInstance { WadObjectId = new WadStaticId(5), Color = new Vector3(0.5f, 0.25f, 1.0f) });
        hall.Add(new StaticInstance { WadObjectId = new WadStaticId(6), Color = new Vector3(0.5f, 0.25f, 1.0f) });
        hall.Add(new LightInstance(LightType.FogBulb) { Intensity = 0.5f });
        hall.Add(new LightInstance(LightType.Point) { Intensity = 0.5f });
        hall.Add(new CameraInstance());
        hall.Add(new SinkInstance());
        hall.Add(new SoundSourceInstance { SoundId = 12 });

        hall.Add(new TriggerInstance(new RectangleInt2(1, 1, 2, 2)) { TargetType = TriggerTargetType.Object, Target = hall.Room.Objects[0] });
        hall.Add(new TriggerInstance(new RectangleInt2(3, 3, 3, 3)) { TargetType = TriggerTargetType.Object, Target = missing });
        hall.Add(new TriggerInstance(new RectangleInt2(4, 4, 4, 4))
        {
            // The second value of a flip effect can be a slot number, which only its text tells.
            TargetType = TriggerTargetType.FlipEffect,
            Target = new TriggerParameterUshort(61),
            Timer = new TriggerParameterUshort((ushort)GuideMip)
        });

        return builder.Build();
    }

    /// <summary>Saves the wads and the level, converts them and tells what the conversion says and changes.</summary>
    private string Describe(Level level, params Wad2[] wads)
    {
        for (int i = 0; i < wads.Length; i++)
        {
            string path = Path.Combine(_folder, $"wad{i}.wad2");

            Wad2Writer.SaveToFile(wads[i], path);
            level.Settings.Wads.Add(new ReferencedWad(level.Settings, path));
        }

        string source = Save(level);
        var progress = new CollectingProgressReporter();
        string target = TombEngineConverter.Start(source, progress, CancellationToken.None);

        Assert.AreEqual(Path.Combine(_folder, ProjectName + "_TombEngine.prj2"), target);

        Level before = Load(source);
        Level after = Load(target);
        var text = new StringBuilder("log\n");

        foreach (string line in progress.Log)
            text.Append("  ").Append(line).Append('\n');

        Assert.AreEqual(before.Settings.Wads.Count, after.Settings.Wads.Count);

        for (int i = 0; i < before.Settings.Wads.Count; i++)
            AppendWad(text, i, before.Settings.Wads[i].Wad, after.Settings.Wads[i].Wad);

        text.Append("\nlevel: what changes (- before, + after)\n");
        AppendDifference(text, LevelTextDump.Create(before), LevelTextDump.Create(after));

        // The dump of a level writes a backslash twice, the log writes it once.
        return text.ToString().Replace(@"\\", @"\", StringComparison.Ordinal).Replace(_folder, "<folder>", StringComparison.Ordinal).Replace('\\', '/');
    }

    private static void AppendWad(StringBuilder text, int index, Wad2 before, Wad2 after)
    {
        text.Append($"\nwad {index}: {after.GameVersion}, notes \"{after.UserNotes}\"\n");

        foreach ((WadMoveableId id, WadMoveable moveable) in after.Moveables)
        {
            text.Append($"moveable {id.TypeId} {TrCatalog.GetMoveableName(after.GameVersion, id.TypeId)}: ");

            Assert.AreEqual(id, moveable.Id);

            // Each mesh has a name of its own, which it keeps. Some objects take only some of their meshes with them.
            WadMoveable? source = before.Moveables.Values.FirstOrDefault(other => other.Meshes.Any(mesh => moveable.Meshes.Any(kept => kept.Name == mesh.Name)));

            AppendObject(text, source, moveable, source?.Id.TypeId, static (wad, id, item) => wad.Moveables.Add(new WadMoveableId(id), (WadMoveable)item));
        }

        foreach ((WadStaticId id, WadStatic item) in after.Statics)
        {
            text.Append($"static {id.TypeId}: ");
            AppendObject(text, before.Statics.GetValueOrDefault(id), item, id.TypeId, static (wad, id, item) => wad.Statics.Add(new WadStaticId(id), (WadStatic)item));
        }

        foreach ((WadSpriteSequenceId id, WadSpriteSequence sequence) in after.SpriteSequences)
        {
            Hash pixels = sequence.Sprites[0].Texture.Hash;
            WadSpriteSequence? source = before.SpriteSequences.Values.FirstOrDefault(other => other.Sprites[0].Texture.Hash == pixels);

            text.Append($"sprites {id.TypeId} {TrCatalog.GetSpriteSequenceName(after.GameVersion, id.TypeId)}: ");
            text.Append(source is null ? "from the reference wad\n" : $"was {source.Id.TypeId}\n");
        }
    }

    private static void AppendObject(StringBuilder text, IWadObject? before, IWadObject after, uint? slot, Action<Wad2, uint, IWadObject> add)
    {
        if (before is null || slot is not { } id)
        {
            text.Append("from the reference wad\n");
            return;
        }

        text.Append($"was {id}\n");

        // The number of the object is in the line above already.
        AppendDifference(text, WithoutHeading(DumpAlone(before)), WithoutHeading(DumpAlone(after)));

        static string WithoutHeading(string dump)
            => string.Join('\n', dump.Split('\n').Where(static line => !line.StartsWith("moveable ", StringComparison.Ordinal)));

        // In a wad of its own, so that only the object itself makes a difference.
        string DumpAlone(IWadObject item)
        {
            var wad = new Wad2();
            var options = new WadTextDump.DumpOptions();

            for (int i = 0; i < 3; i++)
                options.PlainKeyFrames.Add((id, i));

            add(wad, id, item);

            return WadTextDump.Dump(wad, options);
        }
    }

    private static void AppendDifference(StringBuilder text, string before, string after)
    {
        foreach (string line in LineDiff.Compare(Golden.Normalize(before), Golden.Normalize(after)))
            text.Append("  ").Append(line).Append('\n');
    }

    private string Save(Level level)
    {
        string path = Path.Combine(_folder, ProjectName + ".prj2");

        level.Settings.LevelFilePath = path;
        Prj2Writer.SaveToPrj2(path, level);

        return path;
    }

    private static Level Load(string path)
        => Prj2Loader.LoadFromPrj2(path, new CollectingProgressReporter(), CancellationToken.None, new Prj2Loader.Settings());
}
