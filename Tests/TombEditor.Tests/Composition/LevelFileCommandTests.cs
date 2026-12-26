using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Level files group: the claim of the File commands of the menu but the builds, and the commands that reach the level file without a dialog (<c>level.new</c>, <c>level.open</c>, <c>level.import</c> and <c>level.save</c>): the work of the user is never dropped unless the agent says so, a file
/// is written only where the agent says and replaced only when it says so, and each answer reads the level back with the path of its file.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelFileCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(LevelFileCommandIds.New, CommandKind.Action, "LevelFiles.New"),
        new(LevelFileCommandIds.Open, CommandKind.Action, "LevelFiles.Open"),
        new(LevelFileCommandIds.Import, CommandKind.Action, "LevelFiles.Import"),
        new(LevelFileCommandIds.Save, CommandKind.Action, "LevelFiles.Save")
    ];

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
    public void TheCoresOfTheGroupAreActionsWithTheirEnglishTexts_AndTheGroupClaimsTheFileCommandsButTheBuilds()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            InteractiveClaim.Verify<LevelFilesCommandContributor>(rig, ["NewLevel", "OpenLevel", "SaveLevel", "SaveLevelAs", "ImportPrj", "ConvertLevelToTombEngine"]);
        });
    }

    [TestMethod]
    public void SaveAsWritesTheLevelWhereTheAgentSays_WhichBecomesItsFile_AndReplacesAnotherFileOnlyWithOverwrite()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");
        string attic = Path.Combine(_folder, "Attic.prj2");

        File.WriteAllText(attic, "the work of the user");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();

            workspace.Document.MarkChanged();

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Save, "{}").Outcome, "A level that was never saved needs a path.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Save, WithPath("Cellar.prj2")).Outcome, "A relative path is refused.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Save, WithPath(Path.ChangeExtension(cellar, ".prj"))).Outcome, "Only a .prj2 file is a level file.");

            LevelFileResult saved = Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            Assert.IsTrue(File.Exists(cellar));
            Assert.AreEqual(cellar, saved.Level.Paths.Level, "The answer reads the level back with its new file.");
            Assert.AreEqual(cellar, workspace.Level.Settings.LevelFilePath);
            Assert.IsFalse(saved.Level.UnsavedChanges);
            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { cellar }, recent.Files, "A level saved to a new file joins the recent files, as Save as of the menu does.");

            CommandRunResult refused = Run(workspace, recent, LevelFileCommandIds.Save, WithPath(attic));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
            StringAssert.Contains(refused.Message, "overwrite");
            Assert.AreEqual("the work of the user", File.ReadAllText(attic), "Another file is not replaced unless the agent says so.");

            workspace.Document.MarkChanged();

            Assert.AreEqual(cellar, Completed(Run(workspace, recent, LevelFileCommandIds.Save, "{}")).Level.Paths.Level, "Without a path the level is saved to its own file.");
            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            Assert.AreEqual(cellar, Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(cellar))).Level.Paths.Level, "Its own file needs no overwrite.");
            Assert.AreEqual(attic, Completed(Run(workspace, recent, LevelFileCommandIds.Save, "{\"path\": " + JsonSerializer.Serialize(attic) + ", \"overwrite\": true}")).Level.Paths.Level);
            Assert.AreNotEqual("the work of the user", File.ReadAllText(attic));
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
            var recent = new RecordedRecentLevelFiles();
            LevelSettings settings = workspace.Level.Settings;

            settings.SoundCatalogs.Clear();

            // The editor adds a file to a level without a file of its own with its full path.
            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, settings.MakeRelative(catalog, VariableType.LevelDirectory)));

            foreach (string file in new[] { Path.Combine(_folder, "Cellar.prj2"), Path.Combine(levels, "Cellar.prj2") })
            {
                _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(file)));

                LevelSettings saved = Prj2Loader.LoadFromPrj2(file, null, CancellationToken.None, new Prj2Loader.Settings()).Settings;

                StringAssert.StartsWith(saved.SoundCatalogs[0].Path, LevelSettings.VariableCreate(VariableType.LevelDirectory));
                Assert.AreEqual(catalog, saved.MakeAbsolute(saved.SoundCatalogs[0].Path));
            }
        });
    }

    [TestMethod]
    public void AnAgentReplacesAFileThatSomethingElseWroteOnlyWhenItSaysSo()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();

            _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            foreach (string json in new[] { "{}", WithPath(cellar) })
            {
                _ = Completed(Run(workspace, recent, LevelFileCommandIds.Open, WithPath(cellar)));
                File.WriteAllText(cellar, "the work of another program");

                CommandRunResult refused = Run(workspace, recent, LevelFileCommandIds.Save, json);

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
                StringAssert.Contains(refused.Message, "replaceChangedFile");
                Assert.AreEqual("the work of another program", File.ReadAllText(cellar));

                _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, "{\"replaceChangedFile\": true}"));
                Assert.AreNotEqual("the work of another program", File.ReadAllText(cellar));
                _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, "{}"));
            }

            File.Delete(cellar);
            _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, "{}"));
            Assert.IsTrue(File.Exists(cellar), "A file that is gone is written again.");
        });
    }

    [TestMethod]
    public void SaveOfTheMenuReplacesAFileThatSomethingElseWrote()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileServices files = workspace.Get<LevelFileServices>();

            files.WriteTo(cellar);
            File.WriteAllText(cellar, "the work of another program");
            files.WriteTo(cellar);

            Assert.AreNotEqual("the work of another program", File.ReadAllText(cellar));
        });
    }

    [TestMethod]
    public void NewAndOpenRefuseToDropUnsavedChanges_UntilTheAgentSaysTheUserAgreed()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();

            workspace.Level.Rooms[0].Name = "Saved hall";
            _ = Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            Level worked = workspace.Level;

            worked.Rooms[0].Name = "Unsaved hall";
            workspace.Document.MarkChanged();

            foreach ((string id, string json) in new[] { (LevelFileCommandIds.New, "{}"), (LevelFileCommandIds.Open, WithPath(cellar)) })
            {
                CommandRunResult refused = Run(workspace, recent, id, json);

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, id);
                StringAssert.Contains(refused.Message, "Ask the user", id + " tells the agent to ask the user.");
                Assert.AreSame(worked, workspace.Level, id + " kept the level of the user.");
                Assert.IsTrue(workspace.Document.HasUnsavedChanges, id);
            }

            LevelFileResult opened = Completed(Run(workspace, recent, LevelFileCommandIds.Open, "{\"path\": " + JsonSerializer.Serialize(cellar) + ", \"discardUnsavedChanges\": true}"));

            Assert.AreNotSame(worked, workspace.Level);
            Assert.AreEqual("Saved hall", workspace.Level.Rooms[0].Name, "The file was read.");
            Assert.AreEqual(cellar, opened.Level.Paths.Level);
            Assert.IsFalse(opened.Level.UnsavedChanges);
            Assert.AreEqual(0, opened.Warnings.Count);
            CollectionAssert.AreEqual(new[] { cellar, cellar }, recent.Files, "An opened level joins the recent files.");

            // Nothing is unsaved now, so a new level needs no permission.
            LevelFileResult created = Completed(Run(workspace, recent, LevelFileCommandIds.New, "{\"gameVersion\": \"tR4\"}"));

            Assert.AreEqual(TRVersion.Game.TR4, created.Level.Engine);
            Assert.AreEqual(TRVersion.Game.TR4, workspace.Level.Settings.GameVersion);
            Assert.IsNull(created.Level.Paths.Level, "A new level has no file.");
            Assert.AreEqual(1, created.Level.Rooms);
        });
    }

    [TestMethod]
    public void OpenRefusesWhatIsNotALevelFile_AndKeepsTheLevel()
    {
        string notes = Path.Combine(_folder, "Notes.txt");
        string broken = Path.Combine(_folder, "Broken.prj2");

        File.WriteAllText(notes, "notes");
        File.WriteAllText(broken, "not a level");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();
            Level level = workspace.Level;

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Open, WithPath(notes)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Open, WithPath(Path.Combine(_folder, "Missing.prj2"))).Outcome);

            CommandRunResult unreadable = Run(workspace, recent, LevelFileCommandIds.Open, WithPath(broken));

            Assert.AreEqual(CommandRunOutcome.Failed, unreadable.Outcome);
            Assert.AreSame(level, workspace.Level);
            Assert.AreEqual(0, recent.Files.Count);
        });
    }

    [TestMethod]
    [DataRow(7)]
    [DataRow(19)]
    public void ALevelForAnEngineThatTheEditorDoesNotKnowIsRefused_AndKeepsTheLevel(int number)
    {
        string newer = SaveWithNumber(number);

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();
            Level level = workspace.Level;

            CommandRunResult refused = Run(workspace, recent, LevelFileCommandIds.Open, WithPath(newer));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual(LevelFileServices.UnknownGameVersionMessage((TRVersion.Game)number), refused.Message);
            StringAssert.Contains(refused.Message, $"(number {number})");
            Assert.AreSame(level, workspace.Level);
            Assert.AreEqual(0, recent.Files.Count);
        });
    }

    [TestMethod]
    public void AReadOnlyLevelIsNeverSaved_AndIsReplacedWithoutAskingAsTheMenuDoes()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();

            workspace.Level.Settings.HasUnknownData = true;
            workspace.Document.MarkChanged();

            CommandRunResult refused = Run(workspace, recent, LevelFileCommandIds.Save, WithPath(cellar));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual(LevelFileServices.ReadOnlyMessage, refused.Message);
            Assert.IsFalse(File.Exists(cellar));

            _ = Completed(Run(workspace, recent, LevelFileCommandIds.New, "{}"));
            Assert.IsFalse(workspace.Level.Settings.HasUnknownData);
        });
    }

    [TestMethod]
    public void ALevelWithADamagedFileOpensWithAWarning_AndCanStillBeSaved()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var services = workspace.Get<LevelFileServices>();
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            Assert.AreEqual(0, services.Install(level, cellar).Count);

            level.HasDamagedData = true;

            Assert.AreEqual(LevelFileServices.DamagedWarning, services.Install(level, cellar).Single());

            services.WriteTo(cellar);
            Assert.IsTrue(File.Exists(cellar));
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

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            IReadOnlyList<string> warnings = workspace.Get<LevelFileServices>().Open(cellar, discardUnsavedChanges: true);

            Assert.AreEqual(workspace.Level.RepairMessage, warnings.Last());
            StringAssert.Contains(warnings.Last(), room.Name + " [4, 5]");
            Assert.IsFalse(workspace.Level.Rooms[0].Sectors[4, 5].GhostBlock.HasOffsets);
        });
    }

    [TestMethod]
    public void ALevelThatAnotherWindowHasOpen_IsNotOpened_ButTheOwnLevelIsReadAgain()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        Prj2Writer.SaveToPrj2(cellar, Level.CreateSimpleLevel(TRVersion.Game.TR4));

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var otherWindow = new OpenLevelMark();
            var files = workspace.Get<LevelFileServices>();

            otherWindow.Set(cellar);

            Level before = workspace.Level;
            var refused = Assert.ThrowsException<CommandRefusedException>(() => files.Open(cellar, discardUnsavedChanges: true));

            StringAssert.Contains(refused.Message, "another window");
            StringAssert.Contains(refused.Message, "select_instance");
            Assert.AreSame(before, workspace.Level);

            otherWindow.Set(null);
            _ = files.Open(cellar, discardUnsavedChanges: true);

            // The mark of this window.
            otherWindow.Set(cellar);
            _ = files.Open(cellar, discardUnsavedChanges: true);
        });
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
            var recent = new RecordedRecentLevelFiles();
            LevelFileResult imported = Completed(Run(workspace, recent, LevelFileCommandIds.Import, WithPath(old)));

            Assert.AreEqual(1, imported.Level.Rooms);
            Assert.AreEqual(TRVersion.Game.TR4, imported.Level.Engine);
            Assert.AreEqual(OldLevelFile.RoomName, workspace.Level.Rooms[0].Name);
            Assert.AreEqual(OldLevelFile.RoomSize, workspace.Level.Rooms[0].NumXSectors);
            Assert.IsFalse(File.Exists(saved), "Only a save writes the new file.");

            LevelFileResult written = Completed(Run(workspace, recent, LevelFileCommandIds.Save, WithPath(saved)));

            Assert.AreEqual(saved, written.Level.Paths.Level);
            Assert.AreEqual(OldLevelFile.RoomName, Prj2Loader.LoadFromPrj2(saved, null, CancellationToken.None, new Prj2Loader.Settings()).Rooms[0].Name);
            CollectionAssert.AreEqual(content, File.ReadAllBytes(old));
        });
    }

    [TestMethod]
    public void AnImportDoesNotReplaceALevelThatIsAlreadyBesideTheOldFile()
    {
        string old = Path.Combine(_folder, "Tomb.prj");
        string existing = Path.ChangeExtension(old, ".prj2");

        OldLevelFile.Write(old);
        File.WriteAllText(existing, "the work of the user");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();

            _ = Completed(Run(workspace, recent, LevelFileCommandIds.Import, WithPath(old)));

            foreach (string json in new[] { "{}", WithPath(existing) })
                Assert.AreNotEqual(CommandRunOutcome.Completed, Run(workspace, recent, LevelFileCommandIds.Save, json).Outcome);

            Assert.AreEqual("the work of the user", File.ReadAllText(existing));
        });
    }

    [TestMethod]
    public void AnImportWarnsOfFilesThatAreMissing_AndOpensTheLevelWithoutThem()
    {
        string old = Path.Combine(_folder, "Tomb.prj");

        OldLevelFile.Write(old, "lost-walls.tga", "lost-objects.wad");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelFileResult imported = Completed(Run(workspace, new RecordedRecentLevelFiles(), LevelFileCommandIds.Import, WithPath(old)));

            foreach (string name in new[] { "lost-walls.tga", "lost-objects.wad", "lost-objects.sfx" })
                Assert.AreEqual(1, imported.Warnings.Count(warning => warning.Contains(name, StringComparison.OrdinalIgnoreCase)), name + ": " + string.Join(" | ", imported.Warnings));

            Assert.AreEqual(OldLevelFile.RoomName, workspace.Level.Rooms[0].Name);
        });
    }

    [TestMethod]
    public void AnImportThatCannotRunKeepsTheLevel()
    {
        string old = Path.Combine(_folder, "Tomb.prj");
        string broken = Path.Combine(_folder, "Broken.prj");

        OldLevelFile.Write(old);
        File.WriteAllText(broken, "not a level");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var recent = new RecordedRecentLevelFiles();
            Level level = workspace.Level;

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Import, WithPath(Path.ChangeExtension(old, ".prj2"))).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(workspace, recent, LevelFileCommandIds.Import, WithPath(Path.Combine(_folder, "Missing.prj"))).Outcome);
            Assert.AreEqual(CommandRunOutcome.Failed, Run(workspace, recent, LevelFileCommandIds.Import, WithPath(broken)).Outcome);

            workspace.Document.MarkChanged();

            CommandRunResult refused = Run(workspace, recent, LevelFileCommandIds.Import, WithPath(old));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            StringAssert.Contains(refused.Message, "Ask the user");
            Assert.AreSame(level, workspace.Level);

            _ = Completed(Run(workspace, recent, LevelFileCommandIds.Import, "{\"path\": " + JsonSerializer.Serialize(old) + ", \"discardUnsavedChanges\": true}"));
            Assert.AreNotSame(level, workspace.Level);
        });
    }

    [TestMethod]
    public void TheWarningsOfAnImportComeOnceEach_AndALongListEndsWithTheNumberThatIsLeftOut()
    {
        var warnings = new ImportWarnings();

        Assert.AreEqual(0, warnings.ToList().Count);

        for (int i = 0; i < ImportWarnings.MaxCount; i++)
        {
            warnings.ReportWarn("Portal " + i);
            warnings.ReportWarn("Portal " + i);
        }

        Assert.AreEqual(ImportWarnings.MaxCount, warnings.ToList().Count);

        warnings.ReportWarn("One more");
        warnings.ReportWarn("And another");

        Assert.AreEqual(ImportWarnings.MaxCount + 1, warnings.ToList().Count);
        StringAssert.StartsWith(warnings.ToList()[^1], "2 more");
    }

    private string SaveWithNumber(int number)
    {
        string path = Path.Combine(_folder, "Cellar.prj2");
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Settings.GameVersion = (TRVersion.Game)number;
        Prj2Writer.SaveToPrj2(path, level);

        return path;
    }

    private static CommandRunResult Run(Workspace workspace, RecordedRecentLevelFiles recent, string id, string json)
        => HostRuns.Run(workspace, id, json, services => services.AddSingleton<ILevelFileServices>(ActivatorUtilities.CreateInstance<LevelFileServices>(workspace.Get<LevelSession>().Services, recent)), asAgent: true);

    private static LevelFileResult Completed(CommandRunResult run)
    {
        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<LevelFileResult>() ?? throw new AssertFailedException("The run answered nothing.");
    }

    private static string WithPath(string path)
        => "{\"path\": " + JsonSerializer.Serialize(path) + "}";
}
