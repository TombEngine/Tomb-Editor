using System.IO;
using System.Threading;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Composition;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The backup of the level when an agent session starts: the level as the editor holds it, unsaved changes included, next to its file, without touching the level, its file or its
/// unsaved state; and nothing for a level that has nothing to lose.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelAgentBackupTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "te-agent-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void TheBackupHoldsTheUnsavedChanges_NextToTheLevelFile_AndTheLevelStaysAsItWas()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            LevelAgentBackup backup = Create(editor);

            editor.Level.Rooms[0].Name = "Saved hall";
            Prj2Writer.SaveToPrj2(cellar, editor.Level);
            editor.Level.Settings.LevelFilePath = cellar;
            editor.Level.Rooms[0].Name = "Unsaved hall";
            editor.HasUnsavedChanges = true;

            string? path = backup.BackUp();

            Assert.IsNotNull(path);
            Assert.AreEqual(_folder, Path.GetDirectoryName(path), "The backup is next to the level file.");
            StringAssert.StartsWith(Path.GetFileName(path), "Cellar.agent-");
            StringAssert.EndsWith(path, ".backup.prj2");
            Assert.AreEqual("Unsaved hall", Load(path).Rooms[0].Name, "The backup is the level as the editor holds it.");
            Assert.AreEqual("Saved hall", Load(cellar).Rooms[0].Name, "The level file is not written.");
            Assert.AreEqual(cellar, editor.Level.Settings.LevelFilePath, "The level keeps its file.");
            Assert.IsTrue(editor.HasUnsavedChanges, "The changes are still unsaved: the backup is not a save.");
        });
    }

    [TestMethod]
    public void ALevelWithNothingToLose_IsNotBackedUp()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            LevelAgentBackup backup = Create(editor);

            Assert.IsNull(backup.BackUp(), "A new level that was never saved and has no changes has nothing to lose.");

            editor.HasUnsavedChanges = true;
            editor.Level.Settings.HasUnknownData = true;

            Assert.IsNull(backup.BackUp(), "A level of a newer version would lose its unknown data in a backup, and nobody can save over its file.");
            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "Untitled")));

            editor.Level.Settings.HasUnknownData = false;

            string? untitled = backup.BackUp();

            Assert.AreEqual(Path.Combine(_folder, "Untitled"), Path.GetDirectoryName(untitled), "A level that was never saved but has changes goes to the untitled folder.");
        });
    }

    private LevelAgentBackup Create(Editor editor)
        => new(new EditorAccessor(() => editor), new AgentSessionBackup(".prj2", Path.Combine(_folder, "Untitled")));

    private static Level Load(string path)
        => Prj2Loader.LoadFromPrj2(path, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings());
}
