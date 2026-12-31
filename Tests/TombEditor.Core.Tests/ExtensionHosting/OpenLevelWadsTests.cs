using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using LevelSound = TombEditor.Extensions.LevelSound;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What extensions read of the wads and the sounds of the open level.
/// </summary>
[TestClass]
public sealed class OpenLevelWadsTests
{
    private static readonly WadSlot s_wolf = new(WadObjectKind.Moveable, 7);
    private static readonly WadSlot s_plant = new(WadObjectKind.Static, 3);
    private static readonly WadSlot s_sparks = new(WadObjectKind.SpriteSequence, 463);

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public async Task TheContentsNameTheObjectsWithTheirFilesAnimationsAndCounts()
    {
        using var rig = new Rig();
        LevelSettings settings = rig.Level.Settings;
        string folder = Path.GetTempPath();

        Wad2 second = CreateWad();
        second.Moveables[new WadMoveableId(7)].Animations.Clear();
        second.Statics.Add(new WadStaticId(9), new WadStatic(new WadStaticId(9)) { Mesh = CreateMesh() });

        settings.Wads.Add(CreateReference(CreateWad(), Path.Combine(folder, "First.wad2")));
        settings.Wads.Add(CreateReference(second, Path.Combine(folder, "Second.wad2")));
        settings.SoundCatalogs.Add(CreateCatalog(new WadSoundInfo(12) { Name = "RAIN", Samples = [new WadSample("rain.wav")] }, new WadSoundInfo(5) { Name = "WIND" }));
        settings.SelectedSounds = [12];

        LevelWads wads = (await rig.Extension.ReadAsync())!;

        CollectionAssert.AreEqual(new[] { s_wolf, s_plant, new WadSlot(WadObjectKind.Static, 9), s_sparks }, wads.Objects.Select(static item => item.Slot).ToArray());

        LevelWadObject wolf = wads.Objects[0];
        Assert.AreEqual((Path.Combine(folder, "First.wad2"), 2, 4, 0), (wolf.File, wolf.MeshCount, wolf.PolygonCount, wolf.SpriteCount), "The first wad counts.");
        Assert.AreEqual(rig.Slots.Single(static slot => slot.Slot == s_wolf).Name, wolf.Name);
        CollectionAssert.AreEqual(new[] { new WadAnimationInfo("Walk", 9, 4) }, wolf.Animations.ToArray());

        Assert.AreEqual((1, 2, 0), (wads.Objects[1].MeshCount, wads.Objects[1].PolygonCount, wads.Objects[1].Animations.Count));
        Assert.AreEqual(Path.Combine(folder, "Second.wad2"), wads.Objects[2].File);
        Assert.AreEqual((0, 1), (wads.Objects[3].MeshCount, wads.Objects[3].SpriteCount));

        CollectionAssert.AreEqual(new[] { (5, "WIND", false, 0), (12, "RAIN", true, 1) }, wads.Sounds.Select(static sound => (sound.Number, sound.Name, sound.IsIncluded, sound.SampleCount)).ToArray());
    }

