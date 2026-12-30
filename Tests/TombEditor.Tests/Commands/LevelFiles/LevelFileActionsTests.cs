using CommunityToolkit.Mvvm.Messaging;
using Moq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Commands.LevelFiles;

/// <summary>
/// New, Open, Save and Import of the menu, and files that are dropped on the window: which question comes first and what every answer does to the level and to its file, and what stays as it was when a file cannot be
/// read or written.
/// </summary>
/// <remarks>The goldens are the files of <c>Commands/LevelFiles/Goldens</c>. A dialog of the system cannot be answered, so every action here knows its file.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LevelFileActionsTests
{
    [TestMethod]
    public void TheQuestionAboutUnsavedChanges()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            foreach (string command in new[] { "NewLevel", "OpenLevel" })
            {
                object? Execute(FileActionScenario s) => command == "NewLevel" ? Run(s, command) : Files(s).Open(UndoTestSupport.Owner, s.CreateLevel("other.prj2")).IsDone;

                log.Write($"{command} without changes", [], static _ => { }, Execute);
                log.Write($"{command} with a read-only level that was changed", [], static s =>
                {
                    Change(s);
                    s.Settings.HasUnknownData = true;
                }, Execute);

                foreach (string answer in new[] { "Yes", "No", "Cancel", "X" })
                    log.Write($"{command}: {answer}", [answer], Change, Execute);

                log.Write($"{command}: Yes, but the level cannot be written", ["Yes"], static s =>
                {
                    Change(s);
                    s.Hold("level.prj2");
                }, Execute);
            }

            // As the extensions are told of it.
            log.Write("NewLevel: Yes, and what hears of the save finds the level that was saved", ["Yes"], Change, static s =>
            {
                string? open = null;

                s.Workspace.Get<IMessenger>().Register<LevelSavedMessage>(s, (_, _) => Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Normal, () => open = s.Settings.LevelFilePath));
                Run(s, "NewLevel");

                return $"told while '{open}' was open";
            });

            log.Verify();
        });

    [TestMethod]
    public void Save()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            log.Write("over its file", [], Change, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("over its file, which something holds", [], static s =>
            {
                Change(s);
                s.Hold("level.prj2");
            }, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("into a folder that is gone", [], static s =>
            {
                Change(s);
                s.Settings.LevelFilePath = s.PathOf("gone/level.prj2");
            }, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("a read-only level", [], static s =>
            {
                Change(s);
                s.Settings.HasUnknownData = true;
            }, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("a read-only level under another name", [], static s =>
            {
                Change(s);
                s.Settings.HasUnknownData = true;
            }, static s => Files(s).Save(UndoTestSupport.Owner, true).IsDone);

            foreach (string answer in new[] { "Yes", "Cancel", "X" })
                log.Write($"an imported level beside a level of its name: {answer}", [answer], ImportBesideAnotherLevel, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);

            log.Write("an imported level twice, which asks once", ["Yes"], ImportBesideAnotherLevel, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone && Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("an imported level alone in its folder", [], static s =>
            {
                ImportBesideAnotherLevel(s);
                File.Delete(s.PathOf("level.prj2"));
            }, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("closing an imported level beside a level of its name: Yes, then Cancel", ["Yes", "Cancel"], ImportBesideAnotherLevel, static s => Files(s).AskToSave(UndoTestSupport.Owner, "Exit"));
            log.Verify();
        });

    [TestMethod]
    public void Open()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            Open(log, "a level", [], static s => s.CreateLevel("other.prj2"));
            Open(log, "a level with a missing wad", [], static s => s.CreateLevel("other.prj2", AddMissingWad));
            Open(log, "a file that is no level", [], static s => s.CreateText("other.prj2"));
            Open(log, "half a level", [], static s =>
            {
                string path = s.CreateLevel("other.prj2");
                byte[] level = File.ReadAllBytes(path);
                ReadOnlySpan<byte> lastChunk = "TeGameVersion"u8;

                // A debug build stops at the first problem and a release build reads on. Behind the name of a chunk both find the end of the file.
                File.WriteAllBytes(path, level[..(level.AsSpan().IndexOf(lastChunk) + lastChunk.Length)]);
                return path;
            });
            Open(log, "a file that is gone", [], static s =>
            {
                s.Workspace.Settings.SetAsync(TombEditor.Settings.UiStateSettings.RecentLevelFiles, new[] { s.PathOf("other.prj2"), s.PathOf("level.prj2") }).Wait();
                return s.PathOf("other.prj2");
            });
            Open(log, "a level for an engine that nobody knows", ["OK"], static s => s.CreateLevel("other.prj2", static level => level.Settings.GameVersion = (TRVersion.Game)19));

            using var otherWindow = new OpenLevelMark();

            foreach (string answer in new[] { "Yes", "No", "X" })
            {
                Open(log, $"a level that another window has open: {answer}", [answer], s =>
                {
                    string path = s.CreateLevel("other.prj2");
                    otherWindow.Set(path);
                    return path;
                });
            }

            log.Verify();
        });

    [TestMethod]
    public void ImportPrj()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            // As the program does at its start, for the texts of old levels.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            Import(log, "unsaved changes: Cancel", ["Cancel"], Change);
            Import(log, "unsaved changes: No, then Cancel in the import window", ["No", "Cancel"], Change);
            Import(log, "a file that is no level", ["OK"], static _ => { });
            log.Verify();
        });

    [TestMethod]
    public void Drop()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            Drop(log, "no files", null, []);
            Drop(log, "nothing that the editor knows", static s => [s.CreateText("a.txt")], []);
            Drop(log, "a model", static s => [s.CreateModel("a.obj")], []);
            Drop(log, "wads, an image and a model", static s => [s.CreateWad("a.wad2"), s.CreateImage("b.png"), s.CreateModel("c.obj"), s.CreateWad("d.wad2")], []);
            Drop(log, "a wad and two levels", static s => [s.CreateWad("a.wad2"), s.CreateLevel("first.prj2"), s.CreateLevel("SECOND.PRJ2")], []);
            Drop(log, "a level and an old level", static s => [s.CreateLevel("first.prj2"), s.CreateText("old.PRJ")], ["Cancel"]);
            log.Verify();
        });

    private static void Open(FileActionLog log, string title, string[] answers, Func<FileActionScenario, string> create)
    {
        string path = string.Empty;

        log.Write(title, answers, s =>
        {
            GiveFile(s);
            path = create(s);
        }, s => Files(s).Open(UndoTestSupport.Owner, path).IsDone);
    }

    private static void Import(FileActionLog log, string title, string[] answers, Action<FileActionScenario> prepare)
        => log.Write(title, answers, prepare, static s =>
        {
            Files(s).Import(UndoTestSupport.Owner, s.CreateText("old.prj"));
            return null;
        });

    private static void Drop(FileActionLog log, string title, Func<FileActionScenario, string[]>? create, string[] answers)
    {
        string[]? files = null;

        log.Write(title, answers, s => files = create?.Invoke(s), s =>
        {
            var data = new Mock<IDataTransfer>();

            data.Setup(static dragged => dragged.GetDataPresent(DataFormats.FileDrop)).Returns(files is not null);
            data.Setup(static dragged => dragged.GetData(DataFormats.FileDrop)).Returns(files);

            var drag = new PointerDragEventArgs(data.Object, 0, 0, 0, default, default);

            return $"supported {DroppedFiles.AreSupported(drag)}, over the 3D view {DroppedFiles.AreSupported(drag, true)}, files left {s.Workspace.Get<DroppedFiles>().Open(drag, UndoTestSupport.Owner)}";
        });
    }

    private static LevelFileDialogs Files(FileActionScenario s) => s.Workspace.Get<LevelFileDialogs>();

    private static void GiveFile(FileActionScenario s)
    {
        s.Settings.LevelFilePath = s.CreateLevel("level.prj2");
        s.Workspace.Level.KnownFile = DiskFileStamp.Read(s.Settings.LevelFilePath);
    }

    // An import names the file beside the old one, which it neither reads nor writes.
    private static void ImportBesideAnotherLevel(FileActionScenario s)
    {
        Change(s);
        s.Workspace.Level.KnownFile = null;
    }

    // The level has a file, which is older than its last change.
    private static void Change(FileActionScenario s)
    {
        GiveFile(s);
        s.Workspace.Level.Rooms[0].Name = "Changed";
        s.Workspace.Document.MarkChanged();
    }

    private static void AddMissingWad(Level level)
        => level.Settings.Wads.Add(new ReferencedWad(level.Settings, "C:\\gone\\gone.wad2"));

    private static object? Run(FileActionScenario s, string command)
    {
        CommandHandler.GetCommand(command).Execute(new CommandArgs(UndoTestSupport.Owner, s.Workspace.Get<LevelSession>()));
        return null;
    }
}
