using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.IO;
using TombEditor.Rooms;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Level files group: the claim of the File commands of the menu but the builds, and the steps that they run after their dialogs (<see cref="LevelFileServices"/>).
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelFileCommandTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "te-level-files-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void TheGroupClaimsTheFileCommandsButTheBuilds()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<LevelFilesCommandContributor>(rig, ["NewLevel", "OpenLevel", "SaveLevel", "SaveLevelAs", "ImportPrj", "ConvertLevelToTombEngine"]);
        });
    }

    [TestMethod]
    public void ALevelThatIsSavedToANewFileHasThatFile_WhichJoinsTheRecentFilesOnce()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();
            LevelFileServices files = FilesOf(workspace, recent);

            workspace.Document.MarkChanged();
            files.WriteTo(cellar);

            Assert.IsTrue(File.Exists(cellar));
            Assert.AreEqual(cellar, workspace.Level.Settings.LevelFilePath);
            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { cellar }, recent.Files);

            workspace.Document.MarkChanged();
            files.WriteTo(cellar);

            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { cellar }, recent.Files, "A save to its own file adds nothing.");
        });
    }

    [TestMethod]
    public void ExtensionsSeeTheChangesAndTheSavesInTheirOrder()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var history = workspace.Get<ILevelHistory>();
            var names = workspace.Get<RoomNames>();

            names.Rename(workspace.Room, "Entrance");
            string rename = workspace.Undo.Bridge.NextUndoDescription!;

            var level = workspace.Get<IOpenLevel>();
            (string? File, bool HasUnsavedChanges)? saved = null;
            level.Saved += _ =>
            {
                saved = (level.FileName, level.Read()!.HasUnsavedChanges);

                return Task.CompletedTask;
            };

            FilesOf(workspace, new RecordedRecentLevelFiles()).WriteTo(cellar);
            SurfaceRig.Pump();

            Assert.AreEqual((cellar, false), saved);
            Assert.AreEqual((0, false), (history.EntriesSinceSave.Count, history.HasUnsavedChanges));

            workspace.Undo.Undo();
            workspace.Undo.Redo();
            names.Rename(workspace.Room, "Hall");

            (LevelHistoryKind Kind, string Title)[] sinceSave = [(LevelHistoryKind.Undone, rename), (LevelHistoryKind.Redone, rename), (LevelHistoryKind.Changed, rename)];

            CollectionAssert.AreEqual(sinceSave, history.EntriesSinceSave.Select(static entry => (entry.Kind, entry.Title)).ToArray());
            CollectionAssert.AreEqual(
                (object[])[(LevelHistoryKind.Changed, rename), (LevelHistoryKind.Saved, cellar), .. sinceSave],
                history.Entries.Select(static entry => (entry.Kind, entry.Title)).ToArray());
            Assert.IsTrue(history.HasUnsavedChanges);

            workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

            Assert.AreEqual(0, history.Entries.Count, "Another level has a history of its own.");
        });
    }

    [TestMethod]
    public void ALevelThatIsSavedToAnotherFolderStillFindsItsFiles()
    {
        string levels = Path.Combine(_folder, "levels");
        string catalog = Path.Combine(_folder, "sounds.xml");

        Directory.CreateDirectory(levels);
        File.WriteAllText(catalog, "sounds");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = FilesOf(workspace, new RecordedRecentLevelFiles());
            LevelSettings settings = workspace.Level.Settings;

            settings.SoundCatalogs.Clear();

            // The editor adds a file to a level without a file of its own with its full path.
            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, settings.MakeRelative(catalog, VariableType.LevelDirectory)));

            foreach (string file in new[] { Path.Combine(_folder, "Cellar.prj2"), Path.Combine(levels, "Cellar.prj2") })
            {
                files.WriteTo(file);

                LevelSettings saved = Read(file).Settings;

                StringAssert.StartsWith(saved.SoundCatalogs[0].Path, LevelSettings.VariableCreate(VariableType.LevelDirectory));
                Assert.AreEqual(catalog, saved.MakeAbsolute(saved.SoundCatalogs[0].Path));
            }
        });
    }

    [TestMethod]
    public void ASaveReplacesAFileThatSomethingElseWrote()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = FilesOf(workspace, new RecordedRecentLevelFiles());

            files.WriteTo(cellar);
            File.WriteAllText(cellar, "the work of another program");
            files.WriteTo(cellar);

            Assert.AreNotEqual("the work of another program", File.ReadAllText(cellar));
        });
    }

    [TestMethod]
    public void AnOpenedLevelTakesThePlaceOfTheOpenOne_WithoutUnsavedChanges_AndJoinsTheRecentFiles()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();
            LevelFileServices files = FilesOf(workspace, recent);
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            workspace.Document.MarkChanged();

            Assert.AreEqual(0, files.Install(level, cellar).Count);
            Assert.AreSame(level, workspace.Level);
            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { cellar }, recent.Files);

            files.CreateLevel(TRVersion.Game.TR2);

            Assert.AreEqual(TRVersion.Game.TR2, workspace.Level.Settings.GameVersion);
            Assert.IsNull(workspace.Level.KnownFile, "A new level has no file.");
        });
    }

    [TestMethod]
    [DataRow(7)]
    [DataRow(19)]
    public void ALevelForAnEngineThatTheEditorDoesNotKnowCannotBeOpened(int number)
    {
        string path = Path.Combine(_folder, "Cellar.prj2");
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Settings.GameVersion = (TRVersion.Game)number;
        Prj2Writer.SaveToPrj2(path, level);

        string? reason = LevelFileServices.GetIncompatibility(Read(path));

        Assert.AreEqual(LevelFileServices.UnknownGameVersionMessage((TRVersion.Game)number), reason);
        StringAssert.Contains(reason, $"(number {number})");
    }

    [TestMethod]
    public void AReadOnlyLevelIsNeverSaved()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();

            workspace.Level.Settings.HasUnknownData = true;

            var refused = Assert.ThrowsException<CommandRefusedException>(() => FilesOf(workspace, new RecordedRecentLevelFiles()).WriteTo(cellar));

            Assert.AreEqual(LevelFileServices.ReadOnlyMessage, refused.Message);
            Assert.IsFalse(File.Exists(cellar));
        });
    }

    [TestMethod]
    public void ALevelWithADamagedFileOpensWithAWarning_AndCanStillBeSaved()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices services = FilesOf(workspace, new RecordedRecentLevelFiles());
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            Assert.AreEqual(0, services.Install(level, cellar).Count);

            level.HasDamagedData = true;

            Assert.AreEqual(LevelFileServices.DamagedWarning, services.Install(level, cellar).Single());

            services.WriteTo(cellar);
            Assert.IsTrue(File.Exists(cellar));
        });
    }

    [TestMethod]
    public void DataOfAnExtensionThatDoesNotRunIsNamedOnce_AndKept()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using ServiceProvider extensions = new ServiceCollection()
                .AddSingleton(new ExtensionEnvironment("TombEditor", "Tomb Editor", Path.Combine(_folder, "No extensions"), _folder, static () => "en"))
                .AddSingleton(new Mock<IExtensionMessages>().Object).AddSingleton(new Mock<IExtensionSettings>().Object).AddExtensionHosting().BuildServiceProvider();
            using var workspace = Workspace.Create();
            var notice = new MissingExtensionNotice(extensions.GetRequiredService<ExtensionHost>(), new LocalizationService(AppLocalization.CreateEnglish()));
            LevelFileServices services = ActivatorUtilities.CreateInstance<LevelFileServices>(workspace.Get<LevelSession>().Services, new RecordedRecentLevelFiles(), notice);
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Room Notes", 1, new byte[] { 1 })).With(new ExtensionPart("sample.nameless", string.Empty, 1, default));
            level.HasDamagedData = true;

            CollectionAssert.AreEqual(
                new[] { LevelFileServices.DamagedWarning, "This file holds data of extensions that are not running: Room Notes, sample.nameless.\nThe data is kept when you save, but the extensions do not see what you change." },
                services.Install(level, cellar).ToArray());

            services.WriteTo(cellar);

            Level again = Read(cellar);

            CollectionAssert.AreEqual(new[] { "sample.notes", "sample.nameless" }, again.ExtensionParts.Parts.Select(static part => part.Id).ToArray());
            Assert.AreEqual(0, services.Install(again, cellar).Count, "The user knows it.");
            StringAssert.Contains(again.LoadWarnings!.Single(), "Room Notes, sample.nameless", "An extension can still read it.");
            Assert.AreEqual(1, services.Install(again, Path.Combine(_folder, "Attic.prj2")).Count);
        });
    }

    [TestMethod]
    public void AnOldLevelWithGhostBlocksOnDiagonalWallsOpensWithAMessageThatNamesTheirSectors()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];

        room.Sectors[4, 5].Type = SectorType.Wall;
        room.Sectors[4, 5].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.Sectors[4, 5].Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        room.AddObject(level, new GhostBlockInstance { SectorPosition = new VectorInt2(4, 5), Floor = new SectorSurface { XpZn = Level.FullClickHeight } });
        Prj2Writer.SaveToPrj2(cellar, level);

        // An old file does not have the chunk of such a ghost block. Here it has a name that no version knows.
        byte[] file = File.ReadAllBytes(cellar);
        file[file.AsSpan().IndexOf("TeGhostDiag"u8)] = (byte)'X';
        File.WriteAllBytes(cellar, file);

        Level opened = Read(cellar);

        StringAssert.Contains(opened.RepairMessage, room.Name + " [4, 5]");
        Assert.IsFalse(opened.Rooms[0].Sectors[4, 5].GhostBlock.HasOffsets);
    }

    [TestMethod]
    public void AnOldLevelIsImported_AndSavedBesideItsFile_WhichStaysAsItWas()
    {
        string old = Path.Combine(_folder, "Tomb.prj");
        string saved = Path.ChangeExtension(old, ".prj2");

        OldLevelFile.Write(old);

        byte[] content = File.ReadAllBytes(old);

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = FilesOf(workspace, new RecordedRecentLevelFiles());

            files.InstallImported(PrjLoader.LoadFromPrj(old, string.Empty, true, false, new RecordedProgress(), CancellationToken.None));

            Assert.AreEqual(1, workspace.Level.ExistingRooms.Count);
            Assert.AreEqual(TRVersion.Game.TR4, workspace.Level.Settings.GameVersion);
            Assert.AreEqual(OldLevelFile.RoomName, workspace.Level.Rooms[0].Name);
            Assert.AreEqual(OldLevelFile.RoomSize, workspace.Level.Rooms[0].NumXSectors);
            Assert.IsFalse(File.Exists(saved), "Only a save writes the new file.");

            files.WriteTo(saved);

            Assert.AreEqual(saved, workspace.Level.Settings.LevelFilePath);
            Assert.AreEqual(OldLevelFile.RoomName, Read(saved).Rooms[0].Name);
            CollectionAssert.AreEqual(content, File.ReadAllBytes(old));
        });
    }

    [TestMethod]
    public void AnImportKnowsThatALevelBesideTheOldFileIsAnotherOne_UntilItIsSavedThere()
    {
        string old = Path.Combine(_folder, "Tomb.prj");
        string existing = Path.ChangeExtension(old, ".prj2");

        OldLevelFile.Write(old);
        File.WriteAllText(existing, "the work of the user");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = FilesOf(workspace, new RecordedRecentLevelFiles());

            files.InstallImported(PrjLoader.LoadFromPrj(old, string.Empty, true, false, new RecordedProgress(), CancellationToken.None));

            Assert.IsTrue(files.IsFileOfAnotherLevel(existing), "The save asks before it replaces the file.");

            files.WriteTo(existing);

            Assert.IsFalse(files.IsFileOfAnotherLevel(existing));
        });
    }

    [TestMethod]
    public void ALevelThatGotTheNameOfAnotherFile_AsksBeforeItReplacesThatFile()
    {
        string own = Path.Combine(_folder, "Own.prj2");
        string other = Path.Combine(_folder, "Other.prj2");

        File.WriteAllText(other, "the work of the user");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = FilesOf(workspace, new RecordedRecentLevelFiles());

            files.WriteTo(own);

            Assert.IsFalse(files.IsFileOfAnotherLevel(own));
            Assert.IsFalse(files.IsFileOfAnotherLevel(Path.Combine(_folder, ".", "Own.prj2")), "The same file, written in another way.");
            Assert.IsFalse(files.IsFileOfAnotherLevel(Path.Combine(_folder, "New.prj2")), "There is nothing to lose.");
            Assert.IsTrue(files.IsFileOfAnotherLevel(other), "As after another file was chosen in the level settings.");
        });
    }

    [TestMethod]
    public void AnImportReportsTheFilesThatAreMissing_AndReadsTheLevelWithoutThem()
    {
        string old = Path.Combine(_folder, "Tomb.prj");
        var progress = new RecordedProgress();

        OldLevelFile.Write(old, "lost-walls.tga", "lost-objects.wad");

        Level level = PrjLoader.LoadFromPrj(old, string.Empty, true, false, progress, CancellationToken.None);

        foreach (string name in new[] { "lost-walls.tga", "lost-objects.wad", "lost-objects.sfx" })
            Assert.AreEqual(1, progress.Problems.Count(problem => problem.Contains(name, StringComparison.OrdinalIgnoreCase)), name + ": " + string.Join(" | ", progress.Problems));

        Assert.AreEqual(OldLevelFile.RoomName, level.Rooms[0].Name);
    }

    private static LevelFileServices FilesOf(Workspace workspace, RecordedRecentLevelFiles recent)
        => ActivatorUtilities.CreateInstance<LevelFileServices>(workspace.Get<LevelSession>().Services, recent);

    private static Level Read(string path)
        => Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None, new Prj2Loader.Settings());

    // Keeps the warnings of an import, and a question about a file that cannot be loaded as the name of the file.
    private sealed class RecordedProgress : IProgressReporter
    {
        public HashSet<string> Problems { get; } = [];

        public void ReportWarn(string message) => Problems.Add(message);

        public void ReportInfo(string message)
        {
        }

        public void ReportProgress(float progress, string message)
        {
        }

        public void RaiseDialog(IDialogDescription description) => Problems.Add(UnloadableResource.Describe(description));
    }
}