    [TestMethod]
    public async Task AnObjectNamesAllWadsThatHaveIt_AndItsCategory()
    {
        using var rig = new Rig();
        LevelSettings settings = rig.Level.Settings;
        string[] files = [.. new[] { "First.wad2", "Second.wad2", "Third.wad2" }.Select(static name => Path.Combine(Path.GetTempPath(), name))];
        uint shatters = Enumerable.Range(0, 500).Select(static id => (uint)id).First(static id => TrCatalog.IsStaticShatterable(TRVersion.Game.TR4, id));
        Wad2 third = CreateWad();
        third.Moveables.Add(new WadMoveableId(0), new WadMoveable(new WadMoveableId(0)));
        third.Statics.Add(new WadStaticId(shatters), new WadStatic(new WadStaticId(shatters)) { Mesh = CreateMesh() });

        settings.Wads.Add(CreateReference(new Wad2 { GameVersion = TRVersion.Game.TR4 }, files[0]));
        settings.Wads.Add(CreateReference(CreateWad(), files[1]));
        settings.Wads.Add(CreateReference(third, files[2]));

        LevelWads wads = (await rig.Extension.ReadAsync())!;
        LevelWadObject wolf = wads.Objects.Single(static item => item.Slot == s_wolf);
        LevelWadObject breaks = wads.Objects.Single(item => item.Slot == new WadSlot(WadObjectKind.Static, shatters));

        CollectionAssert.AreEqual(files[1..], wolf.Files.ToArray());
        Assert.AreEqual((files[1], "Internal", false), (wolf.File, wolf.Category, wolf.Shatters));
        Assert.AreEqual("Lara", wads.Objects.Single(static item => item.Slot == new WadSlot(WadObjectKind.Moveable, 0)).Category);
        CollectionAssert.AreEqual(files[2..], breaks.Files.ToArray());
        Assert.AreEqual((TrCatalog.GetStaticCategory(TRVersion.Game.TR4, shatters) ?? string.Empty, true), (breaks.Category, breaks.Shatters));
        Assert.IsFalse(wads.Objects.Single(static item => item.Slot == s_plant).Shatters);
        Assert.AreEqual(string.Empty, wads.Objects.Single(static item => item.Slot == s_sparks).Category);

        // In Tomb Engine, the static mesh of the wad says it.
        settings.GameVersion = TRVersion.Game.TombEngine;
        settings.Wads[1].Wad.Statics[new WadStaticId(3)].Shatter = true;
        Assert.IsTrue((await rig.Extension.ReadAsync())!.Objects.Single(static item => item.Slot == s_plant).Shatters);
    }

    [TestMethod]
    public async Task ASoundHasTheValuesOfTheFirstCatalogThatHasIt_AndOneWithoutACatalogHasItsNameInTheEngine()
    {
        using var rig = new Rig();
        LevelSettings settings = rig.Level.Settings;
        string folder = Path.GetTempPath();

        settings.SoundCatalogs.Add(CreateCatalog(Path.Combine(folder, "First.xml"), new WadSoundInfo(12) { Name = "RAIN", Volume = 70, RangeInSectors = 6, Chance = 40, Samples = [new WadSample("rain.wav")] }));
        settings.SoundCatalogs.Add(CreateCatalog(Path.Combine(folder, "Second.xml"), new WadSoundInfo(12) { Name = "OTHER" }, new WadSoundInfo(5) { Name = "WIND" }));
        settings.SelectedSounds = [3, 12];

        IReadOnlyList<LevelSound> sounds = (await rig.Extension.ReadAsync())!.Sounds;

        CollectionAssert.AreEqual(new[] { 3, 5, 12 }, sounds.Select(static sound => sound.Number).ToArray());
        Assert.AreEqual(new LevelSound(3, TrCatalog.GetOriginalSoundName(TRVersion.Game.TR4, 3)) { IsIncluded = true }, sounds[0]);
        Assert.AreNotEqual(string.Empty, sounds[0].Name);
        Assert.AreEqual((Path.Combine(folder, "Second.xml"), false), (sounds[1].Catalog, sounds[1].IsIncluded));
        Assert.AreEqual(new LevelSound(12, "RAIN") { IsIncluded = true, SampleCount = 1, Catalog = Path.Combine(folder, "First.xml"), Volume = 70, RangeInSectors = 6, Chance = 40 }, sounds[2]);
    }

