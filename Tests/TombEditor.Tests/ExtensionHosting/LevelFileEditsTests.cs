using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.Extensions;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The textures, wads and sound catalogs that an edit brings into the level and takes out of it, next to the level settings window.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelFileEditsTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFiles()
    {
        _folder = Directory.CreateTempSubdirectory("levelfiles").FullName;

        Directory.CreateDirectory(PathOf("Other"));

        foreach (string name in new[] { "a", "b", "c" })
        {
            ImageC.CreateNew(128, 64).SaveToFile(PathOf(name + ".png"));
            Wad2Writer.SaveToFile(new Wad2 { GameVersion = TRVersion.Game.TombEngine }, PathOf(name + ".wad2"));
            WadSounds.SaveToXml(PathOf(name + ".xml"), new WadSounds([new WadSoundInfo(300 + name[0]) { Name = "SOUND_" + name }]));
        }

        File.WriteAllText(PathOf("broken.png"), "no picture");
    }

    [TestCleanup]
    public void DeleteFiles()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void AnEditIsTheSameAsTheLevelSettingsWindow()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();

            (string Name, LevelChange[] Changes, Action<LevelSettingsWindowViewModel, Workspace> ByHand)[] pairs =
            [
                ("add textures", [Add(LevelFileKind.Texture, "b.png"), Add(LevelFileKind.Texture, "c.png") with { Index = 0 }], (window, _) =>
                {
                    window.AddTextureFiles([Stored("b.png"), Stored("c.png")]);
                    window.Textures.Move(2, 0);
                }),
                ("add a wad with its catalog", [Add(LevelFileKind.Wad, "b.wad2")], (window, _) => WaitFor(window.AddWadFilesAsync([Stored("b.wad2")]))),
                ("add a wad whose catalog is there", [Add(LevelFileKind.Wad, "a.wad2")], (window, _) => WaitFor(window.AddWadFilesAsync([Stored("a.wad2")]))),
                ("add a catalog", [Add(LevelFileKind.SoundCatalog, "c.xml")], (window, _) => WaitFor(window.AddSoundCatalogFilesAsync([Stored("c.xml")]))),
                ("remove", [new RemoveLevelFile(LevelFileKind.Texture, PathOf("a.png")), new RemoveLevelFile(LevelFileKind.SoundCatalog, PathOf("a.xml"))], static (window, _) =>
                {
                    window.Textures.Clear();
                    window.SoundCatalogs.Clear();
                }),
                ("replace", [new ReplaceLevelFile(LevelFileKind.Texture, PathOf("a.png"), PathOf("b.png")), new ReplaceLevelFile(LevelFileKind.SoundCatalog, PathOf("a.xml"), Stored("b.xml"))], (window, workspace) =>
                {
                    var replacement = workspace.Get<ResourceReplacement>();

                    using var isDone = new CountdownEvent(2);

                    replacement.Replace(UndoTestSupport.Owner, window.Settings, window.Settings.Textures[0], Stored("b.png"), () => isDone.Signal());
                    replacement.Replace(UndoTestSupport.Owner, window.Settings, window.Settings.SoundCatalogs[0], Stored("b.xml"), () => isDone.Signal());
                    isDone.Wait(TimeSpan.FromSeconds(30));
                })
            ];

            foreach ((string name, LevelChange[] changes, Action<LevelSettingsWindowViewModel, Workspace> byHand) in pairs)
            {
                using LevelEditRig edited = CreateRig();
                using LevelEditRig worked = CreateRig();
                string before = edited.Save();
                LevelEditOutcome outcome = edited.Apply(changes);

                Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{name}: {outcome.Reason}");

                using (var window = worked.Workspace.MakeWindow<LevelSettingsWindowViewModel>())
                {
                    byHand(window, worked.Workspace);
                    window.ApplyCommand.Execute(null);
                }

                string after = edited.Save();

                Assert.AreNotEqual(before, after, name);
                Assert.AreEqual(worked.Save(), after, name);
                edited.Workspace.Undo.Undo();
                Assert.IsFalse(edited.Workspace.Undo.UndoPossible, name);
                Assert.AreEqual(before, edited.Save(), name + ", undone");
                edited.Workspace.Undo.Redo();
                Assert.AreEqual(after, edited.Save(), name + ", redone");
            }
        });

    [TestMethod]
    [DataRow(null, "Normal scale to TR scale")]
    [DataRow("Metasequoia MQO unscaled", "Metasequoia MQO unscaled")]
    public void AModelIsTheSameAsByHand(string? preset, string presetByHand)
        => StaUiThread.Run(() =>
        {
            CreateModel("stone.obj");

            using LevelEditRig edited = CreateRig();
            using LevelEditRig worked = CreateRig();
            string before = edited.Save();

            LevelEditOutcome outcome = Apply(edited, Add(LevelFileKind.ImportedGeometry, "stone.obj") with { Preset = preset });

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

            var model = new ImportedGeometry();

            worked.Level.Settings.ImportedGeometryUpdate(model, new ImportedGeometryInfo(Stored("stone.obj"), IOSettingsPresets.GeometryImportSettingsPresets.Single(known => known.Name == presetByHand).Settings));
            worked.Workspace.Get<ImportedGeometryFiles>().AddLoaded(model).Dispose();

            string after = edited.Save();

            Assert.AreEqual(worked.Save(), after);
            Assert.AreEqual(1, edited.Level.Settings.ImportedGeometries.Single().LoadedModel!.Meshes.Count);
            Assert.AreEqual(model.LoadedModel!.Meshes[0].BoundingBox, edited.Level.Settings.ImportedGeometries.Single().LoadedModel!.Meshes[0].BoundingBox);
            Assert.AreEqual((LevelFileKind.ImportedGeometry, PathOf("stone.obj"), null), edited.Extension.Read()!.Files.Where(static file => file.Kind == LevelFileKind.ImportedGeometry)
                .Select(static file => (file.Kind, file.FileName, file.Problem)).Single());
            edited.Workspace.Undo.Undo();
            Assert.IsFalse(edited.Workspace.Undo.UndoPossible);
            Assert.AreEqual(before, edited.Save());
            edited.Workspace.Undo.Redo();
            Assert.AreEqual(after, edited.Save());
        });

    [TestMethod]
    public void AModelTakesAScaleAndAName_AndIsReadWithItsSize()
        => StaUiThread.Run(() =>
        {
            CreateModel("stone.obj");
            CreateModel("stone2.obj");

            using LevelEditRig edited = CreateRig();
            using LevelEditRig worked = CreateRig();

            Assert.AreEqual(OutcomeKind.Done, Apply(edited, Add(LevelFileKind.ImportedGeometry, "stone.obj") with { Scale = 512.0f, Name = "Rock" }).Kind);

            var info = new ImportedGeometryInfo(Stored("stone.obj"), IOSettingsPresets.GeometryImportSettingsPresets[0].Settings) { Scale = 512.0f, Name = "Rock" };
            var model = new ImportedGeometry();

            worked.Level.Settings.ImportedGeometryUpdate(model, info);
            worked.Workspace.Get<ImportedGeometryFiles>().AddLoaded(model).Dispose();
            Assert.AreEqual(worked.Save(), edited.Save());

            Assert.AreEqual(OutcomeKind.Done, Apply(edited, Add(LevelFileKind.ImportedGeometry, "stone2.obj") with { Scale = 1024.0f }).Kind);

            LevelFile[] files = [.. edited.Extension.Read()!.Files.Where(static file => file.Kind == LevelFileKind.ImportedGeometry)];

            Assert.AreEqual(("Rock", 512.0f, model.LoadedModel!.TotalTriangles), (files[0].Name, files[0].Scale, files[0].TriangleCount));
            Assert.AreEqual(("stone2", 1024.0f, files[0].TriangleCount), (files[1].Name, files[1].Scale, files[1].TriangleCount));
            Assert.IsTrue(files[0].TriangleCount > 0);
            Assert.AreNotEqual(Vector3.Zero, files[0].Size);
            Assert.AreEqual(files[0].Size * 2.0f, files[1].Size);
            Assert.IsTrue(edited.Extension.Read()!.Files.Where(static file => file.Kind != LevelFileKind.ImportedGeometry).All(static file => (file.Name, file.Scale, file.TriangleCount, file.Size) == default));
        });

    [TestMethod]
    public void AModelComesWithItsFirstObject_AsOneStep()
        => StaUiThread.Run(() =>
        {
            CreateModel("stone.obj");

            using LevelEditRig rig = CreateRig();
            string before = rig.Save();
            var id = ObjectId.CreateNew();

            WaitFor(rig.Edits.RunGroupAsync("Place model", async () =>
            {
                Assert.AreEqual(OutcomeKind.Done, (await rig.Edits.ApplyAsync(new LevelEdit("Add model", [Add(LevelFileKind.ImportedGeometry, "stone.obj")]))).Kind);

                var stone = new AddObject(LevelObjectKind.ImportedGeometry, rig.IdOf(rig.Hall), rig.Hall.WorldPos) { Id = id, GeometryFile = PathOf("stone.obj") };
                LevelEditOutcome placed = await rig.Edits.ApplyAsync(new LevelEdit("Place", [stone]));

                Assert.AreEqual(OutcomeKind.Done, placed.Kind, placed.Reason);
            }));

            ImportedGeometryInstance instance = rig.Hall.Objects.OfType<ImportedGeometryInstance>().Single();

            Assert.AreSame(rig.Level.Settings.ImportedGeometries.Single(), instance.Model);
            rig.Workspace.Undo.Undo();
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
            Assert.AreEqual(before, rig.Save());
        });

    [TestMethod]
    public void AModelThatCannotComeInIsRefused()
        => StaUiThread.Run(() =>
        {
            CreateModel("stone.obj");
            CreateModel("other.obj");
            File.WriteAllText(PathOf("broken.obj"), "no model");

            using LevelEditRig rig = CreateRig();

            Assert.AreEqual(OutcomeKind.Done, Apply(rig, Add(LevelFileKind.ImportedGeometry, "stone.obj")).Kind);

            string before = rig.Save();

            foreach ((AddLevelFile change, string reason) in new[]
            {
                (Add(LevelFileKind.ImportedGeometry, "stone.obj"), "already"),
                (Add(LevelFileKind.ImportedGeometry, "st\u5BA4ne.obj"), "characters"),
                (Add(LevelFileKind.ImportedGeometry, "broken.obj"), "could not be read"),
                (Add(LevelFileKind.ImportedGeometry, "gone.obj"), "could not be read"),
                (Add(LevelFileKind.ImportedGeometry, "stone.obj") with { Preset = "Another" }, "Normal scale to TR scale"),
                (Add(LevelFileKind.Texture, "b.png") with { Preset = "Normal scale to TR scale" }, "Only a model"),
                (Add(LevelFileKind.Texture, "b.png") with { Scale = 2.0f }, "Only a model has a scale and a name."),
                (Add(LevelFileKind.Wad, "b.wad2") with { Name = "Rock" }, "Only a model has a scale and a name."),
                (Add(LevelFileKind.ImportedGeometry, "other.obj") with { Scale = 0.0f }, "The scale of a model is a number above 0."),
                (Add(LevelFileKind.ImportedGeometry, "other.obj") with { Scale = float.NaN }, "The scale of a model is a number above 0."),
                (Add(LevelFileKind.ImportedGeometry, "other.obj") with { Name = " " }, "A model needs a name.")
            })
            {
                LevelEditOutcome outcome = Apply(rig, change);

                Assert.AreEqual(OutcomeKind.Refused, outcome.Kind, change.Path);
                StringAssert.Contains(outcome.Reason, reason);
                Assert.AreEqual(before, rig.Save());
            }
        });

    [TestMethod]
    public void AReplacedTextureStaysOnTheFaces_AndARemovedOneGoes()
    {
        using LevelEditRig rig = CreateRig();
        LevelTexture texture = rig.Level.Settings.Textures[0];
        Sector sector = rig.Hall.Sectors[2, 2];
        var area = new TextureArea { Texture = texture, TexCoord1 = new(0, 64), TexCoord2 = new(64, 64), TexCoord3 = new(64, 0) };

        sector.SetFaceTexture(SectorFace.Floor, area);
        rig.Workspace.Picks.SelectTexture(area);
        rig.Workspace.Document.MarkSaved();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ReplaceLevelFile(LevelFileKind.Texture, PathOf("a.png"), PathOf("b.png"))).Kind);
        Assert.AreSame(texture, sector.GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreEqual((PathOf("b.png"), 128), (rig.Extension.Read()!.Files.Single(static file => file.Kind == LevelFileKind.Texture).FileName, texture.Image.Width));

        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new RemoveLevelFile(LevelFileKind.Texture, PathOf("b.png"))).Kind);
        Assert.IsNull(sector.GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsNull(rig.Workspace.Picks.Texture.Texture, "Nobody can paint with it any more.");

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        Assert.AreSame(texture, sector.GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void AMissingFileIsNamedAndCanBeReplaced()
    {
        using LevelEditRig rig = CreateRig();

        File.Delete(PathOf("a.xml"));
        rig.Level.Settings.SoundCatalogs[0].Reload(rig.Level.Settings);

        LevelFile missing = rig.Extension.Read()!.Files.Single(static file => file.Problem is not null);

        Assert.AreEqual((LevelFileKind.SoundCatalog, PathOf("a.xml")), (missing.Kind, missing.FileName));
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ReplaceLevelFile(missing.Kind, missing.FileName, PathOf("b.xml"))).Kind);
        Assert.IsTrue(rig.Extension.Read()!.Files.All(static file => file.Problem is null));
    }

    [TestMethod]
    public void AWadGivesTheLevelItsEngine_AndTheUserIsTold()
    {
        using var rig = new LevelEditRig();
        List<string> told = [];

        rig.Services.GetRequiredService<IMessenger>().Register<NotificationPostedMessage>(told, static (list, message) => ((List<string>)list).Add(message.Text));
        rig.Level.Settings.Wads.Clear();

        string before = rig.Save();
        LevelChange add = Add(LevelFileKind.Wad, "b.wad2");

        Assert.AreEqual(OutcomeKind.Done, rig.Edits.CheckAsync(new LevelEdit("Try", [add])).Result.Kind);
        Assert.AreEqual(0, told.Count, "A trial tells nobody.");

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(add).Kind);
        Assert.AreEqual("TombEngine", rig.Extension.Read()!.Engine);
        StringAssert.Contains(told.Single(), "Game version was changed to TombEngine");
        CollectionAssert.Contains(rig.Extension.Read()!.Setup.IncludedSounds!.ToArray(), 300 + 'b');

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void AFileIsMovedToAPlaceAmongThoseThatExtensionsSee()
    {
        using LevelEditRig rig = CreateRig();

        rig.Level.Settings.Textures.Insert(0, new LevelTexture());
        rig.Apply(Add(LevelFileKind.Texture, "b.png"), Add(LevelFileKind.Texture, "c.png"));
        Assert.AreEqual("a b c", Textures());

        rig.Apply(new MoveLevelFile(LevelFileKind.Texture, PathOf("a.png"), 2));
        Assert.AreEqual("b c a", Textures());

        rig.Apply(new MoveLevelFile(LevelFileKind.Texture, PathOf("a.png"), 0));
        Assert.AreEqual("a b c", Textures());
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(new MoveLevelFile(LevelFileKind.Texture, PathOf("a.png"), 0)).Kind);
        Assert.AreEqual(4, rig.Level.Settings.Textures.Count);

        string Textures()
            => string.Join(" ", rig.Extension.Read()!.Files.Where(static file => file.Kind == LevelFileKind.Texture).Select(static file => Path.GetFileNameWithoutExtension(file.FileName)));
    }

    [TestMethod]
    public void WhatIsNotPossibleIsRefusedAndNothingChanges()
    {
        using LevelEditRig rig = CreateRig();
        string before = rig.Save();

        (string Why, LevelChange[] Changes)[] refused =
        [
            ("could not be read", [Add(LevelFileKind.Texture, "broken.png")]),
            ("could not be read", [Add(LevelFileKind.Wad, "gone.wad2")]),
            ("could not be read", [new ReplaceLevelFile(LevelFileKind.SoundCatalog, PathOf("a.xml"), PathOf("gone.xml"))]),
            ("already", [Add(LevelFileKind.Texture, "a.png")]),
            ("already", [Add(LevelFileKind.Texture, "b.png"), Add(LevelFileKind.Texture, "b.png")]),
            ("needs its full path", [new AddLevelFile(LevelFileKind.Texture, "b.png")]),
            ("does not use", [new RemoveLevelFile(LevelFileKind.Wad, PathOf("a.wad2"))]),
            ("does not use", [new ReplaceLevelFile(LevelFileKind.Texture, PathOf("c.png"), PathOf("b.png"))]),
            ("from 0 to 1", [Add(LevelFileKind.Texture, "b.png") with { Index = 2 }]),
            ("from 0 to 0", [new MoveLevelFile(LevelFileKind.Texture, PathOf("a.png"), 1)]),
            ("this kind", [new RemoveLevelFile(LevelFileKind.Font, PathOf("a.png"))]),
            ("another file", [new ChangeSetup(new() { GameDirectory = new("$(LevelDirectory)/Sub") }), new AddLevelFile(LevelFileKind.Texture, "$(GameDirectory)/b.png")])
        ];

        foreach ((string why, LevelChange[] changes) in refused)
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((RefusalKind.NotPossible, changes.Length - 1), (outcome.Refusal, outcome.RefusedChange), why);
            StringAssert.Contains(outcome.Reason, why);
            Assert.AreEqual(before, rig.Save(), why);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public async Task TheFilesAreReadInTheBackground_AndTheEditKnowsItsLevel()
    {
        using LevelEditRig rig = CreateRig();
        var thread = new WaitingDispatcher();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
        var edit = new LevelEdit("Add", [Add(LevelFileKind.Texture, "b.png")]);

        Task<LevelEditOutcome> adding = edits.ApplyAsync(edit);

        thread.Run();
        Assert.IsFalse(adding.IsCompleted, "The picture is read elsewhere, and the edit comes back to the UI thread.");
        await thread.RunUntilDoneAsync(adding);
        Assert.AreEqual((OutcomeKind.Done, 2), ((await adding).Kind, rig.Level.Settings.Textures.Count));

        // The user works on while the next one is read, and the edit is for the level that it saw.
        Task<LevelEditOutcome> late = edits.ApplyAsync(new LevelEdit("Add", [Add(LevelFileKind.Texture, "c.png")]) { ExpectedRevision = rig.Extension.Revision });

        thread.Run();
        rig.Workspace.Document.MarkChanged();
        await thread.RunUntilDoneAsync(late);
        Assert.AreEqual(RefusalKind.Changed, (await late).Refusal);

        using var cancelled = new CancellationTokenSource();
        Task<LevelEditOutcome> given = edits.ApplyAsync(new LevelEdit("Add", [Add(LevelFileKind.Texture, "c.png")]), cancelled.Token);

        thread.Run();
        cancelled.Cancel();
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => thread.RunUntilDoneAsync(given));
        Assert.AreEqual(2, rig.Level.Settings.Textures.Count);
    }

    [TestMethod]
    [DataRow(LevelFileKind.Texture, "b.png", false, DisplayName = "Texture, saved elsewhere")]
    [DataRow(LevelFileKind.Texture, "b.png", true, DisplayName = "Texture, saved for the first time")]
    [DataRow(LevelFileKind.Wad, "b.wad2", false, DisplayName = "Wad, saved elsewhere")]
    [DataRow(LevelFileKind.SoundCatalog, "b.xml", false, DisplayName = "Sound catalog, saved elsewhere")]
    public async Task ALevelThatIsSavedWhileTheFileIsRead_FindsTheFile(LevelFileKind kind, string name, bool isFirstSave)
    {
        using LevelEditRig rig = CreateRig();
        LevelSettings settings = rig.Level.Settings;
        var thread = new WaitingDispatcher();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);

        if (isFirstSave)
            settings.LevelFilePath = null;

        Task<LevelEditOutcome> adding = edits.ApplyAsync(new LevelEdit("Add", [Add(kind, name)]));

        // What a save does with the settings.
        await thread.RunNextAsync();
        LevelFileMove.Apply(settings, Path.Combine(isFirstSave ? _folder : PathOf("Other"), "level.prj2"));

        Assert.AreEqual(OutcomeKind.Done, (await thread.RunUntilDoneAsync(adding)).Kind);

        // The level has other settings since the edit.
        settings = rig.Level.Settings;

        string[] paths = [.. settings.Textures.Select(static file => file.Path).Concat(settings.Wads.Select(static file => file.Path)).Concat(settings.SoundCatalogs.Select(static file => file.Path)).Where(path => !string.IsNullOrEmpty(path) && path.EndsWith(name, StringComparison.Ordinal))];

        Assert.AreEqual(PathOf(name), settings.MakeAbsolute(paths.Single()));
        StringAssert.StartsWith(paths.Single(), LevelSettings.VariableBegin, "The path is stored as in the level that was saved.");
    }

    [TestMethod]
    public async Task AnotherLevelThatOpensWhileTheFileIsRead_GetsNothing()
    {
        using LevelEditRig rig = CreateRig();
        var thread = new WaitingDispatcher();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
        Task<LevelEditOutcome> adding = edits.ApplyAsync(new LevelEdit("Add", [Add(LevelFileKind.Texture, "b.png")]));
        Level other = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        await thread.RunNextAsync();
        rig.Services.GetRequiredService<ILevelSessionHost>().Open(other);

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NothingOpen), ((await thread.RunUntilDoneAsync(adding)).Kind, (await adding).Refusal));
        Assert.AreEqual(0, other.Settings.Textures.Count);
    }

    [TestMethod]
    public void AWadThatIsAddedAgain_BringsItsCatalogOnce()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using LevelEditRig rig = CreateRig();
            LevelSettings settings = rig.Level.Settings;
            ReferencedSoundCatalog known = settings.SoundCatalogs[0];

            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, Stored("b.xml")));

            // The path of a file that the user picks can be written in another way.
            _ = rig.Workspace.Get<LevelWadFiles>().Add(UndoTestSupport.Owner, [PathOf("A.WAD2"), Stored("c.wad2")]);

            Assert.AreEqual(3, settings.SoundCatalogs.Count, string.Join(", ", settings.SoundCatalogs.Select(static catalog => catalog.Path)));
            StringAssert.EndsWith(settings.SoundCatalogs[0].Path, "c.xml");
            Assert.AreSame(known, settings.SoundCatalogs[1]);
        });

    // Off the UI thread the files are read there, so the edit does not end at once.
    private static LevelEditOutcome Apply(LevelEditRig rig, LevelChange change)
    {
        Task<LevelEditOutcome> applied = rig.Edits.ApplyAsync(new LevelEdit("Change files", [change]));

        WaitFor(applied);

        return applied.Result;
    }

    private void CreateModel(string name)
    {
        File.WriteAllText(PathOf("stone.mtl"), "newmtl Stone\nmap_Kd a.png\n");
        File.WriteAllText(PathOf(name), "mtllib stone.mtl\no Triangle\nusemtl Stone\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
    }

    private static void WaitFor(Task task)
    {
        while (!task.IsCompleted)
            ShownView.Pump();

        task.GetAwaiter().GetResult();
    }

    // A level with a file, a texture and a sound catalog.
    private LevelEditRig CreateRig()
    {
        var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        LevelSettings settings = rig.Level.Settings;

        settings.LevelFilePath = PathOf("level.prj2");
        settings.GameDirectory = "$(LevelDirectory)";
        settings.Textures.Add(new LevelTexture(settings, Stored("a.png")));
        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, Stored("a.xml")));

        return rig;
    }

    private AddLevelFile Add(LevelFileKind kind, string name)
        => new(kind, PathOf(name));

    private string PathOf(string name)
        => Path.Combine(_folder, name);

    // As the file dialogs of the editor give it.
    private static string Stored(string name)
        => LevelSettings.VariableCreate(VariableType.LevelDirectory) + Path.DirectorySeparatorChar + name;
}
