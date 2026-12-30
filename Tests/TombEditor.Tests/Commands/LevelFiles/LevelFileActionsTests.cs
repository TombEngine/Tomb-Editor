using Moq;
using Nickelony.Toolkit.Commands;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using TestSupport;
using TombEditor.Commands;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.IO;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Workbench.Commands;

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
    public void SaveOverAFileThatSomethingElseChanged()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            foreach (string answer in new[] { "Yes", "No", "X" })
                log.Write($"over its file: {answer}", [answer], ChangeWithAnotherProgram, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);

            log.Write("twice, which asks once", ["Yes"], ChangeWithAnotherProgram, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone && Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("over its file, which is gone", [], static s =>
            {
                ChangeWithAnotherProgram(s);
                File.Delete(s.PathOf("level.prj2"));
            }, static s => Files(s).Save(UndoTestSupport.Owner, false).IsDone);
            log.Write("closing the level: Yes, then No", ["Yes", "No"], ChangeWithAnotherProgram, static s => Files(s).AskToSave(UndoTestSupport.Owner, "Exit"));
            log.Write("a file that an extension names, with nothing said: No", ["No"], ChangeWithAnotherProgram, static s => SaveAs(s, "level.prj2", null));
            log.Write("a file that an extension names, which is not to be replaced", [], ChangeWithAnotherProgram, static s => SaveAs(s, "level.prj2", false));
            log.Write("a file that an extension names, which is to be replaced", [], ChangeWithAnotherProgram, static s => SaveAs(s, "level.prj2", true));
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

    [TestMethod]
    public void SaveToAFileThatAnExtensionNames()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            log.Write("a new file", [], Change, static s => SaveAs(s, "new.prj2", null));
            log.Write("the file of the level", [], Change, static s => SaveAs(s, "level.prj2", false));
            log.Write("a file that is there, which is not to be replaced", [], ChangeBesideAnotherLevel, static s => SaveAs(s, "other.prj2", false));
            log.Write("a file that is there, which is to be replaced", [], ChangeBesideAnotherLevel, static s => SaveAs(s, "other.prj2", true));

            foreach (string answer in new[] { "Yes", "No", "X" })
                log.Write($"a file that is there, with nothing said: {answer}", [answer], ChangeBesideAnotherLevel, static s => SaveAs(s, "other.prj2", null));

            log.Write("an imported level beside a level of its name", ["No"], ImportBesideAnotherLevel, static s => SaveAs(s, "level.prj2", null));
            log.Write("a file with another end", [], Change, static s => SaveAs(s, "new.prj", null));
            log.Write("a folder that is gone", [], Change, static s => SaveAs(s, "gone/new.prj2", null));
            log.Write("a read-only level", [], static s =>
            {
                Change(s);
                s.Settings.HasUnknownData = true;
            }, static s => SaveAs(s, "new.prj2", null));
            log.Verify();
        });

    [TestMethod]
    public void ImportPrjThatAnExtensionNames()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            foreach (string answer in new[] { "Cancel", "No", "Yes" })
                log.Write($"unsaved changes: {answer}", [answer], Change, static s => ImportWith(s, new() { Path = CreateOldLevel(s) }));

            log.Write("with a sound catalog", [], static _ => { }, static s => ImportWith(s, new() { Path = CreateOldLevel(s), Sounds = s.CreateSounds("sounds.xml"), RespectMousepatch = true, HalfPixelCorrection = true }));
            log.Write("a file that is no level", [], Change, static s => ImportWith(s, new() { Path = s.PathOf("gone.prj") }));
            log.Write("a sound catalog that is gone", [], Change, static s => ImportWith(s, new() { Path = CreateOldLevel(s), Sounds = s.PathOf("gone.xml") }));
            log.Verify();
        });

    [TestMethod]
    public void NewLevelForAnEngine()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            foreach (string answer in new[] { "Cancel", "No", "Yes" })
                log.Write($"unsaved changes: {answer}", [answer], Change, static s => Files(s).CreateNew(UndoTestSupport.Owner, "TR3").IsDone);

            log.Verify();
        });

    [TestMethod]
    public void ImportPrjUnattended()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            log.Write("unsaved changes: Cancel", ["Cancel"], Change, static s => ImportWith(s, new() { Path = CreateOldLevel(s), Unattended = true }));
            log.Write("files that are gone", [], static _ => { }, static s =>
            {
                OldLevelFile.Write(s.PathOf("old.prj"), "lost-walls.tga", s.PathOf("lost-objects.wad"));

                return ImportWith(s, new() { Path = s.PathOf("old.prj"), Unattended = true }) + ", warnings about "
                    + string.Join(", ", new[] { "lost-walls.tga", "lost-objects.wad", "lost-objects.sfx" }.Where(name => s.Workspace.Level.LoadWarnings!.Count(text => text.Contains(name, StringComparison.OrdinalIgnoreCase)) == 1));
            });
            log.Write("a file that is no old level", ["No"], Change, static s => ImportWith(s, new() { Path = s.CreateText("text.prj"), Unattended = true }));
            log.Verify();
        });

    [TestMethod]
    public void ExportToAFileThatAnExtensionNames()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelFiles");

            log.Write("a room without textures", [], static _ => { }, static s => Export(s, new() { Path = s.PathOf("room.obj") }));
            log.Write("a new file", [], TextureFloor, static s => Export(s, new() { Path = s.PathOf("room.obj") }));
            log.Write("a file that is there: No", ["No"], static s => s.CreateText("room.obj"), static s => Export(s, new() { Path = s.PathOf("room.obj") }));
            log.Write("a file that is there, which is not to be replaced", [], static s => s.CreateText("room.obj"), static s => Export(s, new() { Path = s.PathOf("room.obj"), Replace = false }));
            log.Write("a file that is there, which is to be replaced", [], static s =>
            {
                TextureFloor(s);
                s.CreateText("room.obj");
            }, static s => Export(s, new() { Path = s.PathOf("room.obj"), Replace = true }));
            log.Write("a format that is not written", [], static _ => { }, static s => Export(s, new() { Path = s.PathOf("room.fbx") }));
            log.Write("a path with other characters", [], static _ => { }, static s => Export(s, new() { Path = s.PathOf("\u5BA4.obj") }));
            log.Verify();
        });

    [TestMethod]
    public void AnExportHasTheSizeOfItsPreset()
        => StaUiThread.Run(() =>
        {
            using var scenario = new FileActionScenario();

            TextureFloor(scenario);

            float normal = GetWidth(scenario, "Normal scale");

            Assert.IsTrue(normal > 0);
            Assert.AreEqual(normal * Level.SectorSizeUnit, GetWidth(scenario, "Keep original TR scale"), 1.0f);

            static float GetWidth(FileActionScenario s, string preset)
            {
                Export(s, new() { Path = s.PathOf("room.obj"), Replace = true, Preset = preset });

                float[] places = [.. File.ReadLines(s.PathOf("room.obj")).Where(static line => line.StartsWith("v ")).Select(static line => float.Parse(line.Split(' ')[1], CultureInfo.InvariantCulture))];

                return places.Max() - places.Min();
            }
        });

    private static string SaveAs(FileActionScenario s, string file, bool? replaces)
        => Describe(Files(s).SaveAs(UndoTestSupport.Owner, s.PathOf(file), replaces));

    private static string ImportWith(FileActionScenario s, InteractiveCommandValues values)
        => Describe(Files(s).Import(UndoTestSupport.Owner, values));

    private static string Export(FileActionScenario s, InteractiveCommandValues values)
    {
        CommandEnd end = s.Workspace.Get<RoomFileInteractiveCommands>().ExportSelected(UndoTestSupport.Owner, values);

        try
        {
            var work = CommandWork.Follow();

            end.EndRun();

            Task written = work.WaitAsync();

            // The thread that writes the file tells the user on this one.
            while (!written.IsCompleted)
                ShownView.Pump();

            written.GetAwaiter().GetResult();

            return "done";
        }
        catch (CommandUnavailableException refusal)
        {
            return refusal.Message;
        }
    }

    private static string Describe(CommandEnd end)
        => end.IsDone ? "done" : end.Reason ?? "no reason";

    private static string CreateOldLevel(FileActionScenario s)
    {
        OldLevelFile.Write(s.PathOf("old.prj"));
        return s.PathOf("old.prj");
    }

    private static void TextureFloor(FileActionScenario s)
    {
        TextureArea texture = FaceTextures.Tile;
        Room room = s.Workspace.Level.Rooms[0];

        texture.Texture = new LevelTexture(s.Settings, s.CreateImage("texture.png"));
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, texture);
        room.BuildGeometry();
    }

    private static void ChangeBesideAnotherLevel(FileActionScenario s)
    {
        Change(s);
        s.CreateLevel("other.prj2");
    }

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

    private static void ChangeWithAnotherProgram(FileActionScenario s)
    {
        Change(s);
        s.CreateText("level.prj2");
    }

    private static void AddMissingWad(Level level)
        => level.Settings.Wads.Add(new ReferencedWad(level.Settings, "C:\\gone\\gone.wad2"));

    private static object? Run(FileActionScenario s, string command)
    {
        CommandHandler.GetCommand(command).Execute(new CommandArgs(UndoTestSupport.Owner, s.Workspace.Get<LevelSession>()));
        return null;
    }
}