    [TestMethod]
    public async Task TheSamplesAreLookedForInTheFoldersOfTheLevel_AndBelowThem()
    {
        string folder = Directory.CreateTempSubdirectory("samples").FullName;

        try
        {
            using var rig = new Rig();
            LevelSettings settings = rig.Level.Settings;
            string below = Path.Combine(folder, "Below");

            Directory.CreateDirectory(below);
            File.WriteAllText(Path.Combine(folder, "rain.wav"), "rain");
            File.WriteAllText(Path.Combine(below, "wind.wav"), "wind");

            settings.WadSoundPaths.Clear();
            settings.WadSoundPaths.Add(new WadSoundPath(Path.Combine(folder, "Gone")));
            settings.WadSoundPaths.Add(new WadSoundPath(folder));
            settings.SoundCatalogs.Add(CreateCatalog(
                new WadSoundInfo(12) { Name = "RAIN", Samples = [new WadSample("rain.wav"), new WadSample("storm.wav")] }, new WadSoundInfo(5) { Name = "WIND", Samples = [new WadSample("wind.wav")] }));

            IReadOnlyList<LevelSample> all = (await rig.Extension.FindSamplesAsync())!;

            CollectionAssert.AreEqual(
                new[] { new LevelSample(5, "wind.wav") { File = Path.Combine(below, "wind.wav") }, new LevelSample(12, "rain.wav") { File = Path.Combine(folder, "rain.wav") }, new LevelSample(12, "storm.wav") },
                all.ToArray());

            CollectionAssert.AreEqual(all.Take(1).ToArray(), (await rig.Extension.FindSamplesAsync([5, 5, 99]))!.ToArray());
            Assert.AreEqual(0, (await rig.Extension.FindSamplesAsync([]))!.Count);

            settings.GameVersion = TRVersion.Game.TR2;
            Assert.IsTrue((await rig.Extension.FindSamplesAsync())!.All(static sample => sample.File is null), "TR2 takes its samples from MAIN.SFX.");

            await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => rig.Extension.FindSamplesAsync(null, new CancellationToken(true)));

            using var closed = new Rig(isOpen: false);
            Assert.IsNull(await closed.Extension.FindSamplesAsync());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    [DataRow(0, 3, 1)]
    [DataRow(4, 3, 5)]
    [DataRow(8, 3, 9)]
    [DataRow(20, 3, 9)]
    [DataRow(4, 0, 0)]
    public async Task AnAnimationHasTheFramesThatTheGamePlays(int endFrame, int keyFrames, int expected)
    {
        using var rig = new Rig();
        Wad2 wad = CreateWad();
        WadAnimation walk = wad.Moveables[new WadMoveableId(7)].Animations[0];

        walk.EndFrame = (ushort)endFrame;
        walk.KeyFrames.RemoveRange(keyFrames, walk.KeyFrames.Count - keyFrames);
        rig.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

        Assert.AreEqual(expected, (await rig.Extension.ReadAsync())!.Objects[0].Animations.Single().FrameCount);
    }

    [TestMethod]
    public async Task AModelIsReadWithItsBonesFacesAndPictures()
    {
        using var rig = new Rig();
        rig.Level.Settings.Wads.Add(InMemoryWad.Create(CreateWad()));

        WadModel wolf = (await rig.Extension.ReadModelAsync(s_wolf))!;

        Assert.AreEqual(s_wolf, wolf.Slot);
        Assert.AreEqual(("Hip", null, Vector3.Zero), (wolf.Parts[0].Bone, wolf.Parts[0].Parent, wolf.Parts[0].Position));
        Assert.AreEqual(("Head", 0, new Vector3(0, 100, 0)), (wolf.Parts[1].Bone, wolf.Parts[1].Parent, wolf.Parts[1].Position));
        Assert.AreEqual(new Vector3(0, 300, 0), Vector3.Transform(Vector3.Zero, wolf.Parts[0].Pose), "The first frame lifts the object.");
        Assert.AreEqual(new Vector3(0, 400, 0), Vector3.Transform(Vector3.Zero, wolf.Parts[1].Pose));

        ExtensionMesh mesh = wolf.Parts[1].Mesh;
        Assert.AreEqual(4, mesh.Corners.Count);
        Assert.AreEqual(new MeshCorner(new Vector3(0, 64, 0)) { Color = new Vector3(1, 0.5f, 0.25f) }, mesh.Corners[1]);
        Assert.AreEqual((0, 1, 2, 3), (mesh.Faces[0].Corner1, mesh.Faces[0].Corner2, mesh.Faces[0].Corner3, mesh.Faces[0].Corner4));
        Assert.IsNull(mesh.Faces[1].Corner4);

        MeshTexture texture = mesh.Faces[0].Texture!;
        Assert.AreEqual((new Vector2(0, 2), new Vector2(2, 2), "Additive", true), (texture.Corner1, texture.Corner3, texture.Blend, texture.IsDoubleSided));
        Assert.AreSame(texture.Picture, mesh.Faces[1].Texture!.Picture);
        Assert.AreSame(texture.Picture, wolf.Parts[0].Mesh.Faces[0].Texture!.Picture);
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 255, 9, 8, 7, 6 }, texture.Picture.Pixels.ToArray());

