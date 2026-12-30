using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows.Threading;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Commands.LevelFiles;
using TombEditor.Extensions;
using TombEditor.LevelResources;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The copies of the open level that an extension writes: what is in them, and that nothing else changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelCopyTests
{
    private const string TexturePath = @"$(LevelDirectory)\texture.png";

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-copy-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void ACopyHoldsTheUnsavedChanges_AndNothingElseChanges()
        => Run(rig =>
        {
            string file = SaveLevel(rig);
            byte[] saved = File.ReadAllBytes(file);

            rig.Apply(new ChangeRoom(rig.IdOf(rig.Hall)) { Name = "Cellar" });

            string before = Describe(rig);
            List<string> told = [];

            rig.Extension.Saved += _ => Tell("Saved");
            rig.Extension.Changed += _ => Tell("Changed");
            Backups(rig).Written += _ => Tell("Written");

            string copy = Path.Combine(_folder, "copy.prj2");

            Assert.AreEqual(OutcomeKind.Done, Write(rig, copy).Kind);
            Assert.AreEqual("Cellar", Read(copy).Rooms[0].Name);
            Assert.AreEqual(rig.Save(), Convert.ToHexString(File.ReadAllBytes(copy)));
            Assert.AreEqual(before, Describe(rig));
            CollectionAssert.AreEqual(saved, File.ReadAllBytes(file));
            Assert.AreEqual(string.Empty, string.Join(", ", told));

            rig.Workspace.Undo.Undo();
            Assert.AreEqual("Room 0", rig.Hall.Name);

            Task Tell(string what)
            {
                told.Add(what);

                return Task.CompletedTask;
            }
        });

    [TestMethod]
    public void ACopyInAnotherFolder_FindsTheFilesOfTheLevel()
        => Run(rig =>
        {
            SaveLevel(rig);

            string before = Describe(rig);
            string copy = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Copies")).FullName, "copy.prj2");

            Assert.AreEqual(OutcomeKind.Done, Write(rig, copy).Kind);
            Assert.AreEqual(before, Describe(rig));
            Assert.AreEqual(TexturePath, rig.Level.Settings.Textures[0].Path);

            LevelSettings settings = Read(copy).Settings;

            Assert.AreEqual(Path.Combine(_folder, "texture.png"), settings.MakeAbsolute(settings.Textures[0].Path), ignoreCase: true);
            Assert.IsNull(settings.Textures[0].LoadException);
            StringAssert.StartsWith(settings.Textures[0].Path, "$(LevelDirectory)");
        });

    [TestMethod]
    public void ALevelThatWasNeverSaved_IsCopied_AndStaysWithoutAFile()
        => Run(rig =>
        {
            AddTexture(rig, Path.Combine(_folder, "texture.png"));

            string before = Describe(rig);

            Assert.AreEqual(OutcomeKind.Done, Write(rig, Path.Combine(_folder, "copy.prj2")).Kind);
            Assert.AreEqual(before, Describe(rig));
            Assert.AreEqual((null, null), (rig.Extension.FileName, rig.Level.Settings.LevelFilePath));
            Assert.AreEqual(rig.Hall.Name, Read(Path.Combine(_folder, "copy.prj2")).Rooms[0].Name);
        });

    [TestMethod]
    public void AFileThatIsThere_IsReplacedOnlyWhenTheExtensionSaysSo()
        => Run(rig =>
        {
            string other = Path.Combine(_folder, "other.prj2");

            SaveLevel(rig);
            File.WriteAllText(other, "the work of the user");
            AssertRefused(rig, other, RefusalKind.NotPossible, $"The file '{other}' exists already.");
            Assert.AreEqual("the work of the user", File.ReadAllText(other));

            Assert.AreEqual(OutcomeKind.Done, Write(rig, other, replaces: true).Kind);
            Assert.AreEqual(rig.Hall.Name, Read(other).Rooms[0].Name);
        });

    [TestMethod]
    public void TheFileOfTheLevelItself_IsNeverReplaced()
        => Run(rig =>
        {
            string file = SaveLevel(rig);
            string imported = Path.Combine(_folder, "imported.prj2");

            foreach (string path in new[] { file, Path.Combine(_folder, ".", "LEVEL.prj2") })
                AssertRefused(rig, path, RefusalKind.NotPossible, $"The file '{path}' is the one of the level itself, so no copy can be written to it.", replaces: true);

            // An imported level names the file beside the old one.
            (rig.Level.Settings.LevelFilePath, rig.Level.KnownFile) = (imported, null);
            AssertRefused(rig, imported, RefusalKind.NotPossible, null);
            Assert.IsFalse(File.Exists(imported));
        });

    [TestMethod]
    public void ACopyThatIsNotPossible_ChangesNothing_AndTellsWhy()
        => Run(rig =>
        {
            string copy = Path.Combine(_folder, "copy.prj2");
            var runs = rig.Services.GetRequiredService<ExtensionRuns>();

            SaveLevel(rig);
            AssertRefused(rig, "copy.prj2", RefusalKind.NotPossible, "A copy of the level needs a full path that ends with .prj2, not 'copy.prj2'.");
            AssertRefused(rig, Path.Combine(_folder, "copy.txt"), RefusalKind.NotPossible, null);

            // The paths of the level were those of the copy for a moment.
            AssertRefused(rig, Path.Combine(_folder, "No such folder", "copy.prj2"), RefusalKind.Failed, null);

            rig.User.IsWindowOpen = true;
            AssertRefused(rig, copy, RefusalKind.Busy, null);
            rig.User.IsWindowOpen = false;
            rig.User.IsDragging = true;
            AssertRefused(rig, copy, RefusalKind.Busy, null);
            rig.User.IsDragging = false;

            using (runs.BeginReadOnly("Work before a build"))
                AssertRefused(rig, copy, RefusalKind.NotPossible, null);

            rig.Level.Settings.HasUnknownData = true;
            AssertRefused(rig, copy, RefusalKind.NotPossible, LevelFileServices.ReadOnlyMessage);
            Assert.IsFalse(File.Exists(copy));

            using var cancelled = new CancellationTokenSource();

            cancelled.Cancel();
            Assert.IsTrue(Backups(rig).WriteCopyAsync(copy, cancellationToken: cancelled.Token).IsCanceled);
        });

    [TestMethod]
    public void ABackupThatIsWrittenMeanwhile_HasThePathsOfTheLevel()
        => Run(rig =>
        {
            SaveLevel(rig);

            string copy = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Copies")).FullName, "copy.prj2");
            var options = new AutoSaveOptions(false, " ", "yyyy-MM-dd HH-mm-ss", false, 1);
            var time = new DateTime(2026, 5, 4, 3, 2, 1, DateTimeKind.Local);
            using var stop = new CancellationTokenSource();
            Task<List<string>> backups = Task.Run(() =>
            {
                List<string> files = [];

                while (!stop.IsCancellationRequested)
                    files.Add(AutoSaveBackups.Write(rig.Level, _folder, options, time.AddSeconds(files.Count)));

                return files;
            });

            for (int i = 0; i < 40; i++)
                Assert.AreEqual(OutcomeKind.Done, Write(rig, copy, replaces: true).Kind);

            stop.Cancel();

            foreach (string backup in backups.GetAwaiter().GetResult())
                Assert.AreEqual((_folder, TexturePath), (Path.GetDirectoryName(backup), Read(backup).Settings.Textures[0].Path));
        });

    [TestMethod]
    public void AnEditorThatBlocksUndo_DoesNotHoldUpACopy_ButAReloadOfAFileDoes()
        => Run(rig =>
        {
            string copy = Path.Combine(_folder, "copy.prj2");

            SaveLevel(rig);

            using (rig.Workspace.Undo.BlockUndo("An editor is open."))
                Assert.AreEqual(OutcomeKind.Done, Write(rig, copy).Kind);

            using (rig.Workspace.Undo.BeginResourceChange(blockUndoReason: "A file is loaded."))
                AssertRefused(rig, copy, RefusalKind.Busy, "A resource is still being reloaded; try again when it finishes.", replaces: true);
        });

    [TestMethod]
    [Timeout(120000)]
    public void WadsThatTheUserAddsMeanwhile_AreFoundInTheFolderOfTheLevel()
        => Run(rig =>
        {
            SaveLevel(rig);

            string copy = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Copies")).FullName, "copy.prj2");
            string[] wads = [.. Enumerable.Range(0, 100).Select(static i => $"wad{i}.wad2")];
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            int copies = 0;
            bool isAdding = true;

            foreach (string wad in wads)
            {
                Wad2Writer.SaveToFile(new Wad2 { GameVersion = rig.Level.Settings.GameVersion }, Path.Combine(_folder, wad));
                File.WriteAllText(Path.Combine(_folder, Path.ChangeExtension(wad, ".xml")), "<WadSounds><SoundInfos /></WadSounds>");
            }

            _ = dispatcher.BeginInvoke(WriteCopies);

            IReadOnlyList<ReferencedWad> added = rig.Workspace.Get<LevelWadFiles>().Add(null!, wads.Select(static wad => $@"$(LevelDirectory)\{wad}"));

            isAdding = false;
            Assert.AreEqual((100, 100), (added.Count, rig.Level.Settings.SoundCatalogs.Count));
            Assert.AreNotEqual(0, copies);

            void WriteCopies()
            {
                if (!isAdding)
                    return;

                copies += Write(rig, copy, replaces: true).Kind is OutcomeKind.Done ? 1 : 0;
                _ = dispatcher.BeginInvoke(DispatcherPriority.Background, WriteCopies);
            }
        });

    [TestMethod]
    [Timeout(120000)]
    public void WadsThatAreAddedDuringASaveIntoAnotherFolder_KeepTheirFiles()
        => Run(rig =>
        {
            SaveLevel(rig);

            string other = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Other")).FullName, "level.prj2");
            string[] wads = [.. Enumerable.Range(0, 20).Select(static i => $"wad{i}.wad2")];

            foreach (string wad in wads)
            {
                Wad2Writer.SaveToFile(new Wad2 { GameVersion = rig.Level.Settings.GameVersion }, Path.Combine(_folder, wad));
                File.WriteAllText(Path.Combine(_folder, Path.ChangeExtension(wad, ".xml")), "<WadSounds><SoundInfos /></WadSounds>");
            }

            var files = ActivatorUtilities.CreateInstance<LevelFileServices>(rig.Services, new RecordedRecentLevelFiles());

            _ = Dispatcher.CurrentDispatcher.BeginInvoke(() => files.WriteTo(other));

            IReadOnlyList<ReferencedWad> added = rig.Workspace.Get<LevelWadFiles>().Add(null!, wads.Select(static wad => $@"$(LevelDirectory)\{wad}"));
            LevelSettings settings = rig.Level.Settings;

            Assert.AreEqual(other, settings.LevelFilePath);
            Assert.AreEqual((20, 20), (added.Count, settings.SoundCatalogs.Count));
            Assert.IsTrue(added.All(wad => File.Exists(settings.MakeAbsolute(wad.Path))));
            Assert.IsTrue(settings.SoundCatalogs.All(catalog => File.Exists(settings.MakeAbsolute(catalog.Path))));
        });

    [TestMethod]
    [Timeout(120000)]
    public void ABackupDuringASaveIntoAnotherFolder_HoldsThePathsOfOneFolder()
        => Run(rig =>
        {
            SaveLevel(rig);

            string other = Directory.CreateDirectory(Path.Combine(_folder, "Sub", "Other")).FullName;
            var files = ActivatorUtilities.CreateInstance<LevelFileServices>(rig.Services, new RecordedRecentLevelFiles());
            var options = new AutoSaveOptions(false, " ", "yyyy-MM-dd HH-mm-ss", false, 1);
            var time = new DateTime(2026, 5, 4, 3, 2, 1, DateTimeKind.Local);
            using var stop = new CancellationTokenSource();

            Task<List<string>> writing = Task.Run(() =>
            {
                List<string> written = [];

                do
                    written.Add(AutoSaveBackups.Write(rig.Level, _folder, options, time.AddSeconds(written.Count)));
                while (!stop.IsCancellationRequested);

                return written;
            });

            // Few of them: each save frees the memory of the whole program, which takes seconds after many other tests.
            for (int i = 0; i < 10; i++)
                files.WriteTo(Path.Combine(i % 2 == 0 ? other : _folder, "level.prj2"));

            stop.Cancel();

            foreach (string backup in writing.GetAwaiter().GetResult())
            {
                LevelSettings settings = Read(backup).Settings;
                settings.LevelFilePath = backup;

                Assert.IsTrue(File.Exists(settings.MakeAbsolute(settings.Textures[0].Path)), settings.Textures[0].Path);
            }
        });

    [TestMethod]
    public void TwoExtensionsWriteCopiesFromTheBackground()
        => StaUiThread.Run(() =>
        {
            using SurfaceRig rig = SurfaceRig.Create();
            string[] copies = [Path.Combine(_folder, "a.prj2"), Path.Combine(_folder, "b.prj2")];
            Task<LevelCopyOutcome>[] writes =
                [.. copies.Select(copy => Task.Run(() => rig.Provider.GetForExtension<ILevelBackups>(Path.GetFileNameWithoutExtension(copy)).WriteCopyAsync(copy)))];

            while (!writes.All(static write => write.IsCompleted))
                SurfaceRig.Pump();

            Assert.IsTrue(writes.All(static write => write.Result.Kind is OutcomeKind.Done), string.Join(", ", writes.Select(static write => write.Result.Reason)));
            CollectionAssert.AreEqual(File.ReadAllBytes(copies[0]), File.ReadAllBytes(copies[1]));
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
        });

    private static void Run(Action<LevelEditRig> body)
        => StaUiThread.Run(() =>
        {
            using var rig = new LevelEditRig();

            body(rig);
        });

    private static ILevelBackups Backups(LevelEditRig rig)
        => rig.Services.GetForExtension<ILevelBackups>();

    private static LevelCopyOutcome Write(LevelEditRig rig, string path, bool replaces = false)
        => Backups(rig).WriteCopyAsync(path, replaces).GetAwaiter().GetResult();

    private static void AssertRefused(LevelEditRig rig, string path, RefusalKind kind, string? reason, bool replaces = false)
    {
        string before = Describe(rig);
        LevelCopyOutcome outcome = Write(rig, path, replaces);

        Assert.AreEqual((OutcomeKind.Refused, (RefusalKind?)kind), (outcome.Kind, outcome.Refusal), outcome.Reason);
        Assert.AreEqual(reason ?? outcome.Reason, outcome.Reason);
        Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason));
        Assert.AreEqual(before, Describe(rig));
    }

    // Everything that a copy leaves as it is.
    private static string Describe(LevelEditRig rig)
        => string.Join("\n", rig.Save(), rig.Level.Settings.LevelFilePath, rig.Level.KnownFile, rig.Extension.Revision, rig.Workspace.Document.HasUnsavedChanges, rig.Workspace.Undo.UndoPossible,
            rig.Workspace.Undo.RedoPossible, string.Join("|", rig.Workspace.Undo.Bridge.History.UndoDescriptions), string.Join("|", rig.Workspace.Settings.Get(TombEditor.Settings.UiStateSettings.RecentLevelFiles)));

    // The level has a file and a texture beside it.
    private string SaveLevel(LevelEditRig rig)
    {
        string file = Path.Combine(_folder, "level.prj2");

        rig.Level.Settings.LevelFilePath = file;
        AddTexture(rig, TexturePath);
        Prj2Writer.SaveToPrj2(file, rig.Level);
        rig.Level.KnownFile = DiskFileStamp.Read(file);

        return file;
    }

    private void AddTexture(LevelEditRig rig, string path)
    {
        ImageC.CreateNew(64, 64).SaveToFile(Path.Combine(_folder, "texture.png"));
        rig.Level.Settings.Textures.Add(new LevelTexture(rig.Level.Settings, path));
    }

    private static Level Read(string path)
        => Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None, new Prj2Loader.Settings());
}
