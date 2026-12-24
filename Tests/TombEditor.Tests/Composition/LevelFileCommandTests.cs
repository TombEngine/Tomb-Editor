using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Level files group: the claim of the File commands of the menu but the builds, and the commands that reach the level file without a dialog (<c>level.new</c>, <c>level.open</c> and <c>level.save</c>): the work of the user is never dropped unless the agent says so, a file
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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();

            editor.HasUnsavedChanges = true;

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(editor, recent, LevelFileCommandIds.Save, "{}").Outcome, "A level that was never saved needs a path.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(editor, recent, LevelFileCommandIds.Save, WithPath("Cellar.prj2")).Outcome, "A relative path is refused.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(editor, recent, LevelFileCommandIds.Save, WithPath(Path.ChangeExtension(cellar, ".prj"))).Outcome, "Only a .prj2 file is a level file.");

            LevelFileResult saved = Completed(Run(editor, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            Assert.IsTrue(File.Exists(cellar));
            Assert.AreEqual(cellar, saved.Level.Paths.Level, "The answer reads the level back with its new file.");
            Assert.AreEqual(cellar, editor.Level.Settings.LevelFilePath);
            Assert.IsFalse(saved.Level.UnsavedChanges);
            Assert.IsFalse(editor.HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { cellar }, recent.Files, "A level saved to a new file joins the recent files, as Save as of the menu does.");

            CommandRunResult refused = Run(editor, recent, LevelFileCommandIds.Save, WithPath(attic));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
            StringAssert.Contains(refused.Message, "overwrite");
            Assert.AreEqual("the work of the user", File.ReadAllText(attic), "Another file is not replaced unless the agent says so.");

            editor.HasUnsavedChanges = true;

            Assert.AreEqual(cellar, Completed(Run(editor, recent, LevelFileCommandIds.Save, "{}")).Level.Paths.Level, "Without a path the level is saved to its own file.");
            Assert.IsFalse(editor.HasUnsavedChanges);
            Assert.AreEqual(cellar, Completed(Run(editor, recent, LevelFileCommandIds.Save, WithPath(cellar))).Level.Paths.Level, "Its own file needs no overwrite.");
            Assert.AreEqual(attic, Completed(Run(editor, recent, LevelFileCommandIds.Save, "{\"path\": " + JsonSerializer.Serialize(attic) + ", \"overwrite\": true}")).Level.Paths.Level);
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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();
            LevelSettings settings = editor.Level.Settings;

            settings.SoundCatalogs.Clear();

            // The editor adds a file to a level without a file of its own with its full path.
            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, settings.MakeRelative(catalog, VariableType.LevelDirectory)));

            foreach (string file in new[] { Path.Combine(_folder, "Cellar.prj2"), Path.Combine(levels, "Cellar.prj2") })
            {
                _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, WithPath(file)));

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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();

            _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            foreach (string json in new[] { "{}", WithPath(cellar) })
            {
                _ = Completed(Run(editor, recent, LevelFileCommandIds.Open, WithPath(cellar)));
                File.WriteAllText(cellar, "the work of another program");

                CommandRunResult refused = Run(editor, recent, LevelFileCommandIds.Save, json);

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
                StringAssert.Contains(refused.Message, "replaceChangedFile");
                Assert.AreEqual("the work of another program", File.ReadAllText(cellar));

                _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, "{\"replaceChangedFile\": true}"));
                Assert.AreNotEqual("the work of another program", File.ReadAllText(cellar));
                _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, "{}"));
            }

            File.Delete(cellar);
            _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, "{}"));
            Assert.IsTrue(File.Exists(cellar), "A file that is gone is written again.");
        });
    }

    [TestMethod]
    public void SaveOfTheMenuReplacesAFileThatSomethingElseWrote()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            LevelFileServices files = LevelFileServices.For(editor);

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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();

            editor.Level.Rooms[0].Name = "Saved hall";
            _ = Completed(Run(editor, recent, LevelFileCommandIds.Save, WithPath(cellar)));

            Level worked = editor.Level;

            worked.Rooms[0].Name = "Unsaved hall";
            editor.HasUnsavedChanges = true;

            foreach ((string id, string json) in new[] { (LevelFileCommandIds.New, "{}"), (LevelFileCommandIds.Open, WithPath(cellar)) })
            {
                CommandRunResult refused = Run(editor, recent, id, json);

                Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, id);
                StringAssert.Contains(refused.Message, "Ask the user", id + " tells the agent to ask the user.");
                Assert.AreSame(worked, editor.Level, id + " kept the level of the user.");
                Assert.IsTrue(editor.HasUnsavedChanges, id);
            }

            LevelFileResult opened = Completed(Run(editor, recent, LevelFileCommandIds.Open, "{\"path\": " + JsonSerializer.Serialize(cellar) + ", \"discardUnsavedChanges\": true}"));

            Assert.AreNotSame(worked, editor.Level);
            Assert.AreEqual("Saved hall", editor.Level.Rooms[0].Name, "The file was read.");
            Assert.AreEqual(cellar, opened.Level.Paths.Level);
            Assert.IsFalse(opened.Level.UnsavedChanges);
            Assert.AreEqual(0, opened.Warnings.Count);
            CollectionAssert.AreEqual(new[] { cellar, cellar }, recent.Files, "An opened level joins the recent files.");

            // Nothing is unsaved now, so a new level needs no permission.
            LevelFileResult created = Completed(Run(editor, recent, LevelFileCommandIds.New, "{\"gameVersion\": \"tR4\"}"));

            Assert.AreEqual(TRVersion.Game.TR4, created.Level.Engine);
            Assert.AreEqual(TRVersion.Game.TR4, editor.Level.Settings.GameVersion);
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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();
            Level level = editor.Level;

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(editor, recent, LevelFileCommandIds.Open, WithPath(notes)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(editor, recent, LevelFileCommandIds.Open, WithPath(Path.Combine(_folder, "Missing.prj2"))).Outcome);

            CommandRunResult unreadable = Run(editor, recent, LevelFileCommandIds.Open, WithPath(broken));

            Assert.AreEqual(CommandRunOutcome.Failed, unreadable.Outcome);
            Assert.AreSame(level, editor.Level);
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
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();
            Level level = editor.Level;

            CommandRunResult refused = Run(editor, recent, LevelFileCommandIds.Open, WithPath(newer));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual(LevelFileServices.UnknownGameVersionMessage((TRVersion.Game)number), refused.Message);
            StringAssert.Contains(refused.Message, $"(number {number})");
            Assert.AreSame(level, editor.Level);
            Assert.AreEqual(0, recent.Files.Count);
        });
    }

    [TestMethod]
    public void AReadOnlyLevelIsNeverSaved_AndIsReplacedWithoutAskingAsTheMenuDoes()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            var recent = new RecordedRecentLevelFiles();

            editor.Level.Settings.HasUnknownData = true;
            editor.HasUnsavedChanges = true;

            CommandRunResult refused = Run(editor, recent, LevelFileCommandIds.Save, WithPath(cellar));

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual(LevelFileServices.ReadOnlyMessage, refused.Message);
            Assert.IsFalse(File.Exists(cellar));

            _ = Completed(Run(editor, recent, LevelFileCommandIds.New, "{}"));
            Assert.IsFalse(editor.Level.Settings.HasUnknownData);
        });
    }

    [TestMethod]
    public void ALevelWithADamagedFileOpensWithAWarning_AndCanStillBeSaved()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            var services = LevelFileServices.For(editor);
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
            using var editor = UndoTestSupport.CreateEditor();
            IReadOnlyList<string> warnings = LevelFileServices.For(editor).Open(cellar, discardUnsavedChanges: true);

            Assert.AreEqual(editor.Level.RepairMessage, warnings.Last());
            StringAssert.Contains(warnings.Last(), room.Name + " [4, 5]");
            Assert.IsFalse(editor.Level.Rooms[0].Sectors[4, 5].GhostBlock.HasOffsets);
        });
    }

    private string SaveWithNumber(int number)
    {
        string path = Path.Combine(_folder, "Cellar.prj2");
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Settings.GameVersion = (TRVersion.Game)number;
        Prj2Writer.SaveToPrj2(path, level);

        return path;
    }

    private static CommandRunResult Run(Editor editor, RecordedRecentLevelFiles recent, string id, string json)
        => HostRuns.Run(editor, id, json, services => services.AddSingleton<IRecentLevelFiles>(recent), asAgent: true);

    private static LevelFileResult Completed(CommandRunResult run)
    {
        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<LevelFileResult>() ?? throw new AssertFailedException("The run answered nothing.");
    }

    private static string WithPath(string path)
        => "{\"path\": " + JsonSerializer.Serialize(path) + "}";
}
