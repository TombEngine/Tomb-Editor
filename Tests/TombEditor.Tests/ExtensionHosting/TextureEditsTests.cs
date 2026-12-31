using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The animated textures, the footsteps, the bumps and the other settings of the texture files that an edit changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureEditsTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFiles()
    {
        _folder = Directory.CreateTempSubdirectory("textureedits").FullName;

        ImageC magenta = ImageC.CreateNew(512, 128);

        magenta.SetPixel(0, 0, 255, 0, 255);
        magenta.SaveToFile(PathOf("a.png"));
        magenta.SaveToFile(PathOf("b.png"));
        ImageC.CreateNew(512, 128).SaveToFile(PathOf("bumps.png"));
        ImageC.CreateNew(64, 64).SaveToFile(PathOf("small.png"));
        Directory.CreateDirectory(PathOf("Other"));
    }

    [TestCleanup]
    public void DeleteFiles()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEditIsTheSameAsTheWindows(TRVersion.Game version)
    {
        (string Name, LevelChange Change, Action<LevelSettings, LevelTexture> ByHand)[] pairs =
        [
            ("footsteps and bumps", new ChangeTexture(PathOf("a.png"), new TextureSettings { Tiles = [new(1, 0) { Footsteps = "Metal" }, new(7, 1) { Footsteps = "Snow", Bump = 2 }] }), static (_, texture) =>
            {
                TextureTileMaps.SetFootStepSounds(texture, new(1, 2, 0, 1), TextureFootStep.Type.Metal);
                TextureTileMaps.SetFootStepSounds(texture, new(7, 8, 1, 2), TextureFootStep.Type.Snow);
                TextureTileMaps.SetBumpMappingLevels(texture, new(7, 8, 1, 2), BumpMappingLevel.Level2);
            }),
            ("bump file", new ChangeTexture(PathOf("a.png"), new TextureSettings { BumpFile = PathOf("bumps.png") }), (settings, texture) => texture.BumpPath = settings.MakeRelative(PathOf("bumps.png"), VariableType.LevelDirectory)),
            ("magenta and wide pages", new ChangeTexture(PathOf("a.png"), new TextureSettings { IsMagentaTransparent = false, SplitsWidePages = true }), static (settings, texture) =>
            {
                texture.SetReplaceMagentaWithTransparency(settings, false);
                texture.SetConvert512PixelsToDoubleRows(settings, true);
            }),
            ("animated texture", new ChangeAnimatedTextures([new AnimatedTexture([Frame(0), Frame(64) with { Repeat = 3 }]) { Name = "Fire", FramesPerSecond = 8 }]), static (settings, texture) => settings.AnimatedTextureSets.Add(new AnimatedTextureSet
            {
                Name = "Fire",
                Fps = 8,
                Frames = [LevelFrame(texture, 0, 1), LevelFrame(texture, 64, 3)]
            }))
        ];

        foreach ((string name, LevelChange change, Action<LevelSettings, LevelTexture> byHand) in pairs)
        {
            using LevelEditRig edited = CreateRig(version);
            using LevelEditRig worked = CreateRig(version);
            string before = edited.Save();
            LevelEditOutcome outcome = edited.Apply(change);

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{name}: {outcome.Reason}");
            byHand(worked.Level.Settings, worked.Level.Settings.Textures[0]);

            string after = edited.Save();

            Assert.AreNotEqual(before, after, name);
            Assert.AreEqual(worked.Save(), after, name);
            Assert.AreEqual(worked.Level.Settings.Textures[0].Image.Size, edited.Level.Settings.Textures[0].Image.Size, name);
            Assert.AreEqual(OutcomeKind.Unchanged, edited.Apply(change).Kind, name);

            edited.Workspace.Undo.Undo();
            Assert.IsFalse(edited.Workspace.Undo.UndoPossible, name);
            Assert.AreEqual(before, edited.Save(), name + ", undone");
            edited.Workspace.Undo.Redo();
            Assert.AreEqual(after, edited.Save(), name + ", redone");
        }
    }

    [TestMethod]
    public async Task WhatWasReadCanBeWrittenAgain()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
        LevelTexture texture = rig.Level.Settings.Textures[0];
        var textures = rig.Services.GetForExtension<ILevelTextures>();

        texture.SetFootStepSound(2, 1, TextureFootStep.Type.Custom8);
        texture.SetBumpMappingLevel(3, 0, BumpMappingLevel.Level3);

        // An old level can hold what no window makes, such as a frame without a picture, and a set that stays keeps it.
        rig.Level.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet { Fps = 0, TenUvRotateSpeed = 500, Frames = [LevelFrame(new LevelTexture(), 0, 1), LevelFrame(texture, 64, 1)] });
        rig.Level.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet { AnimationType = AnimatedTextureAnimationType.UVRotate, TenUvRotateDirection = 90, Frames = [LevelFrame(texture, 0, 1)] });

        TextureSettings settings = (await textures.ReadSettingsAsync(PathOf("a.png")))!;
        LevelContent content = rig.Extension.Read()!;

        Assert.IsNull(await textures.ReadSettingsAsync(PathOf("small.png")));
        Assert.AreEqual(16, settings.Tiles!.Count);
        Assert.AreEqual(new TextureTile(2, 1) { Footsteps = "Custom8", Bump = 0 }, settings.Tiles[10]);
        Assert.AreEqual(new TextureTile(3, 0) { Footsteps = "Stone", Bump = 3 }, settings.Tiles[3]);
        Assert.AreEqual((AnimatedTextureKind.Rotate, 90f, string.Empty), (content.AnimatedTextures[1].Kind, content.AnimatedTextures[1].Direction, content.AnimatedTextures[1].Name));
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(new ChangeTexture(PathOf("a.png"), settings), new ChangeAnimatedTextures(content.AnimatedTextures)).Kind);

        // The other way round is a change, and an undo brings the same ones back.
        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeAnimatedTextures([content.AnimatedTextures[1], content.AnimatedTextures[0]])).Kind);
        Assert.AreNotEqual(before, rig.Save());
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void ANewFileCanBeAnimatedAtOnce_AndAnOldStepKeepsItsSquares()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TR4);
        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(
            new AddLevelFile(LevelFileKind.Texture, PathOf("small.png")),
            new ChangeTexture(PathOf("small.png"), new TextureSettings { Tiles = [new(0, 0) { Footsteps = "Grass" }] }),
            new ChangeAnimatedTextures([new AnimatedTexture([new(PickedTexture.FromRectangle(PathOf("small.png"), 0, 0, 32, 32)), Frame(0)])])).Kind);

        LevelSettings settings = rig.Level.Settings;

        CollectionAssert.AreEqual(new Texture[] { settings.Textures[1], settings.Textures[0] }, settings.AnimatedTextureSets.Single().Frames.Select(static frame => frame.Texture).ToArray(), ReferenceComparer);

        string added = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeTexture(PathOf("a.png"), new TextureSettings { Tiles = [new(0, 0) { Footsteps = "Ice" }] })).Kind);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new RemoveLevelFile(LevelFileKind.Texture, PathOf("a.png"))).Kind);
        Assert.AreEqual(1, rig.Extension.Read()!.AnimatedTextures.Single().Frames.Count);

        rig.Workspace.Undo.Undo();
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(added, rig.Save());
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(added, rig.Save());
    }

    [TestMethod]
    public void AFileOfTheSameEditGetsItsSettings()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
        string before = rig.Save();
        LevelEditOutcome outcome = rig.Apply(
            new AddLevelFile(LevelFileKind.Texture, PathOf("b.png")),
            new ChangeTexture(PathOf("b.png"), new TextureSettings { IsMagentaTransparent = false, SplitsWidePages = true }));
        LevelTexture added = rig.Level.Settings.Textures[1];

        Assert.AreEqual((OutcomeKind.Done, false, true), (outcome.Kind, added.ReplaceMagentaWithTransparency, added.Convert512PixelsToDoubleRows), outcome.Reason);
        Assert.AreEqual(new VectorInt2(256, 256), added.Image.Size);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());

        // The picture with the bumps is as large as the one of the texture.
        outcome = rig.Apply(new AddLevelFile(LevelFileKind.Texture, PathOf("b.png")), new ChangeTexture(PathOf("b.png"), new TextureSettings { BumpFile = PathOf("bumps.png") }));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(PathOf("bumps.png"), rig.Level.Settings.MakeAbsolute(rig.Level.Settings.Textures[1].BumpPath));
        rig.Workspace.Undo.Undo();

        // A file that takes the place of one that goes in the same edit is another one.
        rig.Level.Settings.Textures[0].SetReplaceMagentaWithTransparency(rig.Level.Settings, false);
        outcome = rig.Apply(new RemoveLevelFile(LevelFileKind.Texture, PathOf("a.png")), new AddLevelFile(LevelFileKind.Texture, PathOf("a.png")), new ChangeTexture(PathOf("a.png"), new TextureSettings { IsMagentaTransparent = true, SplitsWidePages = true }));
        added = rig.Level.Settings.Textures.Single();
        Assert.AreEqual((OutcomeKind.Done, true, true), (outcome.Kind, added.ReplaceMagentaWithTransparency, added.Convert512PixelsToDoubleRows), outcome.Reason);
    }

    [TestMethod]
    public async Task ATextureThatIsLoadedAgainWhileTheEditReads_ShowsItsNewPicture()
    {
        await ReadAsync(new ChangeTexture(PathOf("a.png"), new TextureSettings { IsMagentaTransparent = false }));

        // The edit can bring along the file that the texture has already.
        await ReadAsync(new RemoveLevelFile(LevelFileKind.Texture, PathOf("a.png")), new AddLevelFile(LevelFileKind.Texture, PathOf("a.png")));
        await ReadAsync(new ReplaceLevelFile(LevelFileKind.Texture, PathOf("a.png"), PathOf("a.png")), new AddLevelFile(LevelFileKind.Texture, PathOf("b.png")));

        async Task ReadAsync(params LevelChange[] changes)
        {
            using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
            var thread = new WaitingDispatcher();
            var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
            Task<LevelEditOutcome> changing = edits.ApplyAsync(new LevelEdit("Change", [.. changes]));

            await thread.RunNextAsync();
            await thread.WaitForWorkAsync();

            string path = PathOf("a.png");
            ImageC image = ImageC.FromFile(path);
            ColorC color = new(1, (byte)(image.GetPixel(1, 1).G ^ 0x80), 3, 255);

            image.SetPixel(1, 1, color);
            image.SaveToFile(path);
            rig.Level.Settings.Textures[0].Reload(rig.Level.Settings);

            LevelEditOutcome outcome = await thread.RunUntilDoneAsync(changing);
            LevelSettings settings = rig.Level.Settings;

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            Assert.AreEqual(color, settings.Textures.Find(texture => settings.MakeAbsolute(texture.Path) == path)!.Image.GetPixel(1, 1), changes[0].ToString());
        }
    }

    [TestMethod]
    public async Task AWadThatIsLoadedAgainWhileTheEditReads_StaysTheNewOne()
    {
        await ReadAsync(path => [new RemoveLevelFile(LevelFileKind.Wad, path), new AddLevelFile(LevelFileKind.Wad, path)]);
        await ReadAsync(path => [new ReplaceLevelFile(LevelFileKind.Wad, path, path), new ChangeTexture(PathOf("a.png"), new TextureSettings { IsMagentaTransparent = false })]);

        async Task ReadAsync(Func<string, LevelChange[]> getChanges)
        {
            using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
            LevelSettings settings = rig.Level.Settings;
            string path = PathOf("again.wad2");
            var before = new DateTime(2026, 1, 2);

            Save(before);
            settings.Wads.Add(new ReferencedWad(settings, settings.MakeRelative(path, VariableType.LevelDirectory)));

            var thread = new WaitingDispatcher();
            var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
            Task<LevelEditOutcome> changing = edits.ApplyAsync(new LevelEdit("Change", [.. getChanges(path)]));

            await thread.RunNextAsync();
            await thread.WaitForWorkAsync();

            Save(before.AddYears(4));
            FindWad().Reload(settings);

            LevelEditOutcome outcome = await thread.RunUntilDoneAsync(changing);

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            Assert.AreEqual(before.AddYears(4), FindWad().Wad.Timestamp);

            void Save(DateTime time)
                => Wad2Writer.SaveToFile(new Wad2 { GameVersion = TRVersion.Game.TombEngine, Timestamp = time }, path);

            ReferencedWad FindWad()
                => rig.Level.Settings.Wads.Find(wad => rig.Level.Settings.MakeAbsolute(wad.Path) == path)!;
        }
    }

    [TestMethod]
    public async Task AChangeWhileTheEditReads_Stays()
    {
        // The edit, what the user does while a picture is read, and the settings of the texture in the end.
        await ChangeAsync(new TextureSettings { IsMagentaTransparent = false }, static (rig, folder) => LevelFileMove.Apply(rig.Level.Settings, Path.Combine(folder, "Other", "level.prj2")), splitsWidePages: false, isMagentaTransparent: false);
        await ChangeAsync(new TextureSettings { SplitsWidePages = true }, static (rig, _) => Set(rig, static (settings, texture) => texture.SetReplaceMagentaWithTransparency(settings, false)), splitsWidePages: true, isMagentaTransparent: false);
        await ChangeAsync(new TextureSettings { IsMagentaTransparent = false }, static (rig, _) => Set(rig, static (settings, texture) => texture.SetConvert512PixelsToDoubleRows(settings, true)), splitsWidePages: true, isMagentaTransparent: false);

        // The edit names what the texture has at first, and has to give it back.
        await ChangeAsync(new TextureSettings { IsMagentaTransparent = true, BumpFile = PathOf("bumps.png") }, static (rig, _) => Set(rig, static (settings, texture) => texture.SetReplaceMagentaWithTransparency(settings, false)), splitsWidePages: false, isMagentaTransparent: true);

        // Another file for the texture has the settings of the texture.
        await ApplyAsync(new ReplaceLevelFile(LevelFileKind.Texture, PathOf("a.png"), PathOf("b.png")), static (rig, _) => Set(rig, static (settings, texture) => texture.SetReplaceMagentaWithTransparency(settings, false)), "b.png", splitsWidePages: false, isMagentaTransparent: false);

        Task ChangeAsync(TextureSettings settings, Action<LevelEditRig, string> work, bool splitsWidePages, bool isMagentaTransparent)
            => ApplyAsync(new ChangeTexture(PathOf("a.png"), settings), work, "a.png", splitsWidePages, isMagentaTransparent);

        async Task ApplyAsync(LevelChange change, Action<LevelEditRig, string> work, string file, bool splitsWidePages, bool isMagentaTransparent)
        {
            using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
            var thread = new WaitingDispatcher();
            var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
            Task<LevelEditOutcome> changing = edits.ApplyAsync(new LevelEdit("Change", [change]));

            await thread.RunNextAsync();
            work(rig, _folder);

            LevelEditOutcome outcome = await thread.RunUntilDoneAsync(changing);
            LevelSettings settings = rig.Level.Settings;
            LevelTexture texture = settings.Textures[0];

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            Assert.AreEqual((PathOf(file), splitsWidePages, isMagentaTransparent), (settings.MakeAbsolute(texture.Path), texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency), change.ToString());

            // The picture is the one that the settings make of the file.
            var expected = new LevelTexture(settings, texture.Path, splitsWidePages, isMagentaTransparent);

            Assert.AreEqual(expected.Image.Size, texture.Image.Size);
            Assert.AreEqual(expected.Image.GetPixel(0, 0), texture.Image.GetPixel(0, 0));
        }

        static void Set(LevelEditRig rig, Action<LevelSettings, LevelTexture> change)
        {
            LevelSettings next = rig.Level.Settings.Clone();

            change(next, next.Textures[0]);
            rig.Workspace.Undo.UpdateLevelSettingsWithUndo(next);
        }
    }

    [TestMethod]
    public void AChangeWithoutValues_IsRefusedAndNothingChanges()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TR4);
        string before = rig.Save();

        LevelChange[] changes = [new ChangeTexture(PathOf("a.png"), null!), new AddLevelFile(LevelFileKind.Texture, null!), new ReplaceLevelFile(LevelFileKind.Texture, PathOf("a.png"), null!), new ChangeAnimatedTextures(null!)];

        foreach (LevelChange change in changes)
        {
            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Failed), (rig.Apply(change).Kind, rig.Apply(change).Refusal), change.ToString());
            Assert.AreEqual(before, rig.Save());
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ATextureThatIsAnotherFileInTheNewGameFolder_IsRefused()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TombEngine);
        LevelSettings settings = rig.Level.Settings;

        File.Copy(PathOf("a.png"), Path.Combine(PathOf("Other"), "a.png"));
        settings.GameDirectory = "$(LevelDirectory)";
        settings.Textures[0].SetPath(settings, "$(GameDirectory)/a.png");

        string before = rig.Save();
        LevelChange move = new ChangeSetup(new LevelSetup { GameDirectory = new("$(LevelDirectory)/Other") });
        LevelEditOutcome outcome = rig.Apply(move, new ChangeTexture(Path.Combine(PathOf("Other"), "a.png"), new TextureSettings { IsMagentaTransparent = false }));

        Assert.AreEqual((RefusalKind.NotPossible, 1), (outcome.Refusal, outcome.RefusedChange));
        StringAssert.Contains(outcome.Reason, "another file");
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void WhatTheLevelCannotHaveIsRefusedAndNothingChanges()
    {
        using LevelEditRig rig = CreateRig(TRVersion.Game.TR4);
        string before = rig.Save();
        AnimatedTexture good = new([Frame(0)]);

        (string Why, LevelChange Change)[] refused =
        [
            ("no footsteps 'Custom8'", Tiles(new TextureTile(0, 0) { Footsteps = "Custom8" })),
            ("no footsteps '3'", Tiles(new TextureTile(0, 0) { Footsteps = "3" })),
            ("Bump has to be from 0 to 3", Tiles(new TextureTile(0, 0) { Bump = 4 })),
            ("8, 0 is outside", Tiles(new TextureTile(8, 0) { Bump = 1 })),
            ("0, 0 of the texture", Tiles(new TextureTile(0, 0) { Bump = 1 }, new TextureTile(0, 0) { Bump = 2 })),
            ("no level of their own", new ChangeTexture(PathOf("a.png"), new TextureSettings { BumpFile = PathOf("bumps.png"), Tiles = [new(0, 0) { Bump = 1 }] })),
            ("512 by 128", new ChangeTexture(PathOf("a.png"), new TextureSettings { BumpFile = PathOf("small.png") })),
            ("could not be read", new ChangeTexture(PathOf("a.png"), new TextureSettings { BumpFile = PathOf("gone.png") })),
            ("does not use", new ChangeTexture(PathOf("small.png"), new TextureSettings())),
            ("the kind 'Video'", new ChangeAnimatedTextures([good, good with { Kind = AnimatedTextureKind.Video }])),
            ("from 1 to 256 frames", new ChangeAnimatedTextures([new AnimatedTexture([])])),
            ("at most 120", new ChangeAnimatedTextures([good with { FramesPerSecond = 121 }])),
            ("from 1 to 255", new ChangeAnimatedTextures([new AnimatedTexture([Frame(0) with { Repeat = 0 }])])),
            ("outside of the picture", new ChangeAnimatedTextures([new AnimatedTexture([Frame(500)])])),
            ("no area", new ChangeAnimatedTextures([new AnimatedTexture([new(new PickedTexture(PathOf("a.png")))])])),
            ("no loaded texture", new ChangeAnimatedTextures([new AnimatedTexture([new(PickedTexture.FromRectangle(PathOf("small.png"), 0, 0, 1, 1))])]))
        ];

        foreach ((string why, LevelChange change) in refused)
        {
            LevelEditOutcome outcome = rig.Apply(change);

            Assert.AreEqual(RefusalKind.NotPossible, outcome.Refusal, why);
            StringAssert.Contains(outcome.Reason, why);
            Assert.AreEqual(before, rig.Save(), why);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    private static readonly Comparer<object> ReferenceComparer = Comparer<object>.Create(static (first, second) => ReferenceEquals(first, second) ? 0 : 1);

    private ChangeTexture Tiles(params TextureTile[] tiles)
        => new(PathOf("a.png"), new TextureSettings { Tiles = tiles });

    private LevelEditRig CreateRig(TRVersion.Game version)
    {
        var rig = new LevelEditRig(version);
        LevelSettings settings = rig.Level.Settings;

        settings.LevelFilePath = PathOf("level.prj2");
        settings.Textures.Add(new LevelTexture(settings, settings.MakeRelative(PathOf("a.png"), VariableType.LevelDirectory)));

        return rig;
    }

    private AnimatedFrame Frame(int x)
        => new(PickedTexture.FromRectangle(PathOf("a.png"), x, 0, 64, 64));

    private static AnimatedTextureFrame LevelFrame(LevelTexture texture, int x, int repeat)
        => new() { Texture = texture, TexCoord0 = new Vector2(x, 64), TexCoord1 = new Vector2(x, 0), TexCoord2 = new Vector2(x + 64, 0), TexCoord3 = new Vector2(x + 64, 64), Repeat = repeat };

    private string PathOf(string name)
        => Path.Combine(_folder, name);
}