        WadModel plant = (await rig.Extension.ReadModelAsync(s_plant))!;
        Assert.AreEqual((1, 2, null, Matrix4x4.Identity), (plant.Parts.Count, plant.Parts[0].Mesh.Faces.Count, plant.Parts[0].Bone, plant.Parts[0].Pose));

        WadModel sparks = (await rig.Extension.ReadModelAsync(s_sparks))!;
        Assert.AreEqual(texture.Picture, sparks.Sprites.Single());
        Assert.AreEqual(texture.Picture.GetHashCode(), sparks.Sprites.Single().GetHashCode());
    }

    [TestMethod]
    public async Task TheReadOfAModelDoesNotFollowLaterChanges_AndWhatIsMissingIsNull()
    {
        using var rig = new Rig();
        Wad2 wad = CreateWad();
        rig.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

        Task<WadModel?> read = rig.Extension.ReadModelAsync(s_plant);
        wad.Statics[new WadStaticId(3)].Mesh.VertexPositions.Clear();

        Assert.AreEqual(4, (await read)!.Parts[0].Mesh.Corners.Count);
        Assert.IsNull(await rig.Extension.ReadModelAsync(new WadSlot(WadObjectKind.Moveable, 8)));
        Assert.IsNull(await rig.Extension.ReadModelAsync(new WadSlot((WadObjectKind)77, 7)));

        using var closed = new Rig(isOpen: false);
        Assert.IsNull(await closed.Extension.ReadAsync());
        Assert.IsNull(await closed.Extension.ReadModelAsync(s_plant));

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => rig.Extension.ReadModelAsync(s_wolf, canceled.Token));
    }

    [TestMethod]
    public async Task ALuaPropertyTellsWhatItIsFor()
    {
        var key = new LuaPropertyObjectKey(ObjectKind.Moveable, 7);
        Dictionary<LuaPropertyObjectKey, List<LuaPropertyDefinition>> catalog = LuaPropertyCatalog.GetCatalog(TRVersion.Game.TombEngine);
        List<LuaPropertyDefinition>? before = catalog.GetValueOrDefault(key);

        catalog[key] = [new() { InternalName = "speed", DisplayName = "Speed", Description = "How fast it walks.", Type = LuaPropertyType.Int, DefaultValue = "5" }];

        try
        {
            using var rig = new Rig();
            rig.Level.Settings.GameVersion = TRVersion.Game.TombEngine;
            rig.Level.Settings.Wads.Add(InMemoryWad.Create(CreateWad()));

            LuaPropertyInfo speed = (await rig.Extension.ReadAsync())!.Objects.Single(static item => item.Slot == s_wolf).LuaProperties.Single();

            Assert.AreEqual(("speed", "Speed", "How fast it walks."), (speed.Name, speed.Title, speed.Description));
        }
        finally
        {
            if (before is null)
                _ = catalog.Remove(key);
            else
                catalog[key] = before;
        }
    }

    private static Wad2 CreateWad()
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };
        var wolf = new WadMoveable(new WadMoveableId(7));
        var walk = new WadAnimation { Name = "Walk", FrameRate = 4, EndFrame = 8, StateId = 4 };

        for (int i = 0; i < 3; i++)
        {
            var frame = new WadKeyFrame { Offset = new Vector3(0, 300, 0) };
            frame.Angles.AddRange([new WadKeyFrameRotation(), new WadKeyFrameRotation()]);
            walk.KeyFrames.Add(frame);
        }

        wolf.Bones.Add(new WadBone { Name = "Hip", Mesh = CreateMesh() });
        wolf.Bones.Add(new WadBone { Name = "Head", Mesh = CreateMesh(), Translation = new Vector3(0, 100, 0) });
        wolf.Animations.Add(walk);
        wad.Moveables.Add(wolf.Id, wolf);
        wad.Statics.Add(new WadStaticId(3), new WadStatic(new WadStaticId(3)) { Mesh = CreateMesh() });

        var sparks = new WadSpriteSequence(new WadSpriteSequenceId(463));
        sparks.Sprites.Add(new WadSprite { Texture = CreateTexture() });
        wad.SpriteSequences.Add(sparks.Id, sparks);

        return wad;
    }

    private static WadMesh CreateMesh()
    {
        var texture = new TextureArea
        {
            Texture = CreateTexture(),
            TexCoord0 = new Vector2(0, 2),
            TexCoord1 = Vector2.Zero,
            TexCoord2 = new Vector2(2, 2),
            TexCoord3 = new Vector2(2, 0),
            BlendMode = BlendMode.Additive,
            DoubleSided = true
        };

        return new WadMesh
        {
            Name = "Part",
            VertexPositions = [Vector3.Zero, new Vector3(0, 64, 0), new Vector3(64, 64, 0), new Vector3(64, 0, 0)],
            VertexColors = [.. Enumerable.Repeat(new Vector3(1, 0.5f, 0.25f), 4)],
            Polys = [new WadPolygon { Index1 = 1, Index2 = 2, Index3 = 3, Shape = WadPolygonShape.Quad, Texture = texture }, new WadPolygon { Index1 = 1, Index2 = 2, Shape = WadPolygonShape.Triangle, Texture = texture }]
        };
    }

    // The picture of the program begins with blue.
    private static WadTexture CreateTexture()
        => new(ImageC.FromByteArray([0, 0, 255, 255, 0, 255, 0, 128, 255, 0, 0, 255, 7, 8, 9, 6], 2, 2));

    private static ReferencedWad CreateReference(Wad2 wad, string path)
    {
        ReferencedWad reference = InMemoryWad.Create(wad);
        typeof(ReferencedWad).GetProperty(nameof(ReferencedWad.Path))!.SetValue(reference, path);

        return reference;
    }

    private static ReferencedSoundCatalog CreateCatalog(params WadSoundInfo[] sounds)
        => CreateCatalog(Path.Combine(Path.GetTempPath(), "Sounds.xml"), sounds);

    private static ReferencedSoundCatalog CreateCatalog(string path, params WadSoundInfo[] sounds)
    {
        var content = new WadSounds();
        content.SoundInfos.AddRange(sounds);

        var catalog = new ReferencedSoundCatalog { LoadException = null };
        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))!.SetValue(catalog, content);
        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Path))!.SetValue(catalog, path);

        return catalog;
    }

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settings = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;

        public Rig(bool isOpen = true)
        {
            _services = new ServiceCollection().AddSingleton(_settings.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
                .AddTombEditorLighting().AddTombEditorDocuments().BuildServiceProvider();

            var sessions = _services.GetRequiredService<ILevelSessionHost>();

            if (isOpen)
                sessions.Open(Level);

            Extension = new OpenLevelWads(sessions, new LevelWadReader());
        }

        public Level Level { get; } = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        public ILevelWads Extension { get; }

        public IReadOnlyList<EngineSlot> Slots { get; } = new TombLib.Extensions.GameData.EngineCatalog().GetSlots("TR4");

        public void Dispose()
        {
            _services.Dispose();
            _settings.Dispose();
        }
    }
}
